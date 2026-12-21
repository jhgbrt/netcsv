using System.Threading.Tasks;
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

    public static IEnumerable<(string, string, char, string)> Cases()
    {
        var data = new List<(string, string, char, string)>();
        foreach (var delimiter in new[] { ',', ';' })
        {
            data.Add(("hi-IN", "100,000", delimiter, Western));
            data.Add(("hi-IN", "1,000,000", delimiter, Western));
            data.Add(("hi-IN", "-123,456.5", delimiter, Western));
            data.Add(("", "1,00,000", delimiter, Indian));
            data.Add(("", "12,34,567", delimiter, Indian));
        }
        return data;
    }

    private static CultureInfo Culture(string name) => name.Length == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(name);

    private static string Input(string value, char delimiter) => $"Name{delimiter}Amount\nJan{delimiter}\"{value}\"\n";

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task TypedReading_HintNamesTheGrouping(string culture, string value, char delimiter, string expected)
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() =>
            ReadCsv.FromString<Row>(Input(value, delimiter), delimiter: delimiter, hasHeaders: true, cultureInfo: Culture(culture)).ToList());

        await Assert.That(e.RawValue).IsEqualTo(value);
        await Assert.That(e.Hint).IsEqualTo(expected);
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task DataReaderGetter_HintNamesTheGrouping(string culture, string value, char delimiter, string expected)
    {
        var schema = new CsvSchemaBuilder(Culture(culture)).AddString("Name").AddDecimal("Amount").Schema;
        using var reader = ReadCsv.FromString(Input(value, delimiter), delimiter: delimiter, hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();

        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetDecimal(1));
        await Assert.That(e.Hint).IsEqualTo(expected);
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task ReadReport_RejectionHintNamesTheGrouping(string culture, string value, char delimiter, string expected)
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(
            new CsvDialect(Delimiter: delimiter, HasHeaders: true, Culture: Culture(culture)),
            Input(value, delimiter),
            report,
            CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip }).ToList();

        await Assert.That(rows).IsEmpty();
        var rejection = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(rejection.Hint).IsEqualTo(expected);
    }

    // The rule one value at a time

    [Test]
    [Arguments("hi-IN", "1,00,000")]     // the culture's own grouping: the conversion does not fail
    [Arguments("hi-IN", "12,5")]         // no grouping of 3: a decimal comma
    [Arguments("hi-IN", "0,125")]        // starts with 0: a decimal comma
    [Arguments("", "1,2,3")]             // no grouping at all
    [Arguments("", "1,234")]             // fits both
    [Arguments("", "1.234,56")]          // a decimal comma
    [Arguments("", "1,00,000x")]         // not a number in any grouping
    [Arguments("nl-BE", "1.00.000")]     // the rule is only for a culture that groups with ',' and has a decimal point
    public async Task DigitGrouping_NoMatch_NoHint(string culture, string value)
    {
        await Assert.That(ErrorHints.DigitGrouping(value, typeof(decimal), Culture(culture))).IsNull();
    }

    [Test]
    public async Task DigitGrouping_IntegerTarget_NoHint()
    {
        // Integers accept no group separator in any culture.
        await Assert.That(ErrorHints.DigitGrouping("100,000", typeof(int), Culture("hi-IN"))).IsNull();
    }

    [Test]
    [Arguments(typeof(double))]
    [Arguments(typeof(float))]
    public async Task DigitGrouping_FloatingPointTargets_Hint(Type type)
    {
        await Assert.That(ErrorHints.DigitGrouping("100,000", type, Culture("hi-IN"))).IsEqualTo(Western);
    }

    [Test]
    public async Task DecimalComma_StillHintedInIndianCulture()
    {
        var hint = ErrorHints.For("12,5", typeof(decimal), null, Culture("hi-IN"), ';', null);
        await Assert.That(hint).Contains("decimal separator");
    }

    [Test]
    public async Task WrongDelimiter_StillHintedForValuesThatAreNoGrouping()
    {
        var hint = ErrorHints.For("1,2,3", typeof(decimal), null, CultureInfo.InvariantCulture, ';',
            s => decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out _));
        await Assert.That(hint).Contains("probably uses ',' as delimiter");
    }
}
