using System.Data;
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

    private static void AssertAllRead(string culture, string value, decimal expected)
    {
        var converter = ConverterFor(culture);
        Assert.Equal(expected, converter.ToDecimal(value.AsSpan()));
        Assert.Equal((double)expected, converter.ToDouble(value.AsSpan()));
        Assert.Equal((float)expected, converter.ToSingle(value.AsSpan()));
    }

    private static void AssertAllRejected(string culture, string value)
    {
        var converter = ConverterFor(culture);
        Assert.Throws<FormatException>(() => converter.ToDecimal(value.AsSpan()));
        Assert.Throws<FormatException>(() => converter.ToDouble(value.AsSpan()));
        Assert.Throws<FormatException>(() => converter.ToSingle(value.AsSpan()));
    }

    // Spec scenarios

    [Fact]
    public void CommaDecimalWithInvariantCulture_ThrowsWithDecimalCommaHint()
    {
        var e = Assert.Throws<CsvConversionException>(() =>
            ReadCsv.FromString<Row>("Name;Amount\nJan;12,5\n", delimiter: ';', hasHeaders: true, cultureInfo: Invariant).ToList());

        Assert.Equal("12,5", e.RawValue);
        Assert.Equal(typeof(decimal), e.TargetType);
        Assert.Equal(
            "The value looks like it uses ',' as decimal separator, but the invariant culture uses '.'; "
            + "read it with a culture that uses ',', such as cultureInfo: new CultureInfo(\"nl-BE\").",
            e.Hint);
    }

    [Fact]
    public void CorrectGrouping_StillReads()
    {
        var rows = ReadCsv.FromString<Row>("Name,Amount\nJan,\"1,234,567.5\"\n", hasHeaders: true, cultureInfo: Invariant).ToList();
        Assert.Equal(1234567.5m, Assert.Single(rows).Amount);
    }

    [Fact]
    public void ValueWithoutSeparators_Reads()
        => Assert.Equal(1234.5, ConverterFor("").ToDouble("1234.5".AsSpan()));

    [Fact]
    public void GroupingInAnotherCulture_Reads()
        => Assert.Equal(1234.5m, ConverterFor("nl-BE").ToDecimal("1.234,5".AsSpan()));

    // Valid shapes

    [Theory]
    [InlineData("", "1,234", 1234)]
    [InlineData("", "1,234.5", 1234.5)]
    [InlineData("", "12,345,678", 12345678)]
    [InlineData("", "-1,234.5", -1234.5)]
    [InlineData("", "+1,234", 1234)]
    [InlineData("", " 1,234 ", 1234)]
    [InlineData("", "1234", 1234)]
    [InlineData("", "0.5", 0.5)]
    [InlineData("", ".5", 0.5)]
    [InlineData("hi-IN", "1,00,000", 100000)]
    [InlineData("hi-IN", "12,34,567.5", 1234567.5)]
    [InlineData("hi-IN", "1,234", 1234)]
    [InlineData("hi-IN", "-10,00,000", -1000000)]
    [InlineData("nl-BE", "-1.234.567,5", -1234567.5)]
    [InlineData("nl-BE", "12,5", 12.5)]
    public void WellFormed_Reads(string culture, string value, double expected)
        => AssertAllRead(culture, value, (decimal)expected);

    // Misplaced separators

    [Theory]
    [InlineData("", "12,5")]
    [InlineData("", "1,5")]
    [InlineData("", "1,2345")]
    [InlineData("", "1,23,4")]
    [InlineData("", "12,34,567")]
    [InlineData("", "1234,567")]
    [InlineData("", "0,125")]          // a decimal comma, not 125
    [InlineData("", "-0,125")]
    [InlineData("", "-12,5")]
    [InlineData("", "1,234,")]         // trailing separator
    [InlineData("", "1,,234")]         // two separators
    [InlineData("", ",")]              // only a group separator
    [InlineData("", ",123")]           // leading separator (already rejected by Parse)
    [InlineData("", "1,234.5,6")]      // separator after the decimal point (already rejected by Parse)
    [InlineData("", "1.234,5")]        // same
    [InlineData("hi-IN", "100,000")]   // western grouping: hi-IN groups 3 then 2
    [InlineData("hi-IN", "1,000,000")]
    [InlineData("hi-IN", "1,0,000")]
    [InlineData("nl-BE", "1.5")]
    [InlineData("nl-BE", "1.23.456,5")]
    public void Misplaced_IsRejected(string culture, string value)
        => AssertAllRejected(culture, value);

    [Theory]
    [InlineData("1,234e5", 123400000)]
    [InlineData("1,234.5E-1", 123.45)]
    [InlineData("-1,234e2", -123400)]
    public void Exponent_WithCorrectGrouping_ReadsAsDouble(string value, double expected)
    {
        Assert.Equal(expected, ConverterFor("").ToDouble(value.AsSpan()));
        Assert.Equal((float)expected, ConverterFor("").ToSingle(value.AsSpan()));
    }

    [Theory]
    [InlineData("12,5e3")]
    [InlineData("1,23e3")]
    public void Exponent_WithMisplacedSeparator_IsRejected(string value)
    {
        Assert.Throws<FormatException>(() => ConverterFor("").ToDouble(value.AsSpan()));
        Assert.Throws<FormatException>(() => ConverterFor("").ToSingle(value.AsSpan()));
    }

    [Fact]
    public void TrailingSign_WithCorrectGrouping_ReadsAsDecimal()
        => Assert.Equal(-1234m, ConverterFor("").ToDecimal("1,234-".AsSpan()));

    [Fact]
    public void CurrencyAndPercent_AreStillNotAccepted()
    {
        // The number styles do not allow a currency symbol or percent sign; the group check does not change that.
        Assert.Throws<FormatException>(() => ConverterFor("").ToDecimal("\u00A41,234".AsSpan()));
        Assert.Throws<FormatException>(() => ConverterFor("").ToDouble("1,234%".AsSpan()));
    }

    [Fact]
    public void NoBreakSpaceSeparator_GroupsAreChecked_AndSpacesTooAsNetAcceptsThem()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("fr-FR").Clone();
        culture.NumberFormat.NumberGroupSeparator = "\u00A0";
        var converter = new Converter(culture);

        Assert.Equal(1234567.5m, converter.ToDecimal("1\u00A0234\u00A0567,5".AsSpan()));
        Assert.Equal(1234.5m, converter.ToDecimal("1 234,5".AsSpan()));
        Assert.Equal(1234.5m, converter.ToDecimal(" 1234,5 ".AsSpan()));
        Assert.Throws<FormatException>(() => converter.ToDecimal("12 5".AsSpan()));
        Assert.Throws<FormatException>(() => converter.ToDecimal("12\u00A05".AsSpan()));
        Assert.Throws<FormatException>(() => converter.ToDecimal("1234\u00A0".AsSpan()));
    }

    [Fact]
    public void MultiCharacterSeparator_GroupsAreChecked()
    {
        var culture = (CultureInfo)Invariant.Clone();
        culture.NumberFormat.NumberGroupSeparator = "''";
        var converter = new Converter(culture);

        Assert.Equal(1234567m, converter.ToDecimal("1''234''567".AsSpan()));
        Assert.Throws<FormatException>(() => converter.ToDecimal("12''5".AsSpan()));
    }

    [Fact]
    public void CultureWithoutGrouping_RejectsAnyGroupSeparator()
    {
        var culture = (CultureInfo)Invariant.Clone();
        culture.NumberFormat.NumberGroupSizes = [0];
        var converter = new Converter(culture);

        Assert.Equal(1234567m, converter.ToDecimal("1234567".AsSpan()));
        Assert.Throws<FormatException>(() => converter.ToDecimal("1,234,567".AsSpan()));
    }

    [Fact]
    public void FinalZeroGroupSize_LeavesTheRestUngrouped()
    {
        var culture = (CultureInfo)Invariant.Clone();
        culture.NumberFormat.NumberGroupSizes = [3, 0];
        var converter = new Converter(culture);

        Assert.Equal(1234567m, converter.ToDecimal("1234,567".AsSpan()));
        Assert.Throws<FormatException>(() => converter.ToDecimal("1,234,567".AsSpan()));
    }

    [Fact]
    public void Rejection_MessageNamesSeparatorAndSizes()
    {
        var e = Assert.Throws<FormatException>(() => ConverterFor("hi-IN").ToDecimal("100,000".AsSpan()));
        Assert.Equal("The group separator ',' is not between groups of digits; the culture's numbers use groups of 3, then 2 digits.", e.Message);
    }

    // Typed reading

    [Fact]
    public void TypedReading_AllNumericKinds_RejectDecimalComma()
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
            var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Measures>(
                "Amount;Ratio;Weight;MaybeAmount;MaybeRatio\n" + line + "\n", delimiter: ';', hasHeaders: true).ToList());
            Assert.Equal(column, e.ColumnName);
            Assert.Equal("12,5", e.RawValue);
            Assert.Contains("decimal separator", e.Hint);
        }
    }

    [Fact]
    public void TypedReading_WithSkip_RejectsAndReportsDecimalComma()
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(
            new CsvDialect(Delimiter: ';', HasHeaders: true),
            "Name;Amount\nJan;12,5\nPiet;1,234.5\n",
            report,
            CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip }).ToList();

        Assert.Equal(1234.5m, Assert.Single(rows).Amount);
        var rejection = Assert.Single(report.Rejections);
        Assert.Equal(CsvRejectionReason.Conversion, rejection.Reason);
        Assert.Equal("Amount", rejection.ColumnName);
        Assert.Contains("decimal separator", rejection.Hint);
    }

    // Schema columns through the data reader

    [Fact]
    public void DataReaderWithSchema_GettersRejectDecimalComma()
    {
        var schema = new CsvSchemaBuilder().AddDecimal("D").AddDouble("X").AddSingle("F").Schema;

        using var reader = ReadCsv.FromString("D;X;F\n12,5;12,5;12,5\n", delimiter: ';', hasHeaders: true, schema: schema);
        Assert.True(reader.Read());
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
            var e = Assert.Throws<CsvConversionException>(get);
            Assert.Equal("12,5", e.RawValue);
            Assert.Contains("decimal separator", e.Hint);
        }
    }

    [Fact]
    public void DataReaderWithSchema_GettersReadCorrectGrouping()
    {
        var schema = new CsvSchemaBuilder().AddDecimal("D").AddDouble("X").AddSingle("F").Schema;

        using var reader = ReadCsv.FromString("D;X;F\n1,234.5;1,234.5;1,234.5\n", delimiter: ';', hasHeaders: true, schema: schema);
        Assert.True(reader.Read());
        Assert.Equal(1234.5m, reader.GetDecimal(0));
        Assert.Equal(1234.5, reader.GetDouble(1));
        Assert.Equal(1234.5f, reader.GetFloat(2));
        Assert.Equal(1234.5m, reader.GetValue(0));
    }

    // Inspection proposes only what conversion accepts

    [Fact]
    public void InspectedDecimalCommaFile_ReadsBackWithDialectAndSchema()
    {
        const string input = "Id;Amount;Ratio\n1;1.234,56;12,5\n2;12,00;0,125\n3;7;1.000.000,5\n";
        var inspection = CsvInspector.InspectString(input);
        Assert.Equal(typeof(decimal), inspection.Columns[1].Type);

        using var reader = ReadCsv.FromString(inspection.Dialect, input, inspection.ToSchema());
        var amounts = new List<object>();
        var ratios = new List<object>();
        while (reader.Read())
        {
            amounts.Add(reader.GetValue(1));
            ratios.Add(reader.GetValue(2));
        }

        Assert.Equal(new object[] { 1234.56m, 12.00m, 7m }, amounts);
        Assert.Equal(new object[] { 12.5m, 0.125m, 1000000.5m }, ratios);
    }

    [Fact]
    public void InspectedDecimalCommaValuesInCommaDelimitedFile_ReadBackAsDecimalComma()
    {
        // 12,5 and 1,5 would be rejected with the invariant culture: inspection must detect the decimal comma, so
        // that what it proposes reads back, 1,234 included.
        const string input = "Id,Amount\n1,\"12,5\"\n2,\"1,5\"\n3,\"1,234\"\n";
        var inspection = CsvInspector.InspectString(input);
        Assert.Equal(",", inspection.Dialect.Culture.NumberFormat.NumberDecimalSeparator);
        Assert.Equal(typeof(decimal), inspection.Columns[1].Type);

        using var reader = ReadCsv.FromString(inspection.Dialect, input, inspection.ToSchema());
        var amounts = new List<object>();
        while (reader.Read())
        {
            amounts.Add(reader.GetValue(1));
        }
        Assert.Equal(new object[] { 12.5m, 1.5m, 1.234m }, amounts);
    }

    [Fact]
    public void InspectedFileWithLeadingZeroGroups_IsNotProposedAsNumber()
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
        Assert.Equal(3, count);
    }

    // The check itself

    [Fact]
    public void Check_DoesNotAllocate_ForAcceptedValues()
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
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void IsValid_ValueWithoutSeparator_IsTrue()
        => Assert.True(NumberGroups.IsValid("1234.5".AsSpan(), Invariant.NumberFormat, Invariant.NumberFormat.NumberGroupSizes));
}
