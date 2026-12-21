using System.Data;
using System.Globalization;
using System.Text;
using Net.Code.Csv.Tool.Commands;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Tests;

public class SchemaContractTests
{
    private const string Valid = """
        {
          "netcsv-schema": 1,
          "dialect": { "delimiter": ";", "hasHeaders": true, "decimalSeparator": ",", "groupSeparator": "." },
          "columns": [ { "name": "Id", "type": "Int32" }, { "name": "Amount", "type": "Decimal", "nullable": true } ]
        }
        """;

    private static string WithVersion(string version) => Valid.Replace("\"netcsv-schema\": 1", $"\"netcsv-schema\": {version}");

    [Fact]
    public void RoundTrip_ContractToDialectAndSchemaAndBack_IsEqual()
    {
        var contract = new SchemaContract
        {
            Dialect = new DialectContract
            {
                Delimiter = "\t",
                Quote = null,
                Escape = "\\",
                Comment = null,
                HasHeaders = true,
                Encoding = "windows-1252",
                DecimalSeparator = ",",
                GroupSeparator = " ",
            },
            Columns = ContractTypes.Names.Select((type, i) => new ColumnContract
            {
                Name = $"C{i}",
                Type = type,
                Nullable = i % 2 == 0,
                Format = type switch
                {
                    "Boolean" => "yes|no",
                    "DateTime" => "dd.MM.yyyy",
                    "DateTimeOffset" => "yyyy-MM-dd HH:mm zzz",
                    "TimeSpan" => @"hh\:mm",
                    _ => null,
                },
            }).ToList(),
        };

        var dialect = SchemaContractMapping.ToDialect(contract);
        var schema = SchemaContractMapping.ToSchema(contract);
        var back = SchemaContractMapping.From(dialect, schema);

        Assert.Equal(SchemaContractMapping.ToJson(contract), SchemaContractMapping.ToJson(back));
        Assert.Equal(SchemaContractMapping.ToJson(contract), SchemaContractMapping.ToJson(SchemaContractMapping.Parse(SchemaContractMapping.ToJson(contract))));
    }

