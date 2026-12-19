using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace Net.Code.Csv.Tool.Tests;

public class McpServerTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    // The tools of this part of add-mcp-server; csv_validate follows with add-read-report.
    private static readonly string[] ToolNames = ["csv_inspect", "csv_preview", "csv_schema"];

    [Fact]
    public async Task ListTools_ReturnsTheReadOnlyTools()
    {
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var tools = await mcp.Client.ListToolsAsync();

        Assert.Equal(ToolNames, tools.Select(t => t.Name).Order());
        foreach (var tool in tools.Select(t => t.ProtocolTool))
        {
            Assert.NotNull(tool.Annotations);
            Assert.True(tool.Annotations.ReadOnlyHint);
            Assert.True(tool.Annotations.IdempotentHint);
            Assert.False(tool.Annotations.OpenWorldHint);
            Assert.False(tool.Annotations.DestructiveHint);
            Assert.False(string.IsNullOrWhiteSpace(tool.Description));
        }
    }

    [Fact(Skip = "csv_validate needs 'netcsv validate', which needs add-read-report; it is added in the next part of add-mcp-server.")]
    public async Task ListTools_ReturnsFourReadOnlyTools()
    {
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var tools = await mcp.Client.ListToolsAsync();

        Assert.Equal(["csv_inspect", "csv_preview", "csv_schema", "csv_validate"], tools.Select(t => t.Name).Order());
        Assert.All(tools, t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint));
    }

    [Fact]
    public async Task ListTools_PathIsRequired()
    {
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var tools = await mcp.Client.ListToolsAsync();

        foreach (var tool in tools)
        {
            var required = tool.ProtocolTool.InputSchema.GetProperty("required").EnumerateArray().Select(e => e.GetString());
            Assert.Equal(["path"], required);
        }
    }

    [Fact]
    public async Task Inspect_EqualsCliJson()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path });

        var cli = Netcsv.Run("inspect", path, "--json");
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(cli.Out), result.Structured()));
        Assert.Equal(0, cli.ExitCode);
        Assert.Contains("2 columns", result.Summary());
    }

    [Fact]
    public async Task Inspect_WithOverrides_EqualsCliJson()
    {
        var path = _folder.File("data.csv", "a|b\n1|2\n3|4\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path, delimiter = "|", hasHeaders = false, encoding = "utf-8", maxRows = 5 });

        var cli = Netcsv.Run("inspect", path, "--json", "--delimiter", "|", "--has-headers", "false", "--encoding", "utf-8", "--max-rows", "5");
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(cli.Out), result.Structured()));
    }

    [Fact]
    public async Task Inspect_TextBlock_IsTheStructuredJson()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path });

        var json = Assert.IsType<TextContentBlock>(result.Content[1]).Text;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), result.Structured()));
    }

    [Fact]
    public async Task Inspect_RelativePath_IsResolvedAgainstTheRoot()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path = "orders.csv" });

        var cli = Netcsv.Run("inspect", path, "--json");
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(cli.Out), result.Structured()));
    }

    [Fact]
    public async Task Schema_EqualsCliContract()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_schema", new { path });

        var cli = Netcsv.Run("schema", path);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(cli.Out), result.Structured()));
        Assert.Equal(1, result.Structured()["netcsv-schema"]!.GetValue<int>());
    }

    [Fact]
    public async Task Schema_CSharp_EqualsCliOutput()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_schema", new { path, csharpTypeName = "Order", @namespace = "Shop" });

        var cli = Netcsv.Run("schema", path, "--csharp", "Order", "--namespace", "Shop");
        Assert.Equal(0, cli.ExitCode);
        Assert.Equal(cli.Out, result.Structured()["csharp"]!.GetValue<string>());
    }

    [Fact]
    public async Task Inspect_MissingFile_IsAToolError()
    {
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path = _folder.Combine("missing.csv") });

        Assert.True(result.IsError);
        Assert.StartsWith("File not found:", result.Summary());
        Assert.Null(result.StructuredContent);
    }

    [Fact]
    public async Task Inspect_InvalidDelimiter_IsAToolError()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path, delimiter = ";;" });

        Assert.True(result.IsError);
        Assert.Equal("The delimiter must be one character or 'tab', not ';;'.", result.Summary());
    }

    [Fact]
    public async Task Server_LogsNothingForSuccessfulCalls()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        await mcp.CallAsync("csv_inspect", new { path });

        Assert.Equal("", mcp.Log.ToString());
    }
}
