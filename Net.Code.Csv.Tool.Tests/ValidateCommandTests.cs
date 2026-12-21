using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Net.Code.Csv.Tool.Commands;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Tests;

public class ValidateCommandTests : IDisposable
{
    private const string Ages = "Id,Age\n1,42\n2,abc\n3,7\n";

    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    private static string Contract(string columns, string dialect = "\"delimiter\": \",\", \"hasHeaders\": true", int version = 1)
        => $$"""
           {
             "netcsv-schema": {{version}},
             "dialect": { {{dialect}} },
             "columns": [ {{columns}} ]
           }
           """;

    private const string IdAgeColumns = """{ "name": "Id", "type": "Int32" }, { "name": "Age", "type": "Int32" }""";

    private string AgesContract() => _folder.File("ages.schema.json", Contract(IdAgeColumns));

    private static async Task AssertCouldNotRun(CliResult result, params string[] expected)
    {
        await Assert.That(result.ExitCode).IsEqualTo(2);
        await Assert.That(result.Out).IsEqualTo("");
        await Assert.That(result.Err).StartsWith("netcsv: ");
        await Assert.That(result.Err.Split('\n', StringSplitOptions.RemoveEmptyEntries)).HasSingleItem();
        foreach (var text in expected) await Assert.That(result.Err).Contains(text);
    }