    [Fact]
    public void ToSchema_MapsEveryTypeName()
    {
        var contract = new SchemaContract
        {
            Dialect = new DialectContract(),
            Columns = ContractTypes.Names.Select(type => new ColumnContract { Name = type, Type = type }).ToList(),
        };

        var schema = SchemaContractMapping.ToSchema(contract);

        Assert.Equal(
            [typeof(string), typeof(bool), typeof(char), typeof(byte), typeof(sbyte), typeof(short), typeof(int), typeof(long),
             typeof(ushort), typeof(uint), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(Guid),
             typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan)],
            schema.Columns.Select(c => c.Type));
    }

    [Fact]
    public void ToDialect_MapsEveryProperty()
    {
        var dialect = SchemaContractMapping.ToDialect(SchemaContractMapping.Parse(Valid));

        Assert.Equal(';', dialect.Delimiter);
        Assert.Equal('"', dialect.Quote);
        Assert.Equal('"', dialect.Escape);
        Assert.Equal('#', dialect.Comment);
        Assert.True(dialect.HasHeaders);
        Assert.Null(dialect.Encoding);
        Assert.Equal(",", dialect.Culture!.NumberFormat.NumberDecimalSeparator);
        Assert.Equal(".", dialect.Culture.NumberFormat.NumberGroupSeparator);
    }

    [Fact]
    public void ToDialect_InvariantSeparators_GiveNoCulture()
    {
        var contract = new SchemaContract { Dialect = new DialectContract(), Columns = [] };

        Assert.Null(SchemaContractMapping.ToDialect(contract).Culture);
    }

    [Fact]
    public void ToDialect_Encoding_IsResolved()
    {
        var contract = new SchemaContract { Dialect = new DialectContract { Encoding = "windows-1252" }, Columns = [] };

        Assert.Equal(1252, SchemaContractMapping.ToDialect(contract).Encoding!.CodePage);
    }

    [Theory]
    [InlineData("Id;Amount;Date\n1;1.234,56;25/12/2026\n2;;03/04/2026\n3;12,00;\n")]
    [InlineData("Id;Amount;Date\n1;1.234,56;25.12.2026\n2;;03.04.2026\n3;-7,5;31.01.2027\n")]
    [InlineData("Id,Amount,Date,Flag\n1,1234.56,2026-12-25,true\n2,,2026-04-03,false\n3,0.5,,\n")]
    [InlineData("Id,Amount,Date\n1,\"1,234.56\",12/25/2026\n2,7,04/03/2026\n")]
    public void ReadWithContract_GivesTheValuesOfTheInspection(string input)
    {
        // The contract keeps only the separators of the inspection's culture, not its date pattern: reading with the
        // contract must still give the same values as reading with the inspection.
        using var folder = new TempFolder();
        var path = folder.File("data.csv", input);
        var inspection = CsvInspector.InspectFile(path);
        var contract = SchemaContractMapping.Parse(SchemaContractMapping.ToJson(SchemaContractMapping.FromInspection(inspection)));

        var expected = ReadAll(ReadCsv.FromFile(inspection.Dialect, path, inspection.ToSchema()));
        var actual = ReadAll(ReadCsv.FromFile(SchemaContractMapping.ToDialect(contract), path, SchemaContractMapping.ToSchema(contract)));

        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ReadWithContract_DecimalCommaAndDayFirstDate()
    {
        var contract = SchemaContractMapping.Parse("""
            {
              "netcsv-schema": 1,
              "dialect": { "delimiter": ";", "hasHeaders": true, "decimalSeparator": ",", "groupSeparator": "." },
              "columns": [
                { "name": "Amount", "type": "Decimal", "nullable": true },
                { "name": "Date", "type": "DateTime", "format": "dd/MM/yyyy" },
                { "name": "Ok", "type": "Boolean", "format": "ja|nee" }
              ]
            }
            """);

        using var reader = ReadCsv.FromString(
            SchemaContractMapping.ToDialect(contract), "Amount;Date;Ok\n1.234,56;25/12/2026;ja\n;03/04/2026;nee\n",
            SchemaContractMapping.ToSchema(contract));

        Assert.True(reader.Read());
        Assert.Equal(1234.56m, reader.GetDecimal(0));
        Assert.Equal(new DateTime(2026, 12, 25), reader.GetDateTime(1));
        Assert.True(reader.GetBoolean(2));
        Assert.True(reader.Read());
        Assert.True(reader.IsDBNull(0));
        Assert.Equal(new DateTime(2026, 4, 3), reader.GetDateTime(1));
        Assert.False(reader.GetBoolean(2));
    }

    [Fact]
    public void Parse_UnknownVersion_NamesTheVersion()
    {
        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Parse(WithVersion("2")));

        Assert.Equal("Unsupported schema contract version 2: this netcsv reads version 1.", e.Message);
    }

    [Fact]
    public void Parse_UnknownVersion_IsReportedBeforeUnknownProperties()
    {
        var json = WithVersion("2").Replace("\"columns\"", "\"rules\": [], \"columns\"");

        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Parse(json));

        Assert.Contains("version 2", e.Message);
    }

    [Theory]
    [InlineData("\"1\"")]
    [InlineData("0")]
    [InlineData("null")]
    public void Parse_InvalidVersion_Throws(string version)
    {
        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Parse(WithVersion(version)));

        Assert.Contains($"version {version}", e.Message);
    }

    [Fact]
    public void Parse_MissingVersion_Throws()
    {
        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Parse(Valid.Replace("\"netcsv-schema\": 1,", "")));

        Assert.Contains("\"netcsv-schema\"", e.Message);
    }

    [Fact]
    public void Parse_UnknownType_NamesTypeAndColumn()
    {
        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Parse(Valid.Replace("\"Int32\"", "\"Integer\"")));

        Assert.StartsWith("Column 'Id' has unknown type 'Integer'; expected one of String, Boolean,", e.Message);
    }

    [Fact]
    public void Parse_TypeNamesAreCaseSensitive()
    {
        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Parse(Valid.Replace("\"Int32\"", "\"int32\"")));

        Assert.Contains("unknown type 'int32'", e.Message);
    }

    [Theory]
    [InlineData("not json", "not valid JSON")]
    [InlineData("[]", "must be a JSON object")]
    [InlineData("""{ "netcsv-schema": 1, "columns": [] }""", "no \"dialect\"")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": {} }""", "no \"columns\"")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": {}, "columns": [], "extra": 1 }""", "extra")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": { "delimiter": ";;" }, "columns": [] }""", "\"delimiter\" must be one character, not \";;\"")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": { "delimiter": null }, "columns": [] }""", "\"delimiter\" must be one character, not null")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": { "quote": "" }, "columns": [] }""", "\"quote\" must be one character or null")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": { "decimalSeparator": "," }, "columns": [] }""", "decimal and group separators are both ','")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": { "decimalSeparator": "" }, "columns": [] }""", "\"decimalSeparator\" must not be empty")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": { "encoding": "klingon" }, "columns": [] }""", "Unknown encoding 'klingon'")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": {}, "columns": [ { "type": "Int32" } ] }""", "Column 0 of the schema contract has no name")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": {}, "columns": [ { "name": "A" } ] }""", "Column 'A' has no type")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": {}, "columns": [ { "name": "A", "type": "Int32", "format": "x" } ] }""", "Column 'A' has a format")]
    [InlineData("""{ "netcsv-schema": 1, "dialect": {}, "columns": [ { "name": "A", "type": "Int32", "nullabel": true } ] }""", "nullabel")]
    public void Parse_InvalidContract_NamesTheProblem(string json, string expected)
    {
        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Parse(json));

        Assert.Contains(expected, e.Message);
    }

    [Fact]
    public void Parse_MissingDialectProperties_TakeTheDialectDefaults()
    {
        var contract = SchemaContractMapping.Parse("""{ "netcsv-schema": 1, "dialect": {}, "columns": [] }""");

        Assert.Equal(CsvDialect.Default, SchemaContractMapping.ToDialect(contract));
    }

    [Fact]
    public void Load_MissingFile_NamesThePath()
    {
        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Load("no-such-contract.json"));

        Assert.Contains("no-such-contract.json", e.Message);
    }

    [Fact]
    public void Load_InvalidContract_NamesThePathAndTheProblem()
    {
        using var folder = new TempFolder();
        var path = folder.File("s.json", WithVersion("2"));

        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.Load(path));

        Assert.Equal($"{path}: Unsupported schema contract version 2: this netcsv reads version 1.", e.Message);
    }

    [Fact]
    public void From_TypeWithoutContractName_Throws()
    {
        var schema = new CsvSchema([new CsvColumn("When", "When", typeof(DateOnly), s => DateOnly.Parse(s), false)]);

        var e = Assert.Throws<NetcsvException>(() => SchemaContractMapping.From(CsvDialect.Default, schema));

        Assert.Contains("'When'", e.Message);
    }

    private static List<string> ReadAll(IDataReader reader)
    {
        using (reader)
        {
            var rows = new List<string>();
            while (reader.Read())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(string.Join("|", values.Select(v => v is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : v?.ToString()).Select(v => $"{v}")));
            }
            return rows;
        }
    }
}
