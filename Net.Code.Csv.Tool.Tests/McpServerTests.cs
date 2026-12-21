using System.Text.Json.Nodes;
using System.Threading.Tasks;
using ModelContextProtocol.Protocol;

namespace Net.Code.Csv.Tool.Tests;

public class McpServerTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    [Test]
    public async Task ListTools_ReturnsFourReadOnlyTools()
    {
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var tools = await mcp.Client.ListToolsAsync();

        await Assert.That(tools.Select(t => t.Name).Order()).IsEquivalentTo(["csv_inspect", "csv_preview", "csv_schema", "csv_validate"], CollectionOrdering.Matching);
        foreach (var tool in tools.Select(t => t.ProtocolTool))
        {
            await Assert.That(tool.Annotations).IsNotNull();
            await Assert.That(tool.Annotations.ReadOnlyHint).IsTrue();
            await Assert.That(tool.Annotations.IdempotentHint).IsTrue();
            await Assert.That(tool.Annotations.OpenWorldHint).IsFalse();
            await Assert.That(tool.Annotations.DestructiveHint).IsFalse();
            await Assert.That(string.IsNullOrWhiteSpace(tool.Description)).IsFalse();
        }
    }

    [Test]
    public async Task ListTools_PathIsRequired()
    {
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var tools = await mcp.Client.ListToolsAsync();

        foreach (var tool in tools)
        {
            var required = tool.ProtocolTool.InputSchema.GetProperty("required").EnumerateArray().Select(e => e.GetString());
            await Assert.That(required).IsEquivalentTo(new string?[] { "path" }, CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Inspect_EqualsCliJson()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path });

        var cli = Netcsv.Run("inspect", path, "--json");
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(cli.Out), result.Structured())).IsTrue();
        await Assert.That(cli.ExitCode).IsEqualTo(0);
        await Assert.That(result.Summary()).Contains("2 columns");
    }

    [Test]
    public async Task Inspect_WithOverrides_EqualsCliJson()
    {
        var path = _folder.File("data.csv", "a|b\n1|2\n3|4\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path, delimiter = "|", hasHeaders = false, encoding = "utf-8", maxRows = 5 });

        var cli = Netcsv.Run("inspect", path, "--json", "--delimiter", "|", "--has-headers", "false", "--encoding", "utf-8", "--max-rows", "5");
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(cli.Out), result.Structured())).IsTrue();
    }

    [Test]
    public async Task Inspect_TextBlock_IsTheStructuredJson()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path });

        var json = (await Assert.That(result.Content[1]).IsTypeOf<TextContentBlock>())!.Text;
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(json), result.Structured())).IsTrue();
    }

    [Test]
    public async Task Inspect_RelativePath_IsResolvedAgainstTheRoot()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path = "orders.csv" });

        var cli = Netcsv.Run("inspect", path, "--json");
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(cli.Out), result.Structured())).IsTrue();
    }

    [Test]
    public async Task Schema_EqualsCliContract()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_schema", new { path });

        var cli = Netcsv.Run("schema", path);
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(cli.Out), result.Structured())).IsTrue();
        await Assert.That(result.Structured()["netcsv-schema"]!.GetValue<int>()).IsEqualTo(1);
    }

    [Test]
    public async Task Schema_CSharp_EqualsCliOutput()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_schema", new { path, csharpTypeName = "Order", @namespace = "Shop" });

        var cli = Netcsv.Run("schema", path, "--csharp", "Order", "--namespace", "Shop");
        await Assert.That(cli.ExitCode).IsEqualTo(0);
        await Assert.That(result.Structured()["csharp"]!.GetValue<string>()).IsEqualTo(cli.Out);
    }

    [Test]
    public async Task Inspect_MissingFile_IsAToolError()
    {
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path = _folder.Combine("missing.csv") });

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Summary()).StartsWith("File not found:");
        await Assert.That(result.StructuredContent).IsNull();
    }

    [Test]
    public async Task Inspect_InvalidDelimiter_IsAToolError()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path, delimiter = ";;" });

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Summary()).IsEqualTo("The delimiter must be one character or 'tab', not ';;'.");
    }

    [Test]
    public async Task Server_LogsNothingForSuccessfulCalls()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        await mcp.CallAsync("csv_inspect", new { path });

        await Assert.That(mcp.Log.ToString()).IsEqualTo("");
    }
}
