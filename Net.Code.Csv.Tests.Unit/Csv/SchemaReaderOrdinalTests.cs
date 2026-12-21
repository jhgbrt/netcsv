using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class SchemaReaderOrdinalTests
{
    [Test]
    public async Task WithSchema_WhenColumnsInOtherOrderThanHeader_ValuesAreResolvedByName()
    {
        const string csv =
            """
            A;B;C
            x;1.5;42
            """;
        var schema = new CsvSchemaBuilder()
            .AddInt32("C")
            .AddString("A")
            .AddDecimal("B")
            .Schema;

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();

        await Assert.That(reader.GetName(0)).IsEqualTo("C");
        await Assert.That(reader.GetName(1)).IsEqualTo("A");
        await Assert.That(reader.GetName(2)).IsEqualTo("B");
        await Assert.That(reader.GetInt32(0)).IsEqualTo(42);
        await Assert.That(reader.GetString(1)).IsEqualTo("x");
        await Assert.That(reader.GetDecimal(2)).IsEqualTo(1.5m);
        await Assert.That(reader.GetValue(0)).IsEqualTo(42);
        await Assert.That(reader.GetValue(1)).IsEqualTo("x");
        await Assert.That(reader.GetValue(2)).IsEqualTo(1.5m);
        await Assert.That(reader["B"]).IsEqualTo(1.5m);
    }

    [Test]
    public async Task WithSchema_WhenColumnsInOtherOrderThanHeader_AsEnumerableMapsByName()
    {
        const string csv =
            """
            Name;Value;Id
            x;1.5;42
            y;2.5;43
            """;
        var schema = new CsvSchemaBuilder().From<OrdinalRecord>().Schema;

        var items = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<OrdinalRecord>()
            .ToList();

        await Assert.That(items).IsEquivalentTo([new OrdinalRecord(42, "x", 1.5m), new OrdinalRecord(43, "y", 2.5m)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task WithSchema_WhenColumnNamesNotInHeader_FallsBackToSchemaOrdinal()
    {
        const string csv =
            """
            A;B;C
            1;2;3
            """;
        var schema = new CsvSchemaBuilder()
            .AddInt32("X")
            .AddInt32("Y")
            .AddInt32("Z")
            .Schema;

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();

        await Assert.That(reader.GetName(1)).IsEqualTo("Y");
        await Assert.That(reader.GetInt32(0)).IsEqualTo(1);
        await Assert.That(reader.GetInt32(1)).IsEqualTo(2);
        await Assert.That(reader.GetValue(2)).IsEqualTo(3);
    }

    [Test]
    public async Task WithSchema_WhenSomeColumnNamesNotInHeader_MixesNameAndOrdinalResolution()
    {
        const string csv =
            """
            A;B;C
            1;2;3
            """;
        var schema = new CsvSchemaBuilder()
            .AddInt32("C")
            .AddInt32("Unknown")
            .AddInt32("A")
            .Schema;

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();

        await Assert.That(reader.GetInt32(0)).IsEqualTo(3);
        await Assert.That(reader.GetInt32(1)).IsEqualTo(2);
        await Assert.That(reader.GetInt32(2)).IsEqualTo(1);
    }

    [Test]
    public async Task WithSchema_WithoutHeaders_UsesSchemaOrdinal()
    {
        const string csv =
            """
            1;x
            2;y
            """;
        var schema = new CsvSchemaBuilder()
            .AddInt32("Id")
            .AddString("Name")
            .Schema;

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: false, schema: schema);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(1);
        await Assert.That(reader.GetString(1)).IsEqualTo("x");
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(2);
        await Assert.That(reader.GetString(1)).IsEqualTo("y");
    }

    [Test]
    public async Task WithSchema_WhenOrdinalBeyondSchemaColumns_Throws()
    {
        const string csv =
            """
            A;B;C
            1;2;3
            """;
        var schema = new CsvSchemaBuilder()
            .AddInt32("A")
            .AddInt32("B")
            .Schema;

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();

        await Assert.That(() => reader.GetValue(2)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task WithSingleSchema_WhenNextResultHasDifferentHeaderOrder_ValuesAreResolvedAgainstNewHeader()
    {
        const string csv =
            """
            A;B
            1;x

            B;A
            y;2
            """;
        var schema = new CsvSchemaBuilder()
            .AddInt32("A")
            .AddString("B")
            .Schema;

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult, schema: schema);

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(1);
        await Assert.That(reader.GetString(1)).IsEqualTo("x");
        await Assert.That(reader.Read()).IsFalse();

        await Assert.That(reader.NextResult()).IsTrue();
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(2);
        await Assert.That(reader.GetString(1)).IsEqualTo("y");
        await Assert.That(reader.GetValue(0)).IsEqualTo(2);
        await Assert.That(reader.GetValue(1)).IsEqualTo("y");
        await Assert.That(reader.Read()).IsFalse();
    }

    [Test]
    public async Task WithMultipleSchemas_WhenNextResult_EachResultSetUsesItsOwnSchemaAndHeader()
    {
        const string csv =
            """
            Name;Id
            x;1

            Amount;Code;When
            12.5;ABC;20240102
            """;
        CsvSchema[] schemas =
        [
            new CsvSchemaBuilder().AddInt32("Id").AddString("Name").Schema,
            new CsvSchemaBuilder().AddString("Code").AddDateTime("When", "yyyyMMdd").AddDecimal("Amount").Schema,
        ];

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult, schema: schemas);

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetName(0)).IsEqualTo("Id");
        await Assert.That(reader.GetInt32(0)).IsEqualTo(1);
        await Assert.That(reader.GetString(1)).IsEqualTo("x");
        await Assert.That(reader.Read()).IsFalse();

        await Assert.That(reader.NextResult()).IsTrue();
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetName(0)).IsEqualTo("Code");
        await Assert.That(reader.GetString(0)).IsEqualTo("ABC");
        await Assert.That(reader.GetDateTime(1)).IsEqualTo(new DateTime(2024, 1, 2));
        await Assert.That(reader.GetDecimal(2)).IsEqualTo(12.5m);
        await Assert.That(reader.GetValue(2)).IsEqualTo(12.5m);
        await Assert.That(reader.Read()).IsFalse();
    }

    [Test]
    public async Task WithMultipleSchemas_WhenNextResult_AsEnumerableMapsEachResultSetByName()
    {
        const string csv =
            """
            Value;Name;Id
            1.5;x;42

            Id;Value;Name
            43;2.5;y
            """;
        CsvSchema[] schemas =
        [
            new CsvSchemaBuilder().From<OrdinalRecord>().Schema,
            new CsvSchemaBuilder().From<OrdinalRecord>().Schema,
        ];

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult, schema: schemas);

        var first = reader.AsEnumerable<OrdinalRecord>().ToList();
        await Assert.That(reader.NextResult()).IsTrue();
        var second = reader.AsEnumerable<OrdinalRecord>().ToList();

        await Assert.That(first).IsEquivalentTo([new OrdinalRecord(42, "x", 1.5m)], CollectionOrdering.Matching);
        await Assert.That(second).IsEquivalentTo([new OrdinalRecord(43, "y", 2.5m)], CollectionOrdering.Matching);
    }

    public record OrdinalRecord(int Id, string Name, decimal Value);
}
