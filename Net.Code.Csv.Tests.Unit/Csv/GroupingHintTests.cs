using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// The hint for a number grouped in another way than the culture groups (error-diagnostics spec, fix-grouping-hint):
/// western grouping read with a culture that groups 3 then 2, and the reverse. Each value is read with the delimiter
/// <c>,</c> (the value quoted) and <c>;</c>, through typed reading, a data reader getter and a read report.
/// </summary>
public class GroupingHintTests
{
    private const string Western =
        "The value has groups of 3 digits, but culture 'hi-IN' uses groups of 3, then 2 digits; "
        + "read it with a culture that uses groups of 3 digits, such as cultureInfo: CultureInfo.InvariantCulture.";

    private const string Indian =
        "The value has groups of 3, then 2 digits, but the invariant culture uses groups of 3 digits; "
        + "read it with a culture that uses groups of 3, then 2 digits, such as cultureInfo: new CultureInfo(\"hi-IN\").";

    private record Row(string Name, decimal Amount);

    public static TheoryData<string, string, char, string> Cases()
    {
        var data = new TheoryData<string, string, char, string>();
        foreach (var delimiter in new[] { ',', ';' })
        {
            data.Add("hi-IN", "100,000", delimiter, Western);
            data.Add("hi-IN", "1,000,000", delimiter, Western);
            data.Add("hi-IN", "-123,456.5", delimiter, Western);
            data.Add("", "1,00,000", delimiter, Indian);
            data.Add("", "12,34,567", delimiter, Indian);
        }
        return data;
    }

    private static CultureInfo Culture(string name) => name.Length == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(name);

    private static string Input(string value, char delimiter) => $"Name{delimiter}Amount\nJan{delimiter}\"{value}\"\n";

    [Theory]
    [MemberData(nameof(Cases))]
    public void TypedReading_HintNamesTheGrouping(string culture, string value, char delimiter, string expected)
    {
        var e = Assert.Throws<CsvConversionException>(() =>
            ReadCsv.FromString<Row>(Input(value, delimiter), delimiter: delimiter, hasHeaders: true, cultureInfo: Culture(culture)).ToList());

        Assert.Equal(value, e.RawValue);
        Assert.Equal(expected, e.Hint);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void DataReaderGetter_HintNamesTheGrouping(string culture, string value, char delimiter, string expected)
    {
        var schema = new CsvSchemaBuilder(Culture(culture)).AddString("Name").AddDecimal("Amount").Schema;
        using var reader = ReadCsv.FromString(Input(value, delimiter), delimiter: delimiter, hasHeaders: true, schema: schema);
        Assert.True(reader.Read());

        var e = Assert.Throws<CsvConversionException>(() => reader.GetDecimal(1));
        Assert.Equal(expected, e.Hint);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReadReport_RejectionHintNamesTheGrouping(string culture, string value, char delimiter, string expected)
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(
            new CsvDialect(Delimiter: delimiter, HasHeaders: true, Culture: Culture(culture)),
            Input(value, delimiter),
            report,
            CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip }).ToList();

        Assert.Empty(rows);
        var rejection = Assert.Single(report.Rejections);
        Assert.Equal(expected, rejection.Hint);
    }

    // The rule one value at a time

    [Theory]
    [InlineData("hi-IN", "1,00,000")]     // the culture's own grouping: the conversion does not fail
    [InlineData("hi-IN", "12,5")]         // no grouping of 3: a decimal comma
    [InlineData("hi-IN", "0,125")]        // starts with 0: a decimal comma
    [InlineData("", "1,2,3")]             // no grouping at all
    [InlineData("", "1,234")]             // fits both
    [InlineData("", "1.234,56")]          // a decimal comma
    [InlineData("", "1,00,000x")]         // not a number in any grouping
    [InlineData("nl-BE", "1.00.000")]     // the rule is only for a culture that groups with ',' and has a decimal point
    public void DigitGrouping_NoMatch_NoHint(string culture, string value)
    {
        Assert.Null(ErrorHints.DigitGrouping(value, typeof(decimal), Culture(culture)));
    }

    [Fact]
    public void DigitGrouping_IntegerTarget_NoHint()
    {
        // Integers accept no group separator in any culture.
        Assert.Null(ErrorHints.DigitGrouping("100,000", typeof(int), Culture("hi-IN")));
    }

    [Theory]
    [InlineData(typeof(double))]
    [InlineData(typeof(float))]
    public void DigitGrouping_FloatingPointTargets_Hint(Type type)
    {
        Assert.Equal(Western, ErrorHints.DigitGrouping("100,000", type, Culture("hi-IN")));
    }

    [Fact]
    public void DecimalComma_StillHintedInIndianCulture()
    {
        var hint = ErrorHints.For("12,5", typeof(decimal), null, Culture("hi-IN"), ';', null);
        Assert.Contains("decimal separator", hint);
    }

    [Fact]
    public void WrongDelimiter_StillHintedForValuesThatAreNoGrouping()
    {
        var hint = ErrorHints.For("1,2,3", typeof(decimal), null, CultureInfo.InvariantCulture, ';',
            s => decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out _));
        Assert.Contains("probably uses ',' as delimiter", hint);
    }
}
