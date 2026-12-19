using System.Text;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Tests;

public class OutputLimitTests : IDisposable
{
    private const int Limit = 32 * 1024;
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    private string Wide(int columns, int rows = 3)
    {
        var text = new StringBuilder();
        text.AppendJoin(',', Enumerable.Range(0, columns).Select(c => $"Column_{c}")).Append('\n');
        for (var r = 0; r < rows; r++) text.AppendJoin(',', Enumerable.Range(0, columns).Select(c => $"value{r}_{c}")).Append('\n');
        return _folder.File("wide.csv", text.ToString());
    }

    // The text of a result: the summary and the JSON copy.
    private static int TextBytes(CallToolResult result)
        => result.Content.OfType<TextContentBlock>().Sum(t => Encoding.UTF8.GetByteCount(t.Text));

    [Fact]
    public async Task Inspect_2000Columns_IsShortenedAndSaysHowManyColumnsWereLeftOut()
    {
        var path = Wide(2000);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path });

        var json = result.Structured();
        Assert.True(TextBytes(result) <= Limit, $"{TextBytes(result)} bytes");
        var kept = json["columns"]!.AsArray().Count;
        var omitted = json["omitted"]!["columns"]!.GetValue<int>();
        Assert.Equal(2000, kept + omitted);
        Assert.True(kept > 0);
        Assert.Contains($"{omitted} columns left out", result.Summary());
        Assert.True(JsonNode.DeepEquals(json, JsonNode.Parse(((TextContentBlock)result.Content[1]).Text)));
    }

    [Fact]
    public async Task Schema_2000Columns_IsShortenedAndMarkedIncomplete()
    {
        var path = Wide(2000);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_schema", new { path });

        var json = result.Structured();
        Assert.True(TextBytes(result) <= Limit);
        Assert.Equal(2000, json["columns"]!.AsArray().Count + json["omitted"]!["columns"]!.GetValue<int>());
        Assert.Contains("incomplete", result.Summary());
        // A shortened contract is not a valid contract, so it cannot be used by mistake.
        Assert.ThrowsAny<Exception>(() => SchemaContractMapping.Parse(json.ToJsonString()));
    }

    [Fact]
    public async Task SchemaCSharp_2000Columns_IsShortenedByLines()
    {
        var path = Wide(2000);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_schema", new { path, csharpTypeName = "Wide" });

        var json = result.Structured();
        Assert.True(TextBytes(result) <= Limit);
        Assert.True(json["omitted"]!["lines"]!.GetValue<int>() > 0);
        Assert.EndsWith("\n", json["csharp"]!.GetValue<string>());
        Assert.Contains("incomplete", result.Summary());
    }

    [Fact]
    public async Task Preview_2000Columns_LeavesOutColumns()
    {
        var path = Wide(2000);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path });

        var json = result.Structured();
        Assert.True(TextBytes(result) <= Limit);
        var columns = json["columns"]!.AsArray().Count;
        Assert.Equal(2000, columns + json["omitted"]!["columns"]!.GetValue<int>());
        Assert.All(json["rows"]!.AsArray(), row => Assert.Equal(columns, row!["values"]!.AsArray().Count));
    }

    [Fact]
    public async Task Validate_2000Columns_LeavesOutColumnStatistics()
    {
        var path = Wide(2000);
        var columns = new JsonArray(Enumerable.Range(0, 2000)
            .Select(c => (JsonNode)new JsonObject { ["name"] = $"Column_{c}", ["type"] = "String" }).ToArray());
        var contract = new JsonObject
        {
            ["netcsv-schema"] = 1,
            ["dialect"] = new JsonObject { ["delimiter"] = ",", ["hasHeaders"] = true },
            ["columns"] = columns,
        };
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_validate", new { path, contract });

        var json = result.Structured();
        Assert.True(TextBytes(result) <= Limit);
        Assert.True(json["valid"]!.GetValue<bool>());
        Assert.Equal(2000, json["columns"]!.AsArray().Count + json["omitted"]!["columns"]!.GetValue<int>());
    }

    [Fact]
    public async Task Preview_ManyLongValues_LeavesOutRows()
    {
        // Three values of 200 characters (after cutting) per row: 100 rows do not fit.
        var text = new StringBuilder("Id,A,B,C\n");
        var value = new string('y', 1000);
        for (var i = 0; i < 100; i++) text.Append($"{i},{value},{value},{value}\n");
        var path = _folder.File("long.csv", text.ToString());
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path, rows = 100 });

        var json = result.Structured();
        Assert.True(TextBytes(result) <= Limit);
        Assert.Equal(100, json["rows"]!.AsArray().Count + json["omitted"]!["rows"]!.GetValue<int>());
        Assert.Null(json["omitted"]!["columns"]);
    }

    [Fact]
    public async Task Inspect_NonAsciiWideFile_StaysUnderTheLimit()
    {
        var text = new StringBuilder();
        text.AppendJoin(',', Enumerable.Range(0, 800).Select(c => $"Kolom_é€_{c}")).Append('\n');
        text.AppendJoin(',', Enumerable.Range(0, 800).Select(c => $"waarde_ü€_{c}")).Append('\n');
        var path = _folder.File("unicode.csv", text.ToString());
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path });

        Assert.True(TextBytes(result) <= Limit);
        Assert.True(Encoding.UTF8.GetByteCount(result.StructuredContent!.Value.GetRawText()) <= Limit);
    }

    [Fact]
    public async Task SmallResult_HasNoOmittedProperty()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        foreach (var tool in new[] { "csv_inspect", "csv_schema", "csv_preview" })
        {
            var result = await mcp.CallAsync(tool, new { path });
            Assert.Null(result.Structured()["omitted"]);
            Assert.DoesNotContain("shortened", result.Summary());
        }
    }
}
