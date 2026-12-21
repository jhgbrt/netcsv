using System.ComponentModel;
using System.ComponentModel.DataAnnotations.Schema;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;


public class ReadCsvWithSchemaTests
{
    readonly string myrecord =
            """
            First;Last;BirthDate;Quantity;Price;Count;LargeValue;SomeDateTimeOffset;IsActive;NullableCustom
            "John";Peters;19701115;123;US$ 5.98;;2147483647;2020-11-13T10:20:30.0000000+02:00;yes;
            """;
    readonly string myclass =
            """
            First;Last;BirthDate;Quantity;Price;Count;Large value;SomeDateTimeOffset;IsActive;NullableCustom
            "John";Peters;19701115;123;US$ 5.98;;2147483647;2020-11-13T10:20:30.0000000+02:00;yes;
            """;

    static async Task Verify(IMyItem item)
    {
        await Assert.That(item.First).IsEqualTo("John");
        await Assert.That(item.Last.Value).IsEqualTo("Peters");
        await Assert.That(item.BirthDate).IsEqualTo(new DateTime(1970, 11, 15));
        await Assert.That(item.Quantity).IsEqualTo(123);
        await Assert.That(item.Price).IsEqualTo(new Amount("US$", 5.98m));
        await Assert.That(item.Count).IsNull();
        await Assert.That(item.SomeDateTimeOffset).IsEqualTo(new DateTimeOffset(2020, 11, 13, 10, 20, 30, TimeSpan.FromHours(2)));
        await Assert.That(item.IsActive).IsTrue();
        await Assert.That(item.NullableCustom).IsNull();
    }

    // The members of a dynamic item are typed first: TUnit's assertions are extension methods, which dynamic calls can't bind.
    static async Task Verify(dynamic item)
    {
        string first = item.First;
        string last = item.Last.Value;
        DateTime birthDate = item.BirthDate;
        int quantity = item.Quantity;
        Amount price = item.Price;
        object count = item.Count;
        DateTimeOffset someDateTimeOffset = item.SomeDateTimeOffset;
        bool isActive = item.IsActive;
        object nullableCustom = item.NullableCustom;
        await Assert.That(first).IsEqualTo("John");
        await Assert.That(last).IsEqualTo("Peters");
        await Assert.That(birthDate).IsEqualTo(new DateTime(1970, 11, 15));
        await Assert.That(quantity).IsEqualTo(123);
        await Assert.That(price).IsEqualTo(new Amount("US$", 5.98m));
        await Assert.That(count).IsNull();
        await Assert.That(someDateTimeOffset).IsEqualTo(new DateTimeOffset(2020, 11, 13, 10, 20, 30, TimeSpan.FromHours(2)));
        await Assert.That(isActive).IsTrue();
        await Assert.That(nullableCustom).IsNull();
    }


