using System.Text;
using System.Text.Json.Nodes;

namespace Net.Code.Csv.Tool.Tests;

public class PreviewToolTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    private static string?[] Values(JsonNode row) => row["values"]!.AsArray().Select(v => v?.GetValue<string>()).ToArray();

    private static void AssertValues(JsonNode row, params string?[] expected)
        => Assert.Equal<IEnumerable<string?>>(expected, Values(row));

    private string Numbered(int rows)
    {
        var text = new StringBuilder("Id,Name\n");
        for (var i = 1; i <= rows; i++) text.Append($"{i},name{i}\n");
        return _folder.File("numbered.csv", text.ToString());
    }

    [Fact]
    public async Task Preview_DecimalComma_ReturnsRowsAsText()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path, rows = 2 })).Structured();

        Assert.Equal(["Name", "Amount"], json["columns"]!.AsArray().Select(c => c!.GetValue<string>()));
        var rows = json["rows"]!.AsArray();
        Assert.Equal(2, rows.Count);
        AssertValues(rows[0]!, "Jan", "1.234,56");
        Assert.Equal(2, rows[0]!["line"]!.GetValue<long>());
        AssertValues(rows[1]!, "Piet", "12,00");
        Assert.Equal(3, rows[1]!["line"]!.GetValue<long>());
        Assert.Equal(";", json["dialect"]!["delimiter"]!.GetValue<string>());
        Assert.False(json["rowsCapped"]!.GetValue<bool>());
        Assert.False(json["more"]!.GetValue<bool>());
        Assert.Null(json["omitted"]);
    }

    [Fact]
    public async Task Preview_QuotedLineBreak_LinesAreWhereTheRowsStart()
    {
        var path = _folder.File("notes.csv", "Id,Note\n1,\"two\nlines\"\n2,plain\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path })).Structured();

        var rows = json["rows"]!.AsArray();
        Assert.Equal(2, rows[0]!["line"]!.GetValue<long>());
        Assert.Equal(4, rows[1]!["line"]!.GetValue<long>());
    }

    [Fact]
    public async Task Preview_Default_Returns20Rows()
    {
        var path = Numbered(50);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path })).Structured();

        Assert.Equal(20, json["rows"]!.AsArray().Count);
        Assert.True(json["more"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Preview_TooManyRows_IsCappedAt100()
    {
        var path = Numbered(150);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path, rows = 1000 });

        var json = result.Structured();
        Assert.Equal(100, json["rows"]!.AsArray().Count);
        Assert.True(json["rowsCapped"]!.GetValue<bool>());
        Assert.Equal(1000, json["rowsRequested"]!.GetValue<int>());
        Assert.Contains("The request for 1000 rows was capped at 100.", result.Summary());
    }

    [Fact]
    public async Task Preview_Offset_StartsAtThatDataRow()
    {
        var path = Numbered(10);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path, offset = 8, rows = 5 })).Structured();

        var rows = json["rows"]!.AsArray();
        Assert.Equal(2, rows.Count);
        AssertValues(rows[0]!, "9", "name9");
        AssertValues(rows[1]!, "10", "name10");
        Assert.Equal([10L, 11L], rows.Select(r => r!["line"]!.GetValue<long>()));
        Assert.False(json["more"]!.GetValue<bool>());
        Assert.Equal(8, json["offset"]!.GetValue<int>());
    }

    [Fact]
    public async Task Preview_OffsetPastTheEnd_ReturnsNoRows()
    {
        var path = Numbered(3);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path, offset = 10 });

        Assert.Empty(result.Structured()["rows"]!.AsArray());
        Assert.StartsWith("No rows from data row 10.", result.Summary());
    }

    [Fact]
    public async Task Preview_LongValue_IsCutAndMarked()
    {
        var path = _folder.File("long.csv", $"Id,Text\n1,{new string('x', 300)}\n2,short\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var rows = (await mcp.CallAsync("csv_preview", new { path })).Structured()["rows"]!.AsArray();

        Assert.Equal(new string('x', 200), Values(rows[0]!)[1]);
        Assert.Equal([1], rows[0]!["truncated"]!.AsArray().Select(i => i!.GetValue<int>()));
        Assert.Empty(rows[1]!["truncated"]!.AsArray());
    }

    [Fact]
    public async Task Preview_LineNumbers_CountHeaderEmptyAndCommentLines()
    {
        var path = _folder.File("gaps.csv", "a,b\n1,2\n\n# note\n3,4\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var rows = (await mcp.CallAsync("csv_preview", new { path, hasHeaders = true })).Structured()["rows"]!.AsArray();

        Assert.Equal([2L, 5L], rows.Select(r => r!["line"]!.GetValue<long>()));
    }

    [Fact]
    public async Task Preview_ShortRow_HasNullForMissingFields()
    {
        var path = _folder.File("short.csv", "a,b,c\n1,2,3\n4,5\n6,7,8\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var rows = (await mcp.CallAsync("csv_preview", new { path, hasHeaders = true })).Structured()["rows"]!.AsArray();

        Assert.Equal(3, rows.Count);
        AssertValues(rows[1]!, "4", "5", null);
    }

    [Fact]
    public async Task Preview_GivenDelimiter_IsUsed()
    {
        var path = _folder.File("pipes.csv", "a|b\n1|2\n");
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var json = (await mcp.CallAsync("csv_preview", new { path, delimiter = "|", hasHeaders = true })).Structured();

        AssertValues(json["rows"]![0]!, "1", "2");
    }

    [Theory]
    [InlineData(-1, 20, "The offset must be 0 or more, not -1.")]
    [InlineData(0, 0, "The number of rows must be at least 1, not 0.")]
    public async Task Preview_InvalidRange_IsAToolError(int offset, int rows, string message)
    {
        var path = Numbered(3);
        await using var mcp = await McpHarness.StartAsync(_folder.Path);

        var result = await mcp.CallAsync("csv_preview", new { path, offset, rows });

        Assert.True(result.IsError);
        Assert.Equal(message, result.Summary());
    }
}
