using System.IO;
using System.Threading.Tasks;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class SchemaTypedConversionTests
{
    const string Csv =
        """
        Id;Name;Born;Amount;Flag;Count;Text
        42;x;19701115;12.5;yes;7;123
        43;y;19801231;-1.25;no;;456
        """;

    static CsvSchema CreateSchema() => new CsvSchemaBuilder()
        .AddInt32("Id")
        .AddString("Name")
        .AddDateTime("Born", "yyyyMMdd")
        .AddDecimal("Amount")
        .AddBoolean("Flag", "yes", "no")
        .AddInt32("Count", allowNull: true)
        .AddString("Text")
        .Schema;

    [Test]
    public async Task TypedBuilderColumns_ExposeTypedConverter()
    {
        var schema = CreateSchema();

        await Assert.That(TypedSpanConverter<int>.TryGet(schema[0].FromSpan)).IsNotNull();
        await Assert.That(TypedSpanConverter<string>.TryGet(schema[1].FromSpan)).IsNotNull();
        await Assert.That(TypedSpanConverter<DateTime>.TryGet(schema[2].FromSpan)).IsNotNull();
        await Assert.That(TypedSpanConverter<decimal>.TryGet(schema[3].FromSpan)).IsNotNull();
        await Assert.That(TypedSpanConverter<bool>.TryGet(schema[4].FromSpan)).IsNotNull();
        await Assert.That(TypedSpanConverter<int>.TryGet(schema[5].FromSpan)).IsNotNull();
        await Assert.That(TypedSpanConverter<long>.TryGet(schema[0].FromSpan)).IsNull();
    }

    [Test]
    public async Task ColumnWithReplacedFromSpan_DoesNotUseOriginalTypedConverter()
    {
        var schema = CreateSchema();
        var column = schema[0] with { FromSpan = s => -1 };

        await Assert.That(TypedSpanConverter<int>.TryGet(column.FromSpan)).IsNull();

        var copy = schema[0] with { Name = "Other" };
        await Assert.That(TypedSpanConverter<int>.TryGet(copy.FromSpan)).IsNotNull();
    }

    [Test]
    public async Task ColumnEqualityAndToString_AreUnaffected()
    {
        var schema = CreateSchema();
        var column = schema[0];
        var copy = column with { };

        await Assert.That(copy).IsEqualTo(column);
        await Assert.That(copy.GetHashCode()).IsEqualTo(column.GetHashCode());
        await Assert.That(CreateSchema()[0]).IsNotEqualTo(column);
        await Assert.That(column.ToString()).StartsWith("CsvColumn { Name = Id, PropertyName = Id, Type = System.Int32, FromSpan = ");
        await Assert.That(column.FromSpan("42".AsSpan())).IsEqualTo(42);
    }

    [Test]
    public async Task TypedGetters_OnSchemaReader_ReturnConvertedValues()
    {
        using var reader = ReadCsv.FromString(Csv, delimiter: ';', hasHeaders: true, schema: CreateSchema());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(42);
        await Assert.That(reader.GetString(1)).IsEqualTo("x");
        await Assert.That(reader.GetDateTime(2)).IsEqualTo(new DateTime(1970, 11, 15));
        await Assert.That(reader.GetDecimal(3)).IsEqualTo(12.5m);
        await Assert.That(reader.GetBoolean(4)).IsTrue();
        await Assert.That(reader.GetInt32(5)).IsEqualTo(7);
        await Assert.That(reader.IsDBNull(5)).IsFalse();

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(43);
        await Assert.That(reader.GetDateTime(2)).IsEqualTo(new DateTime(1980, 12, 31));
        await Assert.That(reader.GetDecimal(3)).IsEqualTo(-1.25m);
        await Assert.That(reader.GetBoolean(4)).IsFalse();
        await Assert.That(reader.GetInt32(5)).IsEqualTo(0);
        await Assert.That(reader.IsDBNull(5)).IsTrue();
        await Assert.That(reader.GetValue(5)).IsNull();
    }

    [Test]
    public async Task TypedGetter_OnStringColumn_ConvertsRawValue()
    {
        using var reader = ReadCsv.FromString(Csv, delimiter: ';', hasHeaders: true, schema: CreateSchema());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(6)).IsEqualTo(123);
        await Assert.That(reader.GetInt64(6)).IsEqualTo(123L);
        await Assert.That(reader.GetString(6)).IsEqualTo("123");
    }

    [Test]
    public async Task TypedGetter_OfOtherType_OnTypedColumn_Throws()
    {
        using var reader = ReadCsv.FromString(Csv, delimiter: ';', hasHeaders: true, schema: CreateSchema());

        await Assert.That(reader.Read()).IsTrue();
        Assert.ThrowsExactly<InvalidCastException>(() => reader.GetDecimal(0));
        Assert.ThrowsExactly<InvalidCastException>(() => reader.GetInt64(0));
    }

    [Test]
    public async Task GetString_WhenCustomStringConverterReturnsNull_ReturnsEmptyString()
    {
        var schema = new CsvSchemaBuilder()
            .Add<string>("Name", s => null, true)
            .Schema;

        using var reader = ReadCsv.FromString("Name\nx", hasHeaders: true, schema: schema);

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetString(0)).IsEqualTo(string.Empty);
        await Assert.That(reader.GetValue(0)).IsNull();
    }

    [Test]
    public async Task CustomTypedConverter_IsUsedByGettersAndActivators()
    {
        var schema = new CsvSchemaBuilder()
            .Add("Amount", s => Amount.Parse(s.ToString(), CultureInfo.InvariantCulture), false)
            .Add("Value", s => int.Parse(s, CultureInfo.InvariantCulture) * 10, true)
            .Schema;
        const string csv =
            """
            Amount;Value
            EUR 1.5;4
            USD 2;
            """;

        var items = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<AmountRecord>()
            .ToList();

        await Assert.That(items).IsEquivalentTo([new AmountRecord(new Amount("EUR", 1.5m), 40), new AmountRecord(new Amount("USD", 2m), null)], CollectionOrdering.Matching);

        using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(1)).IsEqualTo(40);
        await Assert.That(reader.GetValue(0)).IsEqualTo(new Amount("EUR", 1.5m));
    }

    [Test]
    public async Task FromString_WithNullableTypedColumns_ReadsValuesAndNulls()
    {
        const string csv =
            """
            Id;Count;When;Ratio;Flag
            1;5;20240102;0.5;true
            2;;;;
            """;

        var items = ReadCsv.FromString<NullableRecord>(csv, delimiter: ';', hasHeaders: true).ToList();

        await Assert.That(items).IsEquivalentTo([
                new NullableRecord(1, 5, new DateTime(2024, 1, 2), 0.5, true),
                new NullableRecord(2, null, null, null, null),
            ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task DataReaderAsEnumerable_WithNullableTypedColumns_ReadsValuesAndNulls()
    {
        const string csv =
            """
            Flag;Ratio;When;Count;Id
            true;0.5;20240102;5;1
            ;;;;2
            """;
        var schema = new CsvSchemaBuilder().From<NullableRecord>().Schema;

        var items = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<NullableRecord>()
            .ToList();

        await Assert.That(items).IsEquivalentTo([
                new NullableRecord(1, 5, new DateTime(2024, 1, 2), 0.5, true),
                new NullableRecord(2, null, null, null, null),
            ], CollectionOrdering.Matching);
    }

    [Test]
    public async Task FromFile_WithTypedRecord_ReadsValues()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path,
                """
                Count;Id;When;Ratio;Flag
                5;1;20240102;0.5;true
                ;2;;;
                """);

            var items = ReadCsv.FromFile<NullableRecord>(path, delimiter: ';', hasHeaders: true).ToList();

            await Assert.That(items).IsEquivalentTo([
                    new NullableRecord(1, 5, new DateTime(2024, 1, 2), 0.5, true),
                    new NullableRecord(2, null, null, null, null),
                ], CollectionOrdering.Matching);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FromFile_WithMutableClass_ReadsValues()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path,
                """
                Id;Count;When
                1;5;20240102
                2;;
                """);

            var items = ReadCsv.FromFile<NullableClass>(path, delimiter: ';', hasHeaders: true).ToList();

            await Assert.That(items.Count).IsEqualTo(2);
            await Assert.That((items[0].Id, items[0].Count, items[0].When)).IsEqualTo((1, 5, (DateTime?)new DateTime(2024, 1, 2)));
            await Assert.That((items[1].Id, items[1].Count, items[1].When)).IsEqualTo((2, (int?)null, (DateTime?)null));
        }
        finally
        {
            File.Delete(path);
        }
    }

    public record AmountRecord(Amount Amount, int? Value);

    public record NullableRecord(
        int Id,
        int? Count,
        [CsvFormat("yyyyMMdd")] DateTime? When,
        double? Ratio,
        [CsvFormat("true|false")] bool? Flag);

    public class NullableClass
    {
        public int Id { get; set; }
        public int? Count { get; set; }
        [CsvFormat("yyyyMMdd")]
        public DateTime? When { get; set; }
    }
}