    [Test]
    public async Task WhenSchemaIsManuallyCreated_ExpectedValuesAreReturned()
    {
        CsvSchema schema = new CsvSchemaBuilder()
            .AddString(nameof(MyRecord.First))
            .Add(nameof(MyRecord.Last), s => new Custom(s.ToString()), true)
            .AddDateTime(nameof(MyRecord.BirthDate), "yyyyMMdd")
            .AddInt32(nameof(MyRecord.Quantity))
            .Add(nameof(MyRecord.Price), s => Amount.Parse(s.ToString(), CultureInfo.InvariantCulture), false)
            .AddInt16(nameof(MyRecord.Count))
            .AddDecimal(nameof(MyRecord.LargeValue))
            .AddDateTimeOffset(nameof(MyRecord.SomeDateTimeOffset))
            .AddBoolean(nameof(MyRecord.IsActive), "yes", "no")
            .Add(nameof(MyRecord.NullableCustom), s => new Custom(s.ToString()), true)
            .Schema;


        var item = ReadCsv
            .FromString(myrecord, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<MyRecord>()
            .Single();

        await Verify(item);
    }

    [Test]
    public async Task WithSchema_CanReturnAsDynamicAndAllPropertiesAreTyped()
    {
        CsvSchema schema = new CsvSchemaBuilder()
            .AddString(nameof(MyRecord.First))
            .Add(nameof(MyRecord.Last), s => new Custom(s.ToString()), false)
            .AddDateTime(nameof(MyRecord.BirthDate), "yyyyMMdd")
            .AddInt32(nameof(MyRecord.Quantity))
            .Add(nameof(MyRecord.Price), s => Amount.Parse(s.ToString(), CultureInfo.InvariantCulture), false)
            .AddInt16(nameof(MyRecord.Count))
            .AddDecimal(nameof(MyRecord.LargeValue))
            .AddDateTimeOffset(nameof(MyRecord.SomeDateTimeOffset))
            .AddBoolean(nameof(MyRecord.IsActive), "yes", "no")
            .Add(nameof(MyRecord.NullableCustom), s => new Custom(s.ToString()), true)
            .Schema;

        var item = ReadCsv
            .FromString(myrecord, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable()
            .Single();

        await Verify(item);
    }

    [Test]
    public async Task WithoutSchema_AllPropertiesAreStrings()
    {
        var item = ReadCsv
            .FromString(myrecord, delimiter: ';', hasHeaders: true)
            .AsEnumerable()
            .Single();

        await Assert.That((string)item.First).IsEqualTo("John");
        await Assert.That((string)item.Last).IsEqualTo("Peters");
        await Assert.That((string)item.BirthDate).IsEqualTo("19701115");
        await Assert.That((string)item.Quantity).IsEqualTo("123");
        await Assert.That((string)item.Price).IsEqualTo("US$ 5.98");
        await Assert.That((string)item.Count).IsEqualTo(string.Empty);
        await Assert.That((string)item.SomeDateTimeOffset).IsEqualTo("2020-11-13T10:20:30.0000000+02:00");
        await Assert.That((string)item.IsActive).IsEqualTo("yes");
        await Assert.That((string)item.NullableCustom).IsEqualTo(string.Empty);
    }
    [Test]
    public async Task WithSchemaFromRecord_CanReturnAsDynamicWithType()
    {
        CsvSchema schema = new CsvSchemaBuilder()
            .From<MyRecord>()
            .Schema;

        var item = ReadCsv
            .FromString(myrecord, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<MyRecord>()
            .Single();

        await Verify(item);
    }

    [Test]
    public async Task WithSchemaFromClass_CanReturnAsDynamicWithType()
    {
        CsvSchema schema = new CsvSchemaBuilder()
            .From<MyClass>()
            .Schema;

        var item = ReadCsv
            .FromString(myclass, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<MyClass>()
            .Single();

        await Verify(item);
    }

    [Test]
    public async Task WithSchemaFromClassWithIncompleteColumns_CanReturnAsDynamicWithType()
    {
        CsvSchema schema = new CsvSchemaBuilder()
            .From<MyClass>()
            .Schema;

        var item = ReadCsv
            .FromString(myclass, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<MyClass>()
            .Single();

        await Verify(item);
    }

    [Test]
    public async Task WithSchemaFromClassWithColumnsInOtherOrder_CanReturnAsDynamicWithType()
    {
        CsvSchema schema = new CsvSchemaBuilder()
            .From<MyClass>()
            .Schema;

        var item = ReadCsv
            .FromString(myclass, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<MyClass>()
            .Single();

        await Verify(item);
    }

    [Test]
    public async Task WhenSchemaCreatedFromRecord_ExpectedValuesAreReturned()
    {
        CsvSchema schema = new CsvSchemaBuilder().From<MyRecord>().Schema;

        var item = ReadCsv
            .FromString(myrecord, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<MyRecord>()
            .Single();

        await Verify(item);
    }
    [Test]
    public async Task WhenSchemaImplicitlyCreatedFromRecord_ExpectedValuesAreReturned()
    {
        var item = ReadCsv
            .FromString<MyRecord>(myrecord, delimiter: ';', hasHeaders: true)
            .Single();

        await Verify(item);
    }
    [Test]
    public async Task WhenSchemaCreatedFromClass_ExpectedValuesAreReturned()
    {
        CsvSchema schema = new CsvSchemaBuilder().From<MyClass>().Schema;

        var item = ReadCsv
            .FromString(myclass, delimiter: ';', hasHeaders: true, schema: schema)
            .AsEnumerable<MyClass>()
            .Single();

        await Verify(item);
    }
    [Test]
    public async Task WhenSchemaImplicitlyCreatedFromClass_ExpectedValuesAreReturned()
    {
        var item = ReadCsv
            .FromString<MyClass>(myclass, delimiter: ';', hasHeaders: true)
            .Single();

        await Verify(item);
    }

    [Test]
    public async Task WithSchemaFromRecord_UsesBooleanAndDateTimeFormats()
    {
        const string csv =
            """
            First;IsActive;BirthDate
            John;yes;1970|11|15
            """;

        var item = ReadCsv
            .FromString<FormatRecord>(csv, delimiter: ';', hasHeaders: true)
            .Single();

        await Assert.That(item.IsActive).IsTrue();
        await Assert.That(item.BirthDate).IsEqualTo(new DateTime(1970, 11, 15));
    }

    [Test]
    public async Task WithSchemaFromClass_UsesBooleanAndDateTimeFormats()
    {
        const string csv =
            """
            First;IsActive;BirthDate
            John;yes;1970|11|15
            """;

        var item = ReadCsv
            .FromString<FormatClass>(csv, delimiter: ';', hasHeaders: true)
            .Single();

        await Assert.That(item.IsActive).IsTrue();
        await Assert.That(item.BirthDate).IsEqualTo(new DateTime(1970, 11, 15));
    }

}
public class CustomTypeConverter : TypeConverter
{
    public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value) => value is string v && !string.IsNullOrEmpty(v) ? new Custom(v) : null;
}

[TypeConverter(typeof(CustomTypeConverter))]
public class Custom(string value)
{
    public string Value { get; set; } = value;
    public override string ToString() => Value;
}
public interface IMyItem
{
    public string First { get; }
    public Custom Last { get; }
    public DateTime BirthDate { get; }
    public int Quantity { get; }
    public Amount Price { get; }
    public int? Count { get; }
    public decimal LargeValue { get; }
    public DateTimeOffset SomeDateTimeOffset { get; }
    public bool IsActive { get; }
    public Custom NullableCustom { get; }

}
public record MyRecord(
    string First,
    Custom Last,
    [CsvFormat("yyyyMMdd")] DateTime BirthDate,
    int Quantity,
    Amount Price,
    int? Count,
    decimal LargeValue,
    DateTimeOffset SomeDateTimeOffset,
    [CsvFormat("yes|no")] bool IsActive,
    Custom NullableCustom = null) : IMyItem;

public class MyClass : IMyItem
{
    public string First { get; set; }
    public Custom Last { get; set; }
    [CsvFormat("yyyyMMdd")]
    public DateTime BirthDate { get; set; }
    public int Quantity { get; set; }
    public Amount Price { get; set; }
    public int? Count { get; set; }
    [Column("Large value")]
    public decimal LargeValue { get; set; }
    public DateTimeOffset SomeDateTimeOffset { get; set; }
    [CsvFormat("yes|no")]
    public bool IsActive { get; set; }
    public Custom NullableCustom { get; set; }

    public IEnumerable<Custom> Customers { get; set; } = [];
}

public record FormatRecord(
    string First,
    [CsvFormat("yes|no")] bool IsActive,
    [CsvFormat("yyyy|MM|dd")] DateTime BirthDate);

public class FormatClass
{
    public string First { get; set; }
    [CsvFormat("yes|no")]
    public bool IsActive { get; set; }
    [CsvFormat("yyyy|MM|dd")]
    public DateTime BirthDate { get; set; }
}


[TypeConverter(typeof(AmountConverter))]
public struct Amount(string currency, decimal value)
{
    public string Currency { get; set; } = currency;
    public decimal Value { get; set; } = value;
    public static Amount Parse(string s, IFormatProvider provider)
    {
        var parts = s.Split(' ');
        var currency = parts[0];
        var decimalValue = decimal.Parse(parts[1], provider);
        return new Amount { Currency = currency, Value = decimalValue };
    }
    public readonly string ToString(IFormatProvider provider)
    {
        return $"{Currency} {Value.ToString(provider)}";
    }

    public override readonly string ToString() => ToString(CultureInfo.CurrentCulture);
}

public class AmountConverter : TypeConverter
{
    public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
        => sourceType == typeof(string) || sourceType == typeof(Amount);
    public override bool CanConvertTo(ITypeDescriptorContext context, Type destinationType)
        => destinationType == typeof(string) || destinationType == typeof(Amount);
    public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
    {
        if (value is string s) return Amount.Parse(s, culture);
        return base.ConvertFrom(context, culture, value);
    }
    public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
    {
        if (value is Amount a && destinationType == typeof(string)) return a.ToString(culture);
        return base.ConvertTo(context, culture, value, destinationType);
    }
}