    [Test]
    public async Task Validate_CleanFile_ExitsWith0()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,42\n2,17\n3,7\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Err).IsEqualTo("");
        await Assert.That(result.Out).StartsWith("rows read 3, rejected 0, end of input reached\n");
        await Assert.That(result.Out).Contains("Age  Int32, 3 non-empty, 0 empty, min 7, max 42");
    }

    [Test]
    public async Task Validate_BadValue_ReportsTheRowAndExitsWith1()
    {
        var path = _folder.File("ages.csv", Ages);

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        await Assert.That(result.ExitCode).IsEqualTo(1);
        await Assert.That(result.Err).IsEqualTo("");
        await Assert.That(result.Out).StartsWith("rows read 2, rejected 1, end of input reached\n");
        await Assert.That(result.Out).Contains("conversion error, column 'Age': 1 row, line 3, value 'abc'");
    }

    [Test]
    public async Task Validate_BadValue_TextIsTheLibraryReport()
    {
        var path = _folder.File("ages.csv", Ages);
        var report = new CsvReadReport();
        var dialect = new CsvDialect(HasHeaders: true);
        var schema = new CsvSchemaBuilder().AddInt32("Id").AddInt32("Age").Schema;
        using (var reader = ReadCsv.FromFile(dialect, path, report, schema,
                   Impl.CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip }))
        {
            while (reader.Read()) { }
        }

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        await Assert.That(result.Out).IsEqualTo(report.ToString());
    }

    [Test]
    public async Task Validate_RejectedRows_ShowLineNumbersAndHint()
    {
        var path = _folder.File("dates.csv", "Id,Date\n1,12/24/2026\n2,25/12/2026\n3,01/02/2026\n4,31/01/2026\n");
        var contract = _folder.File("dates.schema.json", Contract("""{ "name": "Id", "type": "Int32" }, { "name": "Date", "type": "DateTime", "format": "MM/dd/yyyy" }"""));

        var result = Netcsv.Run("validate", path, "--schema", contract);

        await Assert.That(result.ExitCode).IsEqualTo(1);
        await Assert.That(result.Out).Contains("rows read 2, rejected 2");
        await Assert.That(result.Out).Contains("column 'Date': 2 rows, lines 3, 5, value '25/12/2026'; The value looks day-first");
    }

    [Test]
    public async Task Validate_DecimalCommaContract_ReadsTheValues()
    {
        var path = _folder.File("orders.csv", "Name;Amount;Date\nJan;1.234,56;25/12/2026\nPiet;12,00;03/04/2026\n");
        var contract = _folder.File("orders.schema.json", Contract(
            """{ "name": "Name", "type": "String" }, { "name": "Amount", "type": "Decimal" }, { "name": "Date", "type": "DateTime", "format": "dd/MM/yyyy" }""",
            "\"delimiter\": \";\", \"hasHeaders\": true, \"decimalSeparator\": \",\", \"groupSeparator\": \".\""));

        var result = Netcsv.Run("validate", path, "--schema", contract, "--json");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        using var json = JsonDocument.Parse(result.Out);
        var amount = json.RootElement.GetProperty("columns")[1];
        await Assert.That(amount.GetProperty("type").GetString()).IsEqualTo("Decimal");
        await Assert.That(amount.GetProperty("min").GetString()).IsEqualTo("12.00");
        await Assert.That(amount.GetProperty("max").GetString()).IsEqualTo("1234.56");
        var date = json.RootElement.GetProperty("columns")[2];
        await Assert.That(date.GetProperty("min").GetString()).IsEqualTo("2026-04-03");
        await Assert.That(date.GetProperty("max").GetString()).IsEqualTo("2026-12-25");
    }

    [Test]
    public async Task Validate_SchemaOutput_ValidatesTheSameFile()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var contract = _folder.Combine("orders.schema.json");
        await Assert.That(Netcsv.Run("schema", path, "--out", contract).ExitCode).IsEqualTo(0);

        var result = Netcsv.Run("validate", path, "--schema", contract);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).StartsWith("rows read 2, rejected 0");
    }

    [Test]
    public async Task Validate_QuotedLineBreak_RejectionLineIsWhereTheRowStarts()
    {
        var path = _folder.File("ages.csv", "Id,Age\n\"1\nb\",42\n2,abc\n");
        var contract = _folder.File("text.schema.json", Contract("""{ "name": "Id", "type": "String" }, { "name": "Age", "type": "Int32" }"""));

        var result = Netcsv.Run("validate", path, "--schema", contract, "--json");

        await Assert.That(result.ExitCode).IsEqualTo(1);
        using var json = JsonDocument.Parse(result.Out);
        var rejection = await Assert.That(json.RootElement.GetProperty("rejections").EnumerateArray()).HasSingleItem();
        await Assert.That(rejection.GetProperty("lines").EnumerateArray().Select(l => l.GetInt64())).IsEquivalentTo([4L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Validate_Json_HasTheDocumentedShape()
    {
        var path = _folder.File("ages.csv", Ages);

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        await Assert.That(result.ExitCode).IsEqualTo(1);
        await Assert.That(result.Err).IsEqualTo("");
        await Assert.That(result.Out).EndsWith("}\n");
        await Assert.That(result.Out).DoesNotContain("\r");
        using var json = JsonDocument.Parse(result.Out);
        var root = json.RootElement;
        await Assert.That(root.EnumerateObject().Select(p => p.Name)).IsEquivalentTo(["valid", "rowsRead", "rowsRejected", "completed", "rejections", "emptyValues", "columns"], CollectionOrdering.Matching);
        await Assert.That(root.GetProperty("valid").GetBoolean()).IsFalse();
        await Assert.That(root.GetProperty("rowsRead").GetInt64()).IsEqualTo(2);
        await Assert.That(root.GetProperty("rowsRejected").GetInt64()).IsEqualTo(1);
        await Assert.That(root.GetProperty("completed").GetBoolean()).IsTrue();

        var rejection = await Assert.That(root.GetProperty("rejections").EnumerateArray()).HasSingleItem();
        await Assert.That(rejection.EnumerateObject().Select(p => p.Name)).IsEquivalentTo(["reason", "column", "count", "lines", "value", "hint"], CollectionOrdering.Matching);
        await Assert.That(rejection.GetProperty("reason").GetString()).IsEqualTo("conversion");
        await Assert.That(rejection.GetProperty("column").GetString()).IsEqualTo("Age");
        await Assert.That(rejection.GetProperty("count").GetInt64()).IsEqualTo(1);
        await Assert.That(rejection.GetProperty("lines").EnumerateArray().Select(l => l.GetInt64())).IsEquivalentTo([3L], CollectionOrdering.Matching);
        await Assert.That(rejection.GetProperty("value").GetString()).IsEqualTo("abc");

        await Assert.That(root.GetProperty("emptyValues").EnumerateArray()).IsEmpty();

        var age = root.GetProperty("columns")[1];
        await Assert.That(age.EnumerateObject().Select(p => p.Name)).IsEquivalentTo(["name", "type", "nullable", "nonEmpty", "empty", "min", "max", "maxLength"], CollectionOrdering.Matching);
        await Assert.That(age.GetProperty("name").GetString()).IsEqualTo("Age");
        await Assert.That(age.GetProperty("type").GetString()).IsEqualTo("Int32");
        await Assert.That(age.GetProperty("nullable").GetBoolean()).IsFalse();
        await Assert.That(age.GetProperty("nonEmpty").GetInt64()).IsEqualTo(2);
        await Assert.That(age.GetProperty("min").GetString()).IsEqualTo("7");
        await Assert.That(age.GetProperty("max").GetString()).IsEqualTo("42");
        await Assert.That(age.GetProperty("maxLength").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task Validate_Json_IsStable()
    {
        var path = _folder.File("ages.csv", Ages);
        var contract = AgesContract();

        var first = Netcsv.Run("validate", path, "--schema", contract, "--json");
        var second = Netcsv.Run("validate", path, "--schema", contract, "--json");

        await Assert.That(second.Out).IsEqualTo(first.Out);
    }

    [Test]
    public async Task Validate_InlineContract_GivesTheSameJsonAsTheCommandLine()
    {
        var path = _folder.File("ages.csv", Ages);
        var contractPath = AgesContract();
        var contract = SchemaContractMapping.Parse(File.ReadAllText(contractPath));

        var inline = ValidateCommand.Run(new ValidateRequest(path, Contract: contract));
        var cli = Netcsv.Run("validate", path, "--schema", contractPath, "--json");

        await Assert.That(inline.ToJson()).IsEqualTo(cli.Out);
        await Assert.That(inline.ExitCode).IsEqualTo(ExitCodes.RowsRejected);
        await Assert.That(inline.Report.RowsRejected).IsEqualTo(1);
    }

    [Test]
    public async Task Validate_ContractAndPathBoth_AreRefused()
    {
        var path = _folder.File("ages.csv", Ages);
        var contractPath = AgesContract();
        var contract = SchemaContractMapping.Load(contractPath);

        var both = Assert.ThrowsExactly<NetcsvException>(() => ValidateCommand.Run(new ValidateRequest(path, contractPath, contract)));
        var none = Assert.ThrowsExactly<NetcsvException>(() => ValidateCommand.Run(new ValidateRequest(path)));

        await Assert.That(both.Message).Contains("not both");
        await Assert.That(none.Message).Contains("No schema contract");
    }

    [Test]
    public async Task Validate_UnknownVersion_ExitsWith2()
    {
        var path = _folder.File("data.csv", Ages);
        var contract = _folder.File("s.json", Contract(IdAgeColumns, version: 2));

        var result = Netcsv.Run("validate", path, "--schema", contract);

        await AssertCouldNotRun(result, "Unsupported schema contract version 2");
    }

    [Test]
    public async Task Validate_MissingFile_ExitsWith2()
    {
        var path = _folder.Combine("missing.csv");

        await AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", AgesContract()), path);
    }

    [Test]
    public async Task Validate_MissingContract_ExitsWith2()
    {
        var path = _folder.File("ages.csv", Ages);
        var contract = _folder.Combine("missing.schema.json");

        await AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", contract), contract);
    }

    [Test]
    public async Task Validate_WithoutSchemaOption_IsAUsageError()
    {
        var path = _folder.File("ages.csv", Ages);

        await AssertCouldNotRun(Netcsv.Run("validate", path), "--schema");
    }

    [Test]
    [Arguments("--has-headers", "true")]
    [Arguments("--max-rows", "10")]
    public async Task Validate_DetectionOnlyOptions_AreUsageErrors(string option, string value)
    {
        var path = _folder.File("ages.csv", Ages);

        await AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", AgesContract(), option, value), option);
    }

    [Test]
    public async Task Validate_DelimiterOverride_ReplacesTheContractDelimiter()
    {
        var path = _folder.File("ages.csv", "Id;Age\n1;42\n2;7\n");

        var withContract = Netcsv.Run("validate", path, "--schema", AgesContract());
        var overridden = Netcsv.Run("validate", path, "--schema", AgesContract(), "-d", ";");

        await Assert.That(withContract.ExitCode).IsEqualTo(2);
        await Assert.That(overridden.ExitCode).IsEqualTo(0);
        await Assert.That(overridden.Out).StartsWith("rows read 2, rejected 0");
    }

    [Test]
    public async Task Validate_EncodingOverride_ReplacesTheContractEncoding()
    {
        var path = _folder.File("data.csv", "Naam,Straße\nRené,Liège\n", Encoding.Latin1);
        var contract = _folder.File("data.schema.json", Contract(
            """{ "name": "Naam", "type": "String" }, { "name": "Straße", "type": "String" }""",
            "\"delimiter\": \",\", \"hasHeaders\": true, \"encoding\": \"utf-8\""));

        var withContract = Netcsv.Run("validate", path, "--schema", contract);
        var overridden = Netcsv.Run("validate", path, "--schema", contract, "--encoding", "windows-1252");

        await AssertCouldNotRun(withContract, "Straße");
        await Assert.That(overridden.ExitCode).IsEqualTo(0);
        await Assert.That(overridden.Out).Contains("Naam    String, 1 non-empty, 0 empty, max length 4");
    }

    [Test]
    public async Task Validate_UnknownEncoding_ExitsWith2()
    {
        var path = _folder.File("ages.csv", Ages);

        await AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", AgesContract(), "--encoding", "klingon"), "klingon");
    }

    [Test]
    public async Task Validate_HeaderWithoutAContractColumn_ExitsWith2()
    {
        var path = _folder.File("ages.csv", "Id,Years\n1,42\n");

        await AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", AgesContract()), "'Age'", "header");
    }

    [Test]
    public async Task Validate_ReorderedAndExtraColumns_AreReadByName()
    {
        var path = _folder.File("ages.csv", "Age,Name,Id\n42,Jan,1\n7,Piet,2\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).Contains("Age  Int32, 2 non-empty, 0 empty, min 7, max 42");
    }

    [Test]
    public async Task Validate_EmptyValueInColumnThatIsNotNullable_ExitsWith1()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,\n2,7\n3,\n");

        var text = Netcsv.Run("validate", path, "--schema", AgesContract());
        var json = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        await Assert.That(text.ExitCode).IsEqualTo(1);
        await Assert.That(text.Out).Contains("rows read 3, rejected 0");
        await Assert.That(text.Out).EndsWith("empty values in columns that are not nullable\n  column 'Age': 2 rows\n");
        using var document = JsonDocument.Parse(json.Out);
        await Assert.That(document.RootElement.GetProperty("valid").GetBoolean()).IsFalse();
        var empty = await Assert.That(document.RootElement.GetProperty("emptyValues").EnumerateArray()).HasSingleItem();
        await Assert.That(empty.GetProperty("column").GetString()).IsEqualTo("Age");
        await Assert.That(empty.GetProperty("count").GetInt64()).IsEqualTo(2);
    }

    [Test]
    public async Task Validate_EmptyValueInNullableColumn_IsValid()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,\n2,7\n");
        var contract = _folder.File("s.json", Contract("""{ "name": "Id", "type": "Int32" }, { "name": "Age", "type": "Int32", "nullable": true }"""));

        var result = Netcsv.Run("validate", path, "--schema", contract);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).Contains("Age  Int32, 1 non-empty, 1 empty");
    }

    [Test]
    public async Task Validate_MissingField_IsARejectedRow()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,2\n3\n4,5\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        await Assert.That(result.ExitCode).IsEqualTo(1);
        using var json = JsonDocument.Parse(result.Out);
        var rejection = await Assert.That(json.RootElement.GetProperty("rejections").EnumerateArray()).HasSingleItem();
        await Assert.That(rejection.GetProperty("reason").GetString()).IsEqualTo("missingField");
        await Assert.That(rejection.GetProperty("column").GetString()).IsEqualTo("Age");
        await Assert.That(rejection.GetProperty("lines").EnumerateArray().Select(l => l.GetInt64())).IsEquivalentTo([3L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Validate_HeaderOnly_IsValidWithEveryContractColumn()
    {
        var path = _folder.File("ages.csv", "Id,Age\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        using var json = JsonDocument.Parse(result.Out);
        await Assert.That(json.RootElement.GetProperty("rowsRead").GetInt64()).IsEqualTo(0);
        await Assert.That(json.RootElement.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("name").GetString())).IsEquivalentTo(new string?[] { "Id", "Age" }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Validate_ShortFirstDataLine_IsARejectedRow()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1\n2,3\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        await Assert.That(result.ExitCode).IsEqualTo(1);
        await Assert.That(result.Out).Contains("missing field, column 'Age': 1 row, line 2");
    }

    [Test]
    public async Task Validate_ValueOutOfRange_IsARejectedRow()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,42\n2,99999999999\n3,7\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        await Assert.That(result.ExitCode).IsEqualTo(1);
        await Assert.That(result.Err).IsEqualTo("");
        await Assert.That(result.Out).StartsWith("rows read 2, rejected 1");
        await Assert.That(result.Out).Contains("column 'Age'");
        await Assert.That(result.Out).Contains("line 3");
        await Assert.That(result.Out).Contains("99999999999");
    }

    [Test]
    public async Task Validate_ValueOutOfRange_Json()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,42\n2,99999999999\n3,7\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        await Assert.That(result.ExitCode).IsEqualTo(1);
        using var json = JsonDocument.Parse(result.Out);
        var rejection = json.RootElement.GetProperty("rejections")[0];
        await Assert.That(rejection.GetProperty("reason").GetString()).IsEqualTo("conversion");
        await Assert.That(rejection.GetProperty("column").GetString()).IsEqualTo("Age");
        await Assert.That(rejection.GetProperty("lines")[0].GetInt64()).IsEqualTo(3);
        await Assert.That(rejection.GetProperty("value").GetString()).IsEqualTo("99999999999");
    }

    [Test]
    public async Task Validate_LongValue_IsShortenedInJson()
    {
        var longValue = new string('x', 150);
        var path = _folder.File("ages.csv", $"Id,Age\n1,{longValue}\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        using var json = JsonDocument.Parse(result.Out);
        var value = json.RootElement.GetProperty("rejections")[0].GetProperty("value").GetString();
        await Assert.That(value).IsEqualTo(new string('x', 100) + "...");
    }

    [Test]
    public async Task Validate_LargeFile_KeepsFiveLinesPerGroup()
    {
        var path = _folder.Combine("large.csv");
        using (var writer = new StreamWriter(path))
        {
            writer.Write("Id,Age\n");
            for (var i = 1; i <= 20_000; i++) writer.Write(i % 2 == 0 ? $"{i},n/a\n" : $"{i},{i % 100}\n");
        }

        var result = ValidateCommand.Run(new ValidateRequest(path, AgesContract()));

        await Assert.That(result.Report.RowsRead).IsEqualTo(10_000);
        var rejection = await Assert.That(result.Report.Rejections).HasSingleItem();
        await Assert.That(rejection.Count).IsEqualTo(10_000);
        await Assert.That(rejection.Lines).IsEquivalentTo([3L, 5, 7, 9, 11], CollectionOrdering.Matching);
    }
}
