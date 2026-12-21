using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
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

    [Test]
    public async Task Inspect_2000Columns_IsShortenedAndSaysHowManyColumnsWereLeftOut()
    {
        var path = Wide(2000);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path });

        var json = result.Structured();
        await Assert.That(TextBytes(result) <= Limit).IsTrue().Because($"{TextBytes(result)} bytes");
        var kept = json["columns"]!.AsArray().Count;
        var omitted = json["omitted"]!["columns"]!.GetValue<int>();
        await Assert.That(kept + omitted).IsEqualTo(2000);
        await Assert.That(kept > 0).IsTrue();
        await Assert.That(result.Summary()).Contains($"{omitted} columns left out");
        await Assert.That(JsonNode.DeepEquals(json, JsonNode.Parse(((TextContentBlock)result.Content[1]).Text))).IsTrue();
    }

    [Test]
    public async Task Schema_2000Columns_IsShortenedAndMarkedIncomplete()
    {
        var path = Wide(2000);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_schema", new { path });

        var json = result.Structured();
        await Assert.That(TextBytes(result) <= Limit).IsTrue();
        await Assert.That(json["columns"]!.AsArray().Count + json["omitted"]!["columns"]!.GetValue<int>()).IsEqualTo(2000);
        await Assert.That(result.Summary()).Contains("incomplete");
        // A shortened contract is not a valid contract, so it cannot be used by mistake.
        await Assert.That(() => SchemaContractMapping.Parse(json.ToJsonString())).Throws<Exception>();
    }

    [Test]
    public async Task SchemaCSharp_2000Columns_IsShortenedByLines()
    {
        var path = Wide(2000);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_schema", new { path, csharpTypeName = "Wide" });

        var json = result.Structured();
        await Assert.That(TextBytes(result) <= Limit).IsTrue();
        await Assert.That(json["omitted"]!["lines"]!.GetValue<int>() > 0).IsTrue();
        await Assert.That(json["csharp"]!.GetValue<string>()).EndsWith("\n");
        await Assert.That(result.Summary()).Contains("incomplete");
    }

    [Test]
    public async Task Preview_2000Columns_LeavesOutColumns()
    {
        var path = Wide(2000);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path });

        var json = result.Structured();
        await Assert.That(TextBytes(result) <= Limit).IsTrue();
        var columns = json["columns"]!.AsArray().Count;
        await Assert.That(columns + json["omitted"]!["columns"]!.GetValue<int>()).IsEqualTo(2000);
        foreach (var row in json["rows"]!.AsArray())
        {
            await Assert.That(row!["values"]!.AsArray().Count).IsEqualTo(columns);
        }
    }

    [Test]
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
        await Assert.That(TextBytes(result) <= Limit).IsTrue();
        await Assert.That(json["valid"]!.GetValue<bool>()).IsTrue();
        await Assert.That(json["columns"]!.AsArray().Count + json["omitted"]!["columns"]!.GetValue<int>()).IsEqualTo(2000);
    }

    [Test]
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
        await Assert.That(TextBytes(result) <= Limit).IsTrue();
        await Assert.That(json["rows"]!.AsArray().Count + json["omitted"]!["rows"]!.GetValue<int>()).IsEqualTo(100);
        await Assert.That(json["omitted"]!["columns"]).IsNull();
    }

    [Test]
    public async Task Inspect_NonAsciiWideFile_StaysUnderTheLimit()
    {
        var text = new StringBuilder();
        text.AppendJoin(',', Enumerable.Range(0, 800).Select(c => $"Kolom_é€_{c}")).Append('\n');
        text.AppendJoin(',', Enumerable.Range(0, 800).Select(c => $"waarde_ü€_{c}")).Append('\n');
        var path = _folder.File("unicode.csv", text.ToString());
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_inspect", new { path });

        await Assert.That(TextBytes(result) <= Limit).IsTrue();
        await Assert.That(Encoding.UTF8.GetByteCount(result.StructuredContent!.Value.GetRawText()) <= Limit).IsTrue();
    }

    [Test]
    public async Task SmallResult_HasNoOmittedProperty()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        foreach (var tool in new[] { "csv_inspect", "csv_schema", "csv_preview" })
        {
            var result = await mcp.CallAsync(tool, new { path });
            await Assert.That(result.Structured()["omitted"]).IsNull();
            await Assert.That(result.Summary()).DoesNotContain("shortened");
        }
    }
}
