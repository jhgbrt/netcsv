using System.Text;
using System.Text.Json;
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

    private static void AssertCouldNotRun(CliResult result, params string[] expected)
    {
        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Out);
        Assert.StartsWith("netcsv: ", result.Err);
        Assert.Single(result.Err.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        foreach (var text in expected) Assert.Contains(text, result.Err);
    }

    [Fact]
    public void Validate_CleanFile_ExitsWith0()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,42\n2,17\n3,7\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Err);
        Assert.StartsWith("rows read 3, rejected 0, end of input reached\n", result.Out);
        Assert.Contains("Age  Int32, 3 non-empty, 0 empty, min 7, max 42", result.Out);
    }

    [Fact]
    public void Validate_BadValue_ReportsTheRowAndExitsWith1()
    {
        var path = _folder.File("ages.csv", Ages);

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Err);
        Assert.StartsWith("rows read 2, rejected 1, end of input reached\n", result.Out);
        Assert.Contains("conversion error, column 'Age': 1 row, line 3, value 'abc'", result.Out);
    }

    [Fact]
    public void Validate_BadValue_TextIsTheLibraryReport()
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

        Assert.Equal(report.ToString(), result.Out);
    }

    [Fact]
    public void Validate_RejectedRows_ShowLineNumbersAndHint()
    {
        var path = _folder.File("dates.csv", "Id,Date\n1,12/24/2026\n2,25/12/2026\n3,01/02/2026\n4,31/01/2026\n");
        var contract = _folder.File("dates.schema.json", Contract("""{ "name": "Id", "type": "Int32" }, { "name": "Date", "type": "DateTime", "format": "MM/dd/yyyy" }"""));

        var result = Netcsv.Run("validate", path, "--schema", contract);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("rows read 2, rejected 2", result.Out);
        Assert.Contains("column 'Date': 2 rows, lines 3, 5, value '25/12/2026'; The value looks day-first", result.Out);
    }

    [Fact]
    public void Validate_DecimalCommaContract_ReadsTheValues()
    {
        var path = _folder.File("orders.csv", "Name;Amount;Date\nJan;1.234,56;25/12/2026\nPiet;12,00;03/04/2026\n");
        var contract = _folder.File("orders.schema.json", Contract(
            """{ "name": "Name", "type": "String" }, { "name": "Amount", "type": "Decimal" }, { "name": "Date", "type": "DateTime", "format": "dd/MM/yyyy" }""",
            "\"delimiter\": \";\", \"hasHeaders\": true, \"decimalSeparator\": \",\", \"groupSeparator\": \".\""));

        var result = Netcsv.Run("validate", path, "--schema", contract, "--json");

        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Out);
        var amount = json.RootElement.GetProperty("columns")[1];
        Assert.Equal("Decimal", amount.GetProperty("type").GetString());
        Assert.Equal("12.00", amount.GetProperty("min").GetString());
        Assert.Equal("1234.56", amount.GetProperty("max").GetString());
        var date = json.RootElement.GetProperty("columns")[2];
        Assert.Equal("2026-04-03", date.GetProperty("min").GetString());
        Assert.Equal("2026-12-25", date.GetProperty("max").GetString());
    }

    [Fact]
    public void Validate_SchemaOutput_ValidatesTheSameFile()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var contract = _folder.Combine("orders.schema.json");
        Assert.Equal(0, Netcsv.Run("schema", path, "--out", contract).ExitCode);

        var result = Netcsv.Run("validate", path, "--schema", contract);

        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith("rows read 2, rejected 0", result.Out);
    }

    [Fact]
    public void Validate_QuotedLineBreak_RejectionLineIsWhereTheRowStarts()
    {
        var path = _folder.File("ages.csv", "Id,Age\n\"1\nb\",42\n2,abc\n");
        var contract = _folder.File("text.schema.json", Contract("""{ "name": "Id", "type": "String" }, { "name": "Age", "type": "Int32" }"""));

        var result = Netcsv.Run("validate", path, "--schema", contract, "--json");

        Assert.Equal(1, result.ExitCode);
        using var json = JsonDocument.Parse(result.Out);
        var rejection = Assert.Single(json.RootElement.GetProperty("rejections").EnumerateArray());
        Assert.Equal([4L], rejection.GetProperty("lines").EnumerateArray().Select(l => l.GetInt64()));
    }

    [Fact]
    public void Validate_Json_HasTheDocumentedShape()
    {
        var path = _folder.File("ages.csv", Ages);

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Err);
        Assert.EndsWith("}\n", result.Out);
        Assert.DoesNotContain("\r", result.Out);
        using var json = JsonDocument.Parse(result.Out);
        var root = json.RootElement;
        Assert.Equal(
            ["valid", "rowsRead", "rowsRejected", "completed", "rejections", "emptyValues", "columns"],
            root.EnumerateObject().Select(p => p.Name));
        Assert.False(root.GetProperty("valid").GetBoolean());
        Assert.Equal(2, root.GetProperty("rowsRead").GetInt64());
        Assert.Equal(1, root.GetProperty("rowsRejected").GetInt64());
        Assert.True(root.GetProperty("completed").GetBoolean());

        var rejection = Assert.Single(root.GetProperty("rejections").EnumerateArray());
        Assert.Equal(
            ["reason", "column", "count", "lines", "value", "hint"],
            rejection.EnumerateObject().Select(p => p.Name));
        Assert.Equal("conversion", rejection.GetProperty("reason").GetString());
        Assert.Equal("Age", rejection.GetProperty("column").GetString());
        Assert.Equal(1, rejection.GetProperty("count").GetInt64());
        Assert.Equal([3L], rejection.GetProperty("lines").EnumerateArray().Select(l => l.GetInt64()));
        Assert.Equal("abc", rejection.GetProperty("value").GetString());

        Assert.Empty(root.GetProperty("emptyValues").EnumerateArray());

        var age = root.GetProperty("columns")[1];
        Assert.Equal(
            ["name", "type", "nullable", "nonEmpty", "empty", "min", "max", "maxLength"],
            age.EnumerateObject().Select(p => p.Name));
        Assert.Equal("Age", age.GetProperty("name").GetString());
        Assert.Equal("Int32", age.GetProperty("type").GetString());
        Assert.False(age.GetProperty("nullable").GetBoolean());
        Assert.Equal(2, age.GetProperty("nonEmpty").GetInt64());
        Assert.Equal("7", age.GetProperty("min").GetString());
        Assert.Equal("42", age.GetProperty("max").GetString());
        Assert.Equal(JsonValueKind.Null, age.GetProperty("maxLength").ValueKind);
    }

    [Fact]
    public void Validate_Json_IsStable()
    {
        var path = _folder.File("ages.csv", Ages);
        var contract = AgesContract();

        var first = Netcsv.Run("validate", path, "--schema", contract, "--json");
        var second = Netcsv.Run("validate", path, "--schema", contract, "--json");

        Assert.Equal(first.Out, second.Out);
    }

    [Fact]
    public void Validate_InlineContract_GivesTheSameJsonAsTheCommandLine()
    {
        var path = _folder.File("ages.csv", Ages);
        var contractPath = AgesContract();
        var contract = SchemaContractMapping.Parse(File.ReadAllText(contractPath));

        var inline = ValidateCommand.Run(new ValidateRequest(path, Contract: contract));
        var cli = Netcsv.Run("validate", path, "--schema", contractPath, "--json");

        Assert.Equal(cli.Out, inline.ToJson());
        Assert.Equal(ExitCodes.RowsRejected, inline.ExitCode);
        Assert.Equal(1, inline.Report.RowsRejected);
    }

    [Fact]
    public void Validate_ContractAndPathBoth_AreRefused()
    {
        var path = _folder.File("ages.csv", Ages);
        var contractPath = AgesContract();
        var contract = SchemaContractMapping.Load(contractPath);

        var both = Assert.Throws<NetcsvException>(() => ValidateCommand.Run(new ValidateRequest(path, contractPath, contract)));
        var none = Assert.Throws<NetcsvException>(() => ValidateCommand.Run(new ValidateRequest(path)));

        Assert.Contains("not both", both.Message);
        Assert.Contains("No schema contract", none.Message);
    }

    [Fact]
    public void Validate_UnknownVersion_ExitsWith2()
    {
        var path = _folder.File("data.csv", Ages);
        var contract = _folder.File("s.json", Contract(IdAgeColumns, version: 2));

        var result = Netcsv.Run("validate", path, "--schema", contract);

        AssertCouldNotRun(result, "Unsupported schema contract version 2");
    }

    [Fact]
    public void Validate_MissingFile_ExitsWith2()
    {
        var path = _folder.Combine("missing.csv");

        AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", AgesContract()), path);
    }

    [Fact]
    public void Validate_MissingContract_ExitsWith2()
    {
        var path = _folder.File("ages.csv", Ages);
        var contract = _folder.Combine("missing.schema.json");

        AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", contract), contract);
    }

    [Fact]
    public void Validate_WithoutSchemaOption_IsAUsageError()
    {
        var path = _folder.File("ages.csv", Ages);

        AssertCouldNotRun(Netcsv.Run("validate", path), "--schema");
    }

    [Theory]
    [InlineData("--has-headers", "true")]
    [InlineData("--max-rows", "10")]
    public void Validate_DetectionOnlyOptions_AreUsageErrors(string option, string value)
    {
        var path = _folder.File("ages.csv", Ages);

        AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", AgesContract(), option, value), option);
    }

    [Fact]
    public void Validate_DelimiterOverride_ReplacesTheContractDelimiter()
    {
        var path = _folder.File("ages.csv", "Id;Age\n1;42\n2;7\n");

        var withContract = Netcsv.Run("validate", path, "--schema", AgesContract());
        var overridden = Netcsv.Run("validate", path, "--schema", AgesContract(), "-d", ";");

        Assert.Equal(2, withContract.ExitCode);
        Assert.Equal(0, overridden.ExitCode);
        Assert.StartsWith("rows read 2, rejected 0", overridden.Out);
    }

    [Fact]
    public void Validate_EncodingOverride_ReplacesTheContractEncoding()
    {
        var path = _folder.File("data.csv", "Naam,Straße\nRené,Liège\n", Encoding.Latin1);
        var contract = _folder.File("data.schema.json", Contract(
            """{ "name": "Naam", "type": "String" }, { "name": "Straße", "type": "String" }""",
            "\"delimiter\": \",\", \"hasHeaders\": true, \"encoding\": \"utf-8\""));

        var withContract = Netcsv.Run("validate", path, "--schema", contract);
        var overridden = Netcsv.Run("validate", path, "--schema", contract, "--encoding", "windows-1252");

        AssertCouldNotRun(withContract, "Straße");
        Assert.Equal(0, overridden.ExitCode);
        Assert.Contains("Naam    String, 1 non-empty, 0 empty, max length 4", overridden.Out);
    }

    [Fact]
    public void Validate_UnknownEncoding_ExitsWith2()
    {
        var path = _folder.File("ages.csv", Ages);

        AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", AgesContract(), "--encoding", "klingon"), "klingon");
    }

    [Fact]
    public void Validate_HeaderWithoutAContractColumn_ExitsWith2()
    {
        var path = _folder.File("ages.csv", "Id,Years\n1,42\n");

        AssertCouldNotRun(Netcsv.Run("validate", path, "--schema", AgesContract()), "'Age'", "header");
    }

    [Fact]
    public void Validate_ReorderedAndExtraColumns_AreReadByName()
    {
        var path = _folder.File("ages.csv", "Age,Name,Id\n42,Jan,1\n7,Piet,2\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Age  Int32, 2 non-empty, 0 empty, min 7, max 42", result.Out);
    }

    [Fact]
    public void Validate_EmptyValueInColumnThatIsNotNullable_ExitsWith1()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,\n2,7\n3,\n");

        var text = Netcsv.Run("validate", path, "--schema", AgesContract());
        var json = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        Assert.Equal(1, text.ExitCode);
        Assert.Contains("rows read 3, rejected 0", text.Out);
        Assert.EndsWith("empty values in columns that are not nullable\n  column 'Age': 2 rows\n", text.Out);
        using var document = JsonDocument.Parse(json.Out);
        Assert.False(document.RootElement.GetProperty("valid").GetBoolean());
        var empty = Assert.Single(document.RootElement.GetProperty("emptyValues").EnumerateArray());
        Assert.Equal("Age", empty.GetProperty("column").GetString());
        Assert.Equal(2, empty.GetProperty("count").GetInt64());
    }

    [Fact]
    public void Validate_EmptyValueInNullableColumn_IsValid()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,\n2,7\n");
        var contract = _folder.File("s.json", Contract("""{ "name": "Id", "type": "Int32" }, { "name": "Age", "type": "Int32", "nullable": true }"""));

        var result = Netcsv.Run("validate", path, "--schema", contract);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Age  Int32, 1 non-empty, 1 empty", result.Out);
    }

    [Fact]
    public void Validate_MissingField_IsARejectedRow()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,2\n3\n4,5\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        Assert.Equal(1, result.ExitCode);
        using var json = JsonDocument.Parse(result.Out);
        var rejection = Assert.Single(json.RootElement.GetProperty("rejections").EnumerateArray());
        Assert.Equal("missingField", rejection.GetProperty("reason").GetString());
        Assert.Equal("Age", rejection.GetProperty("column").GetString());
        Assert.Equal([3L], rejection.GetProperty("lines").EnumerateArray().Select(l => l.GetInt64()));
    }

    [Fact]
    public void Validate_HeaderOnly_IsValidWithEveryContractColumn()
    {
        var path = _folder.File("ages.csv", "Id,Age\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        Assert.Equal(0, result.ExitCode);
        using var json = JsonDocument.Parse(result.Out);
        Assert.Equal(0, json.RootElement.GetProperty("rowsRead").GetInt64());
        Assert.Equal(["Id", "Age"], json.RootElement.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("name").GetString()));
    }

    [Fact]
    public void Validate_ShortFirstDataLine_IsARejectedRow()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1\n2,3\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("missing field, column 'Age': 1 row, line 2", result.Out);
    }

    [Fact]
    public void Validate_ValueOutOfRange_IsARejectedRow()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,42\n2,99999999999\n3,7\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract());

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("", result.Err);
        Assert.StartsWith("rows read 2, rejected 1", result.Out);
        Assert.Contains("column 'Age'", result.Out);
        Assert.Contains("line 3", result.Out);
        Assert.Contains("99999999999", result.Out);
    }

    [Fact]
    public void Validate_ValueOutOfRange_Json()
    {
        var path = _folder.File("ages.csv", "Id,Age\n1,42\n2,99999999999\n3,7\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        Assert.Equal(1, result.ExitCode);
        using var json = JsonDocument.Parse(result.Out);
        var rejection = json.RootElement.GetProperty("rejections")[0];
        Assert.Equal("conversion", rejection.GetProperty("reason").GetString());
        Assert.Equal("Age", rejection.GetProperty("column").GetString());
        Assert.Equal(3, rejection.GetProperty("lines")[0].GetInt64());
        Assert.Equal("99999999999", rejection.GetProperty("value").GetString());
    }

    [Fact]
    public void Validate_LongValue_IsShortenedInJson()
    {
        var longValue = new string('x', 150);
        var path = _folder.File("ages.csv", $"Id,Age\n1,{longValue}\n");

        var result = Netcsv.Run("validate", path, "--schema", AgesContract(), "--json");

        using var json = JsonDocument.Parse(result.Out);
        var value = json.RootElement.GetProperty("rejections")[0].GetProperty("value").GetString();
        Assert.Equal(new string('x', 100) + "...", value);
    }

    [Fact]
    public void Validate_LargeFile_KeepsFiveLinesPerGroup()
    {
        var path = _folder.Combine("large.csv");
        using (var writer = new StreamWriter(path))
        {
            writer.Write("Id,Age\n");
            for (var i = 1; i <= 20_000; i++) writer.Write(i % 2 == 0 ? $"{i},n/a\n" : $"{i},{i % 100}\n");
        }

        var result = ValidateCommand.Run(new ValidateRequest(path, AgesContract()));

        Assert.Equal(10_000, result.Report.RowsRead);
        var rejection = Assert.Single(result.Report.Rejections);
        Assert.Equal(10_000, rejection.Count);
        Assert.Equal([3L, 5, 7, 9, 11], rejection.Lines);
    }
}
