using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Tests;

public class InspectCommandTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    [Test]
    public async Task Inspect_SemicolonFile_PrintsReport()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("inspect", path);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Err).IsEqualTo("");
        await Assert.That(result.Out).Contains("delimiter  ';' (high)");
        await Assert.That(result.Out).Contains("decimal ','");
        await Assert.That(result.Out).Matches(@"(?m)^  Amount\s+Decimal");
    }

    [Test]
    public async Task Inspect_TextOutput_IsTheLibraryReport()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("inspect", path);

        await Assert.That(result.Out).IsEqualTo(CsvInspector.InspectFile(path).ToString());
    }

    [Test]
    public async Task Inspect_Json_PrintsOneObject()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("inspect", path, "--json");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Err).IsEqualTo("");
        using var json = JsonDocument.Parse(result.Out);
        var root = json.RootElement;
        await Assert.That(root.ValueKind).IsEqualTo(JsonValueKind.Object);
        await Assert.That(root.GetProperty("dialect").GetProperty("delimiter").GetString()).IsEqualTo(";");
        await Assert.That(root.GetProperty("columns").GetArrayLength()).IsEqualTo(2);
        var amount = root.GetProperty("columns")[1];
        await Assert.That(amount.GetProperty("name").GetString()).IsEqualTo("Amount");
        await Assert.That(amount.GetProperty("type").GetString()).IsEqualTo("Decimal");
        await Assert.That(root.GetProperty("dialect").GetProperty("decimalSeparator").GetString()).IsEqualTo(",");
        await Assert.That(root.GetProperty("confidence").GetProperty("delimiter").GetString()).IsEqualTo("high");
    }

    [Test]
    public async Task Inspect_Json_HasEveryDocumentedProperty()
    {
        var path = _folder.File("data.csv", "Id,When\n1,25/12/2026\n2,\n3,x\n");

        var result = Netcsv.Run("inspect", path, "--json");

        using var json = JsonDocument.Parse(result.Out);
        var root = json.RootElement;
        await Assert.That(root.EnumerateObject().Select(p => p.Name)).IsEquivalentTo(["rowsSampled", "reachedEnd", "estimatedRows", "dialect", "confidence", "ambiguousNumbers", "columns", "anomalyCount", "anomalies"], CollectionOrdering.Matching);
        await Assert.That(root.GetProperty("dialect").EnumerateObject().Select(p => p.Name)).IsEquivalentTo(["delimiter", "quote", "escape", "comment", "hasHeaders", "encoding", "decimalSeparator", "groupSeparator"], CollectionOrdering.Matching);
        await Assert.That(root.GetProperty("confidence").EnumerateObject().Select(p => p.Name)).IsEquivalentTo(["encoding", "delimiter", "header", "numberFormat"], CollectionOrdering.Matching);
        await Assert.That(root.GetProperty("columns")[0].EnumerateObject().Select(p => p.Name)).IsEquivalentTo(["index", "name", "type", "nullable", "format", "formatConfidence", "formatAlternatives", "emptyCount", "nonFittingCount", "firstNonFittingLine", "examples"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Inspect_Json_ReportsAnomalies()
    {
        var path = _folder.File("data.csv", "a;b\n1;2\n3;4;5\n6;7\n");

        var result = Netcsv.Run("inspect", path, "--json");

        using var json = JsonDocument.Parse(result.Out);
        var root = json.RootElement;
        await Assert.That(root.GetProperty("anomalyCount").GetInt32()).IsEqualTo(1);
        var anomaly = root.GetProperty("anomalies")[0];
        await Assert.That(anomaly.GetProperty("kind").GetString()).IsEqualTo("fieldCount");
        await Assert.That(anomaly.GetProperty("lineNumber").GetInt64()).IsEqualTo(3);
        await Assert.That(anomaly.GetProperty("columnIndex").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(anomaly.GetProperty("message").GetString()).IsEqualTo("3 fields, expected 2");
    }

    [Test]
    public async Task Inspect_Json_NamesTheColumnOfATypeMismatch()
    {
        var lines = Enumerable.Range(1, 99).Select(i => $"{i};x").ToList();
        lines.Insert(55, "n/a;x");
        var path = _folder.File("data.csv", "Id;Name\n" + string.Join("\n", lines) + "\n");

        var result = Netcsv.Run("inspect", path, "--json");

        using var json = JsonDocument.Parse(result.Out);
        var anomaly = json.RootElement.GetProperty("anomalies")[0];
        await Assert.That(anomaly.GetProperty("kind").GetString()).IsEqualTo("typeMismatch");
        await Assert.That(anomaly.GetProperty("lineNumber").GetInt64()).IsEqualTo(57);
        await Assert.That(anomaly.GetProperty("columnIndex").GetInt32()).IsEqualTo(0);
        await Assert.That(anomaly.GetProperty("columnName").GetString()).IsEqualTo("Id");
        await Assert.That(anomaly.GetProperty("value").GetString()).IsEqualTo("n/a");
        await Assert.That(json.RootElement.GetProperty("columns")[0].GetProperty("firstNonFittingLine").GetInt64()).IsEqualTo(57);
    }

    [Test]
    public async Task Inspect_Json_WritesNonAsciiAndQuotesReadably()
    {
        var path = _folder.File("data.csv", "Naam;Café\n\"a\";é\n\"b\";è\n");

        var result = Netcsv.Run("inspect", path, "--json");

        await Assert.That(result.Out).Contains("\"name\": \"Café\"");
        await Assert.That(result.Out).Contains("\"quote\": \"\\\"\"");
    }

    [Test]
    public async Task Inspect_ForcedDelimiter_IsGiven()
    {
        var path = _folder.File("data.csv", "a|b\n1|2\n");

        var result = Netcsv.Run("inspect", path, "--delimiter", "|");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).Contains("delimiter  '|' (given)");
    }

    [Test]
    public async Task Inspect_ForcedDelimiter_IsGivenInJson()
    {
        var path = _folder.File("data.csv", "a|b\n1|2\n");

        var result = Netcsv.Run("inspect", path, "-d", "|", "--json");

        using var json = JsonDocument.Parse(result.Out);
        await Assert.That(json.RootElement.GetProperty("dialect").GetProperty("delimiter").GetString()).IsEqualTo("|");
        await Assert.That(json.RootElement.GetProperty("confidence").GetProperty("delimiter").GetString()).IsEqualTo("given");
        await Assert.That(json.RootElement.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("type").GetString())).IsEquivalentTo(new string?[] { "Int32", "Int32" }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Inspect_TabDelimiter_ByName()
    {
        var path = _folder.File("data.tsv", "a\tb\n1\t2\n");

        var result = Netcsv.Run("inspect", path, "--delimiter", "tab");

        await Assert.That(result.Out).Contains("delimiter  tab (given)");
    }

    [Test]
    public async Task Inspect_HasHeadersOverride()
    {
        var path = _folder.File("data.csv", "a,b\nc,d\ne,f\n");

        var withHeader = Netcsv.Run("inspect", path, "--has-headers", "true");
        var without = Netcsv.Run("inspect", path, "--has-headers", "false");

        await Assert.That(withHeader.Out).Contains("header     yes (given)");
        await Assert.That(without.Out).Contains("header     no (given)");
        await Assert.That(without.Out).Contains("Column0");
    }

    [Test]
    public async Task Inspect_HasHeadersAlone_MeansTrue()
    {
        var path = _folder.File("data.csv", "a,b\nc,d\ne,f\n");

        var before = Netcsv.Run("inspect", "--has-headers", path);
        var after = Netcsv.Run("inspect", path, "--has-headers");

        await Assert.That(before.ExitCode).IsEqualTo(0);
        await Assert.That(before.Out).Contains("header     yes (given)");
        await Assert.That(after.Out).Contains("header     yes (given)");
    }

    [Test]
    public async Task Inspect_MaxRows_LimitsTheSample()
    {
        var path = _folder.File("data.csv", "a,b\n1,2\n3,4\n5,6\n");

        var result = Netcsv.Run("inspect", path, "--max-rows", "1", "--json");

        using var json = JsonDocument.Parse(result.Out);
        await Assert.That(json.RootElement.GetProperty("rowsSampled").GetInt32()).IsEqualTo(1);
        await Assert.That(json.RootElement.GetProperty("reachedEnd").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task Inspect_EncodingOverride_DecodesTheFile()
    {
        var path = _folder.File("data.csv", "Naam;Stad\nRené;Liège\n", Encoding.Latin1);

        var result = Netcsv.Run("inspect", path, "--encoding", "windows-1252", "--json");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        using var json = JsonDocument.Parse(result.Out);
        await Assert.That(json.RootElement.GetProperty("dialect").GetProperty("encoding").GetString()).IsEqualTo("windows-1252");
        await Assert.That(json.RootElement.GetProperty("confidence").GetProperty("encoding").GetString()).IsEqualTo("given");
        await Assert.That(json.RootElement.GetProperty("columns")[0].GetProperty("examples")[0].GetString()).IsEqualTo("René");
    }

    [Test]
    public async Task InspectCommand_Json_EqualsTheCommandLineOutput()
    {
        // The MCP server calls InspectCommand directly; its result must equal `netcsv inspect --json`.
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var core = InspectCommand.Run(new InspectRequest(path, new DetectionOverrides(Delimiter: ';'))).ToJson();
        var cli = Netcsv.Run("inspect", path, "--json", "--delimiter", ";").Out;

        await Assert.That(core).IsEqualTo(cli);
    }
}
