using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tool.Tests;

public class PreviewToolTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    private static string?[] Values(JsonNode row) => row["values"]!.AsArray().Select(v => v?.GetValue<string>()).ToArray();

    private static async Task AssertValues(JsonNode row, params string?[] expected)
        => await Assert.That(Values(row)).IsEquivalentTo(expected, CollectionOrdering.Matching);

    private string Numbered(int rows)
    {
        var text = new StringBuilder("Id,Name\n");
        for (var i = 1; i <= rows; i++) text.Append($"{i},name{i}\n");
        return _folder.File("numbered.csv", text.ToString());
    }

    [Test]
    public async Task Preview_DecimalComma_ReturnsRowsAsText()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path, rows = 2 })).Structured();

        await Assert.That(json["columns"]!.AsArray().Select(c => c!.GetValue<string>())).IsEquivalentTo(["Name", "Amount"], CollectionOrdering.Matching);
        var rows = json["rows"]!.AsArray();
        await Assert.That(rows.Count).IsEqualTo(2);
        await AssertValues(rows[0]!, "Jan", "1.234,56");
        await Assert.That(rows[0]!["line"]!.GetValue<long>()).IsEqualTo(2);
        await AssertValues(rows[1]!, "Piet", "12,00");
        await Assert.That(rows[1]!["line"]!.GetValue<long>()).IsEqualTo(3);
        await Assert.That(json["dialect"]!["delimiter"]!.GetValue<string>()).IsEqualTo(";");
        await Assert.That(json["rowsCapped"]!.GetValue<bool>()).IsFalse();
        await Assert.That(json["more"]!.GetValue<bool>()).IsFalse();
        await Assert.That(json["omitted"]).IsNull();
    }

    [Test]
    public async Task Preview_QuotedLineBreak_LinesAreWhereTheRowsStart()
    {
        var path = _folder.File("notes.csv", "Id,Note\n1,\"two\nlines\"\n2,plain\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path })).Structured();

        var rows = json["rows"]!.AsArray();
        await Assert.That(rows[0]!["line"]!.GetValue<long>()).IsEqualTo(2);
        await Assert.That(rows[1]!["line"]!.GetValue<long>()).IsEqualTo(4);
    }

    [Test]
    public async Task Preview_Default_Returns20Rows()
    {
        var path = Numbered(50);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path })).Structured();

        await Assert.That(json["rows"]!.AsArray().Count).IsEqualTo(20);
        await Assert.That(json["more"]!.GetValue<bool>()).IsTrue();
    }

    [Test]
    public async Task Preview_TooManyRows_IsCappedAt100()
    {
        var path = Numbered(150);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path, rows = 1000 });

        var json = result.Structured();
        await Assert.That(json["rows"]!.AsArray().Count).IsEqualTo(100);
        await Assert.That(json["rowsCapped"]!.GetValue<bool>()).IsTrue();
        await Assert.That(json["rowsRequested"]!.GetValue<int>()).IsEqualTo(1000);
        await Assert.That(result.Summary()).Contains("The request for 1000 rows was capped at 100.");
    }

    [Test]
    public async Task Preview_Offset_StartsAtThatDataRow()
    {
        var path = Numbered(10);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path, offset = 8, rows = 5 })).Structured();

        var rows = json["rows"]!.AsArray();
        await Assert.That(rows.Count).IsEqualTo(2);
        await AssertValues(rows[0]!, "9", "name9");
        await AssertValues(rows[1]!, "10", "name10");
        await Assert.That(rows.Select(r => r!["line"]!.GetValue<long>())).IsEquivalentTo([10L, 11L], CollectionOrdering.Matching);
        await Assert.That(json["more"]!.GetValue<bool>()).IsFalse();
        await Assert.That(json["offset"]!.GetValue<int>()).IsEqualTo(8);
    }

    [Test]
    public async Task Preview_OffsetPastTheEnd_ReturnsNoRows()
    {
        var path = Numbered(3);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path, offset = 10 });

        await Assert.That(result.Structured()["rows"]!.AsArray()).IsEmpty();
        await Assert.That(result.Summary()).StartsWith("No rows from data row 10.");
    }

    [Test]
    public async Task Preview_LongValue_IsCutAndMarked()
    {
        var path = _folder.File("long.csv", $"Id,Text\n1,{new string('x', 300)}\n2,short\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var rows = (await mcp.CallAsync("csv_preview", new { path })).Structured()["rows"]!.AsArray();

        await Assert.That(Values(rows[0]!)[1]).IsEqualTo(new string('x', 200));
        await Assert.That(rows[0]!["truncated"]!.AsArray().Select(i => i!.GetValue<int>())).IsEquivalentTo([1], CollectionOrdering.Matching);
        await Assert.That(rows[1]!["truncated"]!.AsArray()).IsEmpty();
    }

    [Test]
    public async Task Preview_LineNumbers_CountHeaderEmptyAndCommentLines()
    {
        var path = _folder.File("gaps.csv", "a,b\n1,2\n\n# note\n3,4\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var rows = (await mcp.CallAsync("csv_preview", new { path, hasHeaders = true })).Structured()["rows"]!.AsArray();

        await Assert.That(rows.Select(r => r!["line"]!.GetValue<long>())).IsEquivalentTo([2L, 5L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Preview_ShortRow_HasNullForMissingFields()
    {
        var path = _folder.File("short.csv", "a,b,c\n1,2,3\n4,5\n6,7,8\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var rows = (await mcp.CallAsync("csv_preview", new { path, hasHeaders = true })).Structured()["rows"]!.AsArray();

        await Assert.That(rows.Count).IsEqualTo(3);
        await AssertValues(rows[1]!, "4", "5", null);
    }

    [Test]
    public async Task Preview_GivenDelimiter_IsUsed()
    {
        var path = _folder.File("pipes.csv", "a|b\n1|2\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path, delimiter = "|", hasHeaders = true })).Structured();

        await AssertValues(json["rows"]![0]!, "1", "2");
    }

    [Test]
    [Arguments(-1, 20, "The offset must be 0 or more, not -1.")]
    [Arguments(0, 0, "The number of rows must be at least 1, not 0.")]
    public async Task Preview_InvalidRange_IsAToolError(int offset, int rows, string message)
    {
        var path = Numbered(3);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path, offset, rows });

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Summary()).IsEqualTo(message);
    }
}
