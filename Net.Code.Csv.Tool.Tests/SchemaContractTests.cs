using System.Data;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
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

    [Test]
    public async Task RoundTrip_ContractToDialectAndSchemaAndBack_IsEqual()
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

        await Assert.That(SchemaContractMapping.ToJson(back)).IsEqualTo(SchemaContractMapping.ToJson(contract));
        await Assert.That(SchemaContractMapping.ToJson(SchemaContractMapping.Parse(SchemaContractMapping.ToJson(contract)))).IsEqualTo(SchemaContractMapping.ToJson(contract));
    }

    [Test]
    public async Task ToSchema_MapsEveryTypeName()
    {
        var contract = new SchemaContract
        {
            Dialect = new DialectContract(),
            Columns = ContractTypes.Names.Select(type => new ColumnContract { Name = type, Type = type }).ToList(),
        };

        var schema = SchemaContractMapping.ToSchema(contract);

        await Assert.That(schema.Columns.Select(c => c.Type)).IsEquivalentTo([typeof(string), typeof(bool), typeof(char), typeof(byte), typeof(sbyte), typeof(short), typeof(int), typeof(long),
             typeof(ushort), typeof(uint), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(Guid),
             typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ToDialect_MapsEveryProperty()
    {
        var dialect = SchemaContractMapping.ToDialect(SchemaContractMapping.Parse(Valid));

        await Assert.That(dialect.Delimiter).IsEqualTo(';');
        await Assert.That(dialect.Quote).IsEqualTo('"');
        await Assert.That(dialect.Escape).IsEqualTo('"');
        await Assert.That(dialect.Comment).IsEqualTo('#');
        await Assert.That(dialect.HasHeaders).IsTrue();
        await Assert.That(dialect.Encoding).IsNull();
        await Assert.That(dialect.Culture!.NumberFormat.NumberDecimalSeparator).IsEqualTo(",");
        await Assert.That(dialect.Culture.NumberFormat.NumberGroupSeparator).IsEqualTo(".");
    }

    [Test]
    public async Task ToDialect_InvariantSeparators_GiveNoCulture()
    {
        var contract = new SchemaContract { Dialect = new DialectContract(), Columns = [] };

        await Assert.That(SchemaContractMapping.ToDialect(contract).Culture).IsNull();
    }

    [Test]
    public async Task ToDialect_Encoding_IsResolved()
    {
        var contract = new SchemaContract { Dialect = new DialectContract { Encoding = "windows-1252" }, Columns = [] };

        await Assert.That(SchemaContractMapping.ToDialect(contract).Encoding!.CodePage).IsEqualTo(1252);
    }

    [Test]
    [Arguments("Id;Amount;Date\n1;1.234,56;25/12/2026\n2;;03/04/2026\n3;12,00;\n")]
    [Arguments("Id;Amount;Date\n1;1.234,56;25.12.2026\n2;;03.04.2026\n3;-7,5;31.01.2027\n")]
    [Arguments("Id,Amount,Date,Flag\n1,1234.56,2026-12-25,true\n2,,2026-04-03,false\n3,0.5,,\n")]
    [Arguments("Id,Amount,Date\n1,\"1,234.56\",12/25/2026\n2,7,04/03/2026\n")]
    public async Task ReadWithContract_GivesTheValuesOfTheInspection(string input)
    {
        // The contract keeps only the separators of the inspection's culture, not its date pattern: reading with the
        // contract must still give the same values as reading with the inspection.
        using var folder = new TempFolder();
        var path = folder.File("data.csv", input);
        var inspection = CsvInspector.InspectFile(path);
        var contract = SchemaContractMapping.Parse(SchemaContractMapping.ToJson(SchemaContractMapping.FromInspection(inspection)));

        var expected = ReadAll(ReadCsv.FromFile(inspection.Dialect, path, inspection.ToSchema()));
        var actual = ReadAll(ReadCsv.FromFile(SchemaContractMapping.ToDialect(contract), path, SchemaContractMapping.ToSchema(contract)));

        await Assert.That(expected).IsNotEmpty();
        await Assert.That(actual).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task ReadWithContract_DecimalCommaAndDayFirstDate()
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

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetDecimal(0)).IsEqualTo(1234.56m);
        await Assert.That(reader.GetDateTime(1)).IsEqualTo(new DateTime(2026, 12, 25));
        await Assert.That(reader.GetBoolean(2)).IsTrue();
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.IsDBNull(0)).IsTrue();
        await Assert.That(reader.GetDateTime(1)).IsEqualTo(new DateTime(2026, 4, 3));
        await Assert.That(reader.GetBoolean(2)).IsFalse();
    }

    [Test]
    public async Task Parse_UnknownVersion_NamesTheVersion()
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Parse(WithVersion("2")));

        await Assert.That(e.Message).IsEqualTo("Unsupported schema contract version 2: this netcsv reads version 1.");
    }

    [Test]
    public async Task Parse_UnknownVersion_IsReportedBeforeUnknownProperties()
    {
        var json = WithVersion("2").Replace("\"columns\"", "\"rules\": [], \"columns\"");

        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Parse(json));

        await Assert.That(e.Message).Contains("version 2");
    }

    [Test]
    [Arguments("\"1\"")]
    [Arguments("0")]
    [Arguments("null")]
    public async Task Parse_InvalidVersion_Throws(string version)
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Parse(WithVersion(version)));

        await Assert.That(e.Message).Contains($"version {version}");
    }

    [Test]
    public async Task Parse_MissingVersion_Throws()
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Parse(Valid.Replace("\"netcsv-schema\": 1,", "")));

        await Assert.That(e.Message).Contains("\"netcsv-schema\"");
    }

    [Test]
    public async Task Parse_UnknownType_NamesTypeAndColumn()
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Parse(Valid.Replace("\"Int32\"", "\"Integer\"")));

        await Assert.That(e.Message).StartsWith("Column 'Id' has unknown type 'Integer'; expected one of String, Boolean,");
    }

    [Test]
    public async Task Parse_TypeNamesAreCaseSensitive()
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Parse(Valid.Replace("\"Int32\"", "\"int32\"")));

        await Assert.That(e.Message).Contains("unknown type 'int32'");
    }

    [Test]
    [Arguments("not json", "not valid JSON")]
    [Arguments("[]", "must be a JSON object")]
    [Arguments("""{ "netcsv-schema": 1, "columns": [] }""", "no \"dialect\"")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": {} }""", "no \"columns\"")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": {}, "columns": [], "extra": 1 }""", "extra")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": { "delimiter": ";;" }, "columns": [] }""", "\"delimiter\" must be one character, not \";;\"")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": { "delimiter": null }, "columns": [] }""", "\"delimiter\" must be one character, not null")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": { "quote": "" }, "columns": [] }""", "\"quote\" must be one character or null")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": { "decimalSeparator": "," }, "columns": [] }""", "decimal and group separators are both ','")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": { "decimalSeparator": "" }, "columns": [] }""", "\"decimalSeparator\" must not be empty")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": { "encoding": "klingon" }, "columns": [] }""", "Unknown encoding 'klingon'")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": {}, "columns": [ { "type": "Int32" } ] }""", "Column 0 of the schema contract has no name")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": {}, "columns": [ { "name": "A" } ] }""", "Column 'A' has no type")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": {}, "columns": [ { "name": "A", "type": "Int32", "format": "x" } ] }""", "Column 'A' has a format")]
    [Arguments("""{ "netcsv-schema": 1, "dialect": {}, "columns": [ { "name": "A", "type": "Int32", "nullabel": true } ] }""", "nullabel")]
    public async Task Parse_InvalidContract_NamesTheProblem(string json, string expected)
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Parse(json));

        await Assert.That(e.Message).Contains(expected);
    }

    [Test]
    public async Task Parse_MissingDialectProperties_TakeTheDialectDefaults()
    {
        var contract = SchemaContractMapping.Parse("""{ "netcsv-schema": 1, "dialect": {}, "columns": [] }""");

        await Assert.That(SchemaContractMapping.ToDialect(contract)).IsEqualTo(CsvDialect.Default);
    }

    [Test]
    public async Task Load_MissingFile_NamesThePath()
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Load("no-such-contract.json"));

        await Assert.That(e.Message).Contains("no-such-contract.json");
    }

    [Test]
    public async Task Load_InvalidContract_NamesThePathAndTheProblem()
    {
        using var folder = new TempFolder();
        var path = folder.File("s.json", WithVersion("2"));

        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.Load(path));

        await Assert.That(e.Message).IsEqualTo($"{path}: Unsupported schema contract version 2: this netcsv reads version 1.");
    }

    [Test]
    public async Task From_TypeWithoutContractName_Throws()
    {
        var schema = new CsvSchema([new CsvColumn("When", "When", typeof(DateOnly), s => DateOnly.Parse(s), false)]);

        var e = Assert.ThrowsExactly<NetcsvException>(() => SchemaContractMapping.From(CsvDialect.Default, schema));

        await Assert.That(e.Message).Contains("'When'");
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
