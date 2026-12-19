using System.Text;
using System.Text.Json;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Tests;

public class InspectCommandTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Inspect_SemicolonFile_PrintsReport()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("inspect", path);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Err);
        Assert.Contains("delimiter  ';' (high)", result.Out);
        Assert.Contains("decimal ','", result.Out);
        Assert.Matches(@"(?m)^  Amount\s+Decimal", result.Out);
    }

    [Fact]
    public void Inspect_TextOutput_IsTheLibraryReport()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("inspect", path);

        Assert.Equal(CsvInspector.InspectFile(path).ToString(), result.Out);
    }

    [Fact]
    public void Inspect_Json_PrintsOneObject()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("inspect", path, "--json");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Err);
        using var json = JsonDocument.Parse(result.Out);
        var root = json.RootElement;
        Assert.Equal(JsonValueKind.Object, root.ValueKind);
        Assert.Equal(";", root.GetProperty("dialect").GetProperty("delimiter").GetString());
        Assert.Equal(2, root.GetProperty("columns").GetArrayLength());
        var amount = root.GetProperty("columns")[1];
        Assert.Equal("Amount", amount.GetProperty("name").GetString());
        Assert.Equal("Decimal", amount.GetProperty("type").GetString());
        Assert.Equal(",", root.GetProperty("dialect").GetProperty("decimalSeparator").GetString());
        Assert.Equal("high", root.GetProperty("confidence").GetProperty("delimiter").GetString());
    }

    [Fact]
    public void Inspect_Json_HasEveryDocumentedProperty()
    {
        var path = _folder.File("data.csv", "Id,When\n1,25/12/2026\n2,\n3,x\n");

        var result = Netcsv.Run("inspect", path, "--json");

        using var json = JsonDocument.Parse(result.Out);
        var root = json.RootElement;
        Assert.Equal(
            ["rowsSampled", "reachedEnd", "estimatedRows", "dialect", "confidence", "ambiguousNumbers", "columns", "anomalyCount", "anomalies"],
            root.EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            ["delimiter", "quote", "escape", "comment", "hasHeaders", "encoding", "decimalSeparator", "groupSeparator"],
            root.GetProperty("dialect").EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            ["encoding", "delimiter", "header", "numberFormat"],
            root.GetProperty("confidence").EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            ["index", "name", "type", "nullable", "format", "formatConfidence", "formatAlternatives", "emptyCount", "nonFittingCount", "firstNonFittingLine", "examples"],
            root.GetProperty("columns")[0].EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public void Inspect_Json_ReportsAnomalies()
    {
        var path = _folder.File("data.csv", "a;b\n1;2\n3;4;5\n6;7\n");

        var result = Netcsv.Run("inspect", path, "--json");

        using var json = JsonDocument.Parse(result.Out);
        var root = json.RootElement;
        Assert.Equal(1, root.GetProperty("anomalyCount").GetInt32());
        var anomaly = root.GetProperty("anomalies")[0];
        Assert.Equal("fieldCount", anomaly.GetProperty("kind").GetString());
        Assert.Equal(3, anomaly.GetProperty("lineNumber").GetInt64());
        Assert.Equal(JsonValueKind.Null, anomaly.GetProperty("columnIndex").ValueKind);
        Assert.Equal("3 fields, expected 2", anomaly.GetProperty("message").GetString());
    }

    [Fact]
    public void Inspect_Json_NamesTheColumnOfATypeMismatch()
    {
        var lines = Enumerable.Range(1, 99).Select(i => $"{i};x").ToList();
        lines.Insert(55, "n/a;x");
        var path = _folder.File("data.csv", "Id;Name\n" + string.Join("\n", lines) + "\n");

        var result = Netcsv.Run("inspect", path, "--json");

        using var json = JsonDocument.Parse(result.Out);
        var anomaly = json.RootElement.GetProperty("anomalies")[0];
        Assert.Equal("typeMismatch", anomaly.GetProperty("kind").GetString());
        Assert.Equal(57, anomaly.GetProperty("lineNumber").GetInt64());
        Assert.Equal(0, anomaly.GetProperty("columnIndex").GetInt32());
        Assert.Equal("Id", anomaly.GetProperty("columnName").GetString());
        Assert.Equal("n/a", anomaly.GetProperty("value").GetString());
        Assert.Equal(57, json.RootElement.GetProperty("columns")[0].GetProperty("firstNonFittingLine").GetInt64());
    }

    [Fact]
    public void Inspect_Json_WritesNonAsciiAndQuotesReadably()
    {
        var path = _folder.File("data.csv", "Naam;Café\n\"a\";é\n\"b\";è\n");

        var result = Netcsv.Run("inspect", path, "--json");

        Assert.Contains("\"name\": \"Café\"", result.Out);
        Assert.Contains("\"quote\": \"\\\"\"", result.Out);
    }

    [Fact]
    public void Inspect_ForcedDelimiter_IsGiven()
    {
        var path = _folder.File("data.csv", "a|b\n1|2\n");

        var result = Netcsv.Run("inspect", path, "--delimiter", "|");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("delimiter  '|' (given)", result.Out);
    }

    [Fact]
    public void Inspect_ForcedDelimiter_IsGivenInJson()
    {
        var path = _folder.File("data.csv", "a|b\n1|2\n");

        var result = Netcsv.Run("inspect", path, "-d", "|", "--json");

        using var json = JsonDocument.Parse(result.Out);
        Assert.Equal("|", json.RootElement.GetProperty("dialect").GetProperty("delimiter").GetString());
        Assert.Equal("given", json.RootElement.GetProperty("confidence").GetProperty("delimiter").GetString());
        Assert.Equal(["Int32", "Int32"], json.RootElement.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("type").GetString()));
    }

    [Fact]
    public void Inspect_TabDelimiter_ByName()
    {
        var path = _folder.File("data.tsv", "a\tb\n1\t2\n");

        var result = Netcsv.Run("inspect", path, "--delimiter", "tab");

        Assert.Contains("delimiter  tab (given)", result.Out);
    }

    [Fact]
    public void Inspect_HasHeadersOverride()
    {
        var path = _folder.File("data.csv", "a,b\nc,d\ne,f\n");

        var withHeader = Netcsv.Run("inspect", path, "--has-headers", "true");
        var without = Netcsv.Run("inspect", path, "--has-headers", "false");

        Assert.Contains("header     yes (given)", withHeader.Out);
        Assert.Contains("header     no (given)", without.Out);
        Assert.Contains("Column0", without.Out);
    }

    [Fact]
    public void Inspect_HasHeadersAlone_MeansTrue()
    {
        var path = _folder.File("data.csv", "a,b\nc,d\ne,f\n");

        var before = Netcsv.Run("inspect", "--has-headers", path);
        var after = Netcsv.Run("inspect", path, "--has-headers");

        Assert.Equal(0, before.ExitCode);
        Assert.Contains("header     yes (given)", before.Out);
        Assert.Contains("header     yes (given)", after.Out);
    }

    [Fact]
    public void Inspect_MaxRows_LimitsTheSample()
    {
        var path = _folder.File("data.csv", "a,b\n1,2\n3,4\n5,6\n");

        var result = Netcsv.Run("inspect", path, "--max-rows", "1", "--json");

        using var json = JsonDocument.Parse(result.Out);
        Assert.Equal(1, json.RootElement.GetProperty("rowsSampled").GetInt32());
        Assert.False(json.RootElement.GetProperty("reachedEnd").GetBoolean());
    }

    [Fact]
    public void Inspect_EncodingOverride_DecodesTheFile()
    {
        var path = _folder.File("data.csv", "Naam;Stad\nRené;Liège\n", Encoding.Latin1);

        var result = Netcsv.Run("inspect", path, "--encoding", "windows-1252", "--json");

        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Out);
        Assert.Equal("windows-1252", json.RootElement.GetProperty("dialect").GetProperty("encoding").GetString());
        Assert.Equal("given", json.RootElement.GetProperty("confidence").GetProperty("encoding").GetString());
        Assert.Equal("René", json.RootElement.GetProperty("columns")[0].GetProperty("examples")[0].GetString());
    }

    [Fact]
    public void InspectCommand_Json_EqualsTheCommandLineOutput()
    {
        // The MCP server calls InspectCommand directly; its result must equal `netcsv inspect --json`.
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var core = InspectCommand.Run(new InspectRequest(path, new DetectionOverrides(Delimiter: ';'))).ToJson();
        var cli = Netcsv.Run("inspect", path, "--json", "--delimiter", ";").Out;

        Assert.Equal(cli, core);
    }
}
