using System.Data;
using System.Threading.Tasks;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// Decimal, Double and Single conversions accept a group separator only between groups of digits of the culture's
/// group sizes (number-conversion spec). Covers the converter and the entry points that share it: typed reading,
/// schema columns through the data reader, and reading back what <see cref="CsvInspector"/> proposes.
/// </summary>
public class NumberConversionTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private record Row(string Name, decimal Amount);
    private record Measures(decimal Amount, double Ratio, float Weight, decimal? MaybeAmount, double? MaybeRatio);

    private static Converter ConverterFor(string culture)
        => new(culture.Length == 0 ? Invariant : CultureInfo.GetCultureInfo(culture));

    private static async Task AssertAllRead(string culture, string value, decimal expected)
    {
        var converter = ConverterFor(culture);
        await Assert.That(converter.ToDecimal(value.AsSpan())).IsEqualTo(expected);
        await Assert.That(converter.ToDouble(value.AsSpan())).IsEqualTo((double)expected);
        await Assert.That(converter.ToSingle(value.AsSpan())).IsEqualTo((float)expected);
    }

    private static void AssertAllRejected(string culture, string value)
    {
        var converter = ConverterFor(culture);
        Assert.ThrowsExactly<FormatException>(() => converter.ToDecimal(value.AsSpan()));
        Assert.ThrowsExactly<FormatException>(() => converter.ToDouble(value.AsSpan()));
        Assert.ThrowsExactly<FormatException>(() => converter.ToSingle(value.AsSpan()));
    }

    // Spec scenarios

    [Test]
    public async Task CommaDecimalWithInvariantCulture_ThrowsWithDecimalCommaHint()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() =>
            ReadCsv.FromString<Row>("Name;Amount\nJan;12,5\n", delimiter: ';', hasHeaders: true, cultureInfo: Invariant).ToList());

        await Assert.That(e.RawValue).IsEqualTo("12,5");
        await Assert.That(e.TargetType).IsEqualTo(typeof(decimal));
        await Assert.That(e.Hint).IsEqualTo("The value looks like it uses ',' as decimal separator, but the invariant culture uses '.'; "
            + "read it with a culture that uses ',', such as cultureInfo: new CultureInfo(\"nl-BE\").");
    }

    [Test]
    public async Task CorrectGrouping_StillReads()
    {
        var rows = ReadCsv.FromString<Row>("Name,Amount\nJan,\"1,234,567.5\"\n", hasHeaders: true, cultureInfo: Invariant).ToList();
        await Assert.That((await Assert.That(rows).HasSingleItem()).Amount).IsEqualTo(1234567.5m);
    }

    [Test]
    public async Task ValueWithoutSeparators_Reads()
        => await Assert.That(ConverterFor("").ToDouble("1234.5".AsSpan())).IsEqualTo(1234.5);

    [Test]
    public async Task GroupingInAnotherCulture_Reads()
        => await Assert.That(ConverterFor("nl-BE").ToDecimal("1.234,5".AsSpan())).IsEqualTo(1234.5m);

    // Valid shapes

    [Test]
    [Arguments("", "1,234", 1234)]
    [Arguments("", "1,234.5", 1234.5)]
    [Arguments("", "12,345,678", 12345678)]
    [Arguments("", "-1,234.5", -1234.5)]
    [Arguments("", "+1,234", 1234)]
    [Arguments("", " 1,234 ", 1234)]
    [Arguments("", "1234", 1234)]
    [Arguments("", "0.5", 0.5)]
    [Arguments("", ".5", 0.5)]
    [Arguments("hi-IN", "1,00,000", 100000)]
    [Arguments("hi-IN", "12,34,567.5", 1234567.5)]
    [Arguments("hi-IN", "1,234", 1234)]
    [Arguments("hi-IN", "-10,00,000", -1000000)]
    [Arguments("nl-BE", "-1.234.567,5", -1234567.5)]
    [Arguments("nl-BE", "12,5", 12.5)]
    public Task WellFormed_Reads(string culture, string value, double expected)
        => AssertAllRead(culture, value, (decimal)expected);

    // Misplaced separators

    [Test]
    [Arguments("", "12,5")]
    [Arguments("", "1,5")]
    [Arguments("", "1,2345")]
    [Arguments("", "1,23,4")]
    [Arguments("", "12,34,567")]
    [Arguments("", "1234,567")]
    [Arguments("", "0,125")]          // a decimal comma, not 125
    [Arguments("", "-0,125")]
    [Arguments("", "-12,5")]
    [Arguments("", "1,234,")]         // trailing separator
    [Arguments("", "1,,234")]         // two separators
    [Arguments("", ",")]              // only a group separator
    [Arguments("", ",123")]           // leading separator (already rejected by Parse)
    [Arguments("", "1,234.5,6")]      // separator after the decimal point (already rejected by Parse)
    [Arguments("", "1.234,5")]        // same
    [Arguments("hi-IN", "100,000")]   // western grouping: hi-IN groups 3 then 2
    [Arguments("hi-IN", "1,000,000")]
    [Arguments("hi-IN", "1,0,000")]
    [Arguments("nl-BE", "1.5")]
    [Arguments("nl-BE", "1.23.456,5")]
    public void Misplaced_IsRejected(string culture, string value)
        => AssertAllRejected(culture, value);

    [Test]
    [Arguments("1,234e5", 123400000)]
    [Arguments("1,234.5E-1", 123.45)]
    [Arguments("-1,234e2", -123400)]
    public async Task Exponent_WithCorrectGrouping_ReadsAsDouble(string value, double expected)
    {
        await Assert.That(ConverterFor("").ToDouble(value.AsSpan())).IsEqualTo(expected);
        await Assert.That(ConverterFor("").ToSingle(value.AsSpan())).IsEqualTo((float)expected);
    }

    [Test]
    [Arguments("12,5e3")]
    [Arguments("1,23e3")]
    public void Exponent_WithMisplacedSeparator_IsRejected(string value)
    {
        Assert.ThrowsExactly<FormatException>(() => ConverterFor("").ToDouble(value.AsSpan()));
        Assert.ThrowsExactly<FormatException>(() => ConverterFor("").ToSingle(value.AsSpan()));
    }

    [Test]
    public async Task TrailingSign_WithCorrectGrouping_ReadsAsDecimal()
        => await Assert.That(ConverterFor("").ToDecimal("1,234-".AsSpan())).IsEqualTo(-1234m);

    [Test]
    public void CurrencyAndPercent_AreStillNotAccepted()
    {
        // The number styles do not allow a currency symbol or percent sign; the group check does not change that.
        Assert.ThrowsExactly<FormatException>(() => ConverterFor("").ToDecimal("\u00A41,234".AsSpan()));
        Assert.ThrowsExactly<FormatException>(() => ConverterFor("").ToDouble("1,234%".AsSpan()));
    }

    [Test]
    public async Task NoBreakSpaceSeparator_GroupsAreChecked_AndSpacesTooAsNetAcceptsThem()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("fr-FR").Clone();
        culture.NumberFormat.NumberGroupSeparator = "\u00A0";
        var converter = new Converter(culture);

        await Assert.That(converter.ToDecimal("1\u00A0234\u00A0567,5".AsSpan())).IsEqualTo(1234567.5m);
        await Assert.That(converter.ToDecimal("1 234,5".AsSpan())).IsEqualTo(1234.5m);
        await Assert.That(converter.ToDecimal(" 1234,5 ".AsSpan())).IsEqualTo(1234.5m);
        Assert.ThrowsExactly<FormatException>(() => converter.ToDecimal("12 5".AsSpan()));
        Assert.ThrowsExactly<FormatException>(() => converter.ToDecimal("12\u00A05".AsSpan()));
        Assert.ThrowsExactly<FormatException>(() => converter.ToDecimal("1234\u00A0".AsSpan()));
    }

    [Test]
    public async Task MultiCharacterSeparator_GroupsAreChecked()
    {
        var culture = (CultureInfo)Invariant.Clone();
        culture.NumberFormat.NumberGroupSeparator = "''";
        var converter = new Converter(culture);

        await Assert.That(converter.ToDecimal("1''234''567".AsSpan())).IsEqualTo(1234567m);
        Assert.ThrowsExactly<FormatException>(() => converter.ToDecimal("12''5".AsSpan()));
    }

    [Test]
    public async Task CultureWithoutGrouping_RejectsAnyGroupSeparator()
    {
        var culture = (CultureInfo)Invariant.Clone();
        culture.NumberFormat.NumberGroupSizes = [0];
        var converter = new Converter(culture);

        await Assert.That(converter.ToDecimal("1234567".AsSpan())).IsEqualTo(1234567m);
        Assert.ThrowsExactly<FormatException>(() => converter.ToDecimal("1,234,567".AsSpan()));
    }

    [Test]
    public async Task FinalZeroGroupSize_LeavesTheRestUngrouped()
    {
        var culture = (CultureInfo)Invariant.Clone();
        culture.NumberFormat.NumberGroupSizes = [3, 0];
        var converter = new Converter(culture);

        await Assert.That(converter.ToDecimal("1234,567".AsSpan())).IsEqualTo(1234567m);
        Assert.ThrowsExactly<FormatException>(() => converter.ToDecimal("1,234,567".AsSpan()));
    }

    [Test]
    public async Task Rejection_MessageNamesSeparatorAndSizes()
    {
        var e = Assert.ThrowsExactly<FormatException>(() => ConverterFor("hi-IN").ToDecimal("100,000".AsSpan()));
        await Assert.That(e.Message).IsEqualTo("The group separator ',' is not between groups of digits; the culture's numbers use groups of 3, then 2 digits.");
    }

    // Typed reading

    [Test]
    public async Task TypedReading_AllNumericKinds_RejectDecimalComma()
    {
        foreach (var (line, column) in new[]
        {
            ("12,5;1;1;;", "Amount"),
            ("1;12,5;1;;", "Ratio"),
            ("1;1;12,5;;", "Weight"),
            ("1;1;1;12,5;", "MaybeAmount"),
            ("1;1;1;;12,5", "MaybeRatio"),
        })
        {
            var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Measures>(
                "Amount;Ratio;Weight;MaybeAmount;MaybeRatio\n" + line + "\n", delimiter: ';', hasHeaders: true).ToList());
            await Assert.That(e.ColumnName).IsEqualTo(column);
            await Assert.That(e.RawValue).IsEqualTo("12,5");
            await Assert.That(e.Hint).Contains("decimal separator");
        }
    }

    [Test]
    public async Task TypedReading_WithSkip_RejectsAndReportsDecimalComma()
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(
            new CsvDialect(Delimiter: ';', HasHeaders: true),
            "Name;Amount\nJan;12,5\nPiet;1,234.5\n",
            report,
            CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip }).ToList();

        await Assert.That((await Assert.That(rows).HasSingleItem()).Amount).IsEqualTo(1234.5m);
        var rejection = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(rejection.Reason).IsEqualTo(CsvRejectionReason.Conversion);
        await Assert.That(rejection.ColumnName).IsEqualTo("Amount");
        await Assert.That(rejection.Hint).Contains("decimal separator");
    }

    // Schema columns through the data reader

    [Test]
    public async Task DataReaderWithSchema_GettersRejectDecimalComma()
    {
        var schema = new CsvSchemaBuilder().AddDecimal("D").AddDouble("X").AddSingle("F").Schema;

        using var reader = ReadCsv.FromString("D;X;F\n12,5;12,5;12,5\n", delimiter: ';', hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();
        foreach (var get in new Func<object>[]
        {
            () => reader.GetDecimal(0),
            () => reader.GetDouble(1),
            () => reader.GetFloat(2),
            () => reader.GetValue(0),
            () => reader.GetValue(1),
            () => reader.GetValue(2),
        })
        {
            var e = Assert.ThrowsExactly<CsvConversionException>(() => get());
            await Assert.That(e.RawValue).IsEqualTo("12,5");
            await Assert.That(e.Hint).Contains("decimal separator");
        }
    }

    [Test]
    public async Task DataReaderWithSchema_GettersReadCorrectGrouping()
    {
        var schema = new CsvSchemaBuilder().AddDecimal("D").AddDouble("X").AddSingle("F").Schema;

        using var reader = ReadCsv.FromString("D;X;F\n1,234.5;1,234.5;1,234.5\n", delimiter: ';', hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetDecimal(0)).IsEqualTo(1234.5m);
        await Assert.That(reader.GetDouble(1)).IsEqualTo(1234.5);
        await Assert.That(reader.GetFloat(2)).IsEqualTo(1234.5f);
        await Assert.That(reader.GetValue(0)).IsEqualTo(1234.5m);
    }

    // Inspection proposes only what conversion accepts

    [Test]
    public async Task InspectedDecimalCommaFile_ReadsBackWithDialectAndSchema()
    {
        const string input = "Id;Amount;Ratio\n1;1.234,56;12,5\n2;12,00;0,125\n3;7;1.000.000,5\n";
        var inspection = CsvInspector.InspectString(input);
        await Assert.That(inspection.Columns[1].Type).IsEqualTo(typeof(decimal));

        using var reader = ReadCsv.FromString(inspection.Dialect, input, inspection.ToSchema());
        var amounts = new List<object>();
        var ratios = new List<object>();
        while (reader.Read())
        {
            amounts.Add(reader.GetValue(1));
            ratios.Add(reader.GetValue(2));
        }

        await Assert.That(amounts).IsEquivalentTo(new object[] { 1234.56m, 12.00m, 7m }, CollectionOrdering.Matching);
        await Assert.That(ratios).IsEquivalentTo(new object[] { 12.5m, 0.125m, 1000000.5m }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task InspectedDecimalCommaValuesInCommaDelimitedFile_ReadBackAsDecimalComma()
    {
        // 12,5 and 1,5 would be rejected with the invariant culture: inspection must detect the decimal comma, so
        // that what it proposes reads back, 1,234 included.
        const string input = "Id,Amount\n1,\"12,5\"\n2,\"1,5\"\n3,\"1,234\"\n";
        var inspection = CsvInspector.InspectString(input);
        await Assert.That(inspection.Dialect.Culture.NumberFormat.NumberDecimalSeparator).IsEqualTo(",");
        await Assert.That(inspection.Columns[1].Type).IsEqualTo(typeof(decimal));

        using var reader = ReadCsv.FromString(inspection.Dialect, input, inspection.ToSchema());
        var amounts = new List<object>();
        while (reader.Read())
        {
            amounts.Add(reader.GetValue(1));
        }
        await Assert.That(amounts).IsEquivalentTo(new object[] { 12.5m, 1.5m, 1.234m }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task InspectedFileWithLeadingZeroGroups_IsNotProposedAsNumber()
    {
        // 0,123 and 0,456 fit neither a decimal point grouping nor any number shape the conversion accepts in a
        // ',' grouped culture; the inspector keeps them as text, so reading back does not throw.
        const string input = "Id;Code\n1;0,123\n2;0,456\n3;1.5\n";
        var inspection = CsvInspector.InspectString(input);

        using var reader = ReadCsv.FromString(inspection.Dialect, input, inspection.ToSchema());
        var count = 0;
        while (reader.Read())
        {
            for (var i = 0; i < reader.FieldCount; i++) reader.GetValue(i);
            count++;
        }
        await Assert.That(count).IsEqualTo(3);
    }

    // The check itself

    [Test]
    public async Task Check_DoesNotAllocate_ForAcceptedValues()
    {
        var invariant = ConverterFor("");
        var indian = ConverterFor("hi-IN");
        void Convert()
        {
            invariant.ToDecimal("1234.5".AsSpan());
            invariant.ToDecimal("1,234,567.5".AsSpan());
            invariant.ToDouble("1,234,567.5".AsSpan());
            invariant.ToSingle("1,234".AsSpan());
            indian.ToDecimal("1,00,000".AsSpan());
        }

        Convert();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++) Convert();
        await Assert.That(GC.GetAllocatedBytesForCurrentThread() - before).IsEqualTo(0);
    }

    [Test]
    public async Task IsValid_ValueWithoutSeparator_IsTrue()
        => await Assert.That(NumberGroups.IsValid("1234.5".AsSpan(), Invariant.NumberFormat, Invariant.NumberFormat.NumberGroupSizes)).IsTrue();
}
