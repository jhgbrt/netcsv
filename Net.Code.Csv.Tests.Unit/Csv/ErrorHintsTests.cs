using System.Threading.Tasks;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// The hint rules one by one: each spec scenario, and for each rule a value that must not match.
/// </summary>
public class ErrorHintsTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly CultureInfo Belgian = CultureInfo.GetCultureInfo("nl-BE");

    private static Func<string, bool> IntConverts => s => int.TryParse(s, NumberStyles.Integer, Invariant, out _);

    // Decimal comma

    [Test]
    [Arguments("1.234,56", typeof(decimal))]
    [Arguments("-1.234.567,5", typeof(double))]
    [Arguments("12,5", typeof(float))]
    public async Task DecimalComma_WithPointCulture_Hints(string value, Type type)
    {
        var hint = ErrorHints.DecimalComma(value, type, Invariant);
        await Assert.That(hint).IsNotNull();
        await Assert.That(hint).Contains("','");
        await Assert.That(hint).Contains("'.'");
        await Assert.That(hint).Contains("decimal separator");
    }

    [Test]
    public async Task DecimalComma_DecimalCommaWithInvariantCulture_IsFirstRule()
    {
        // 1.234,56 also splits on ',' into two decimals: the decimal-comma rule must win over the delimiter rule.
        var hint = ErrorHints.For("1.234,56", typeof(decimal), null, Invariant, ';', s => decimal.TryParse(s, NumberStyles.Number, Invariant, out _));
        await Assert.That(hint).Contains("decimal separator");
    }

    [Test]
    [Arguments("1.234,56", typeof(int))]        // not a floating-point type
    [Arguments("1,234.56", typeof(decimal))]    // point is the decimal separator already
    [Arguments("1.23,56", typeof(decimal))]     // groups of the wrong size
    [Arguments("abc", typeof(decimal))]
    public async Task DecimalComma_NonMatchingValue_NoHint(string value, Type type)
    {
        await Assert.That(ErrorHints.DecimalComma(value, type, Invariant)).IsNull();
    }

    [Test]
    public async Task DecimalComma_CommaCulture_NoHint()
    {
        await Assert.That(ErrorHints.DecimalComma("1.234,56", typeof(decimal), Belgian)).IsNull();
    }

    [Test]
    public async Task DecimalComma_UnknownCulture_NoHint()
    {
        await Assert.That(ErrorHints.DecimalComma("1.234,56", typeof(decimal), null)).IsNull();
    }

    // Day-first dates

    [Test]
    public async Task DayFirstDate_UsFormat_HintsDayFirstFormat()
    {
        var hint = ErrorHints.DayFirstDate("25/12/2026", typeof(DateTime), "MM/dd/yyyy", Invariant);
        await Assert.That(hint).Contains("dd/MM/yyyy");
    }

    [Test]
    [Arguments("25.12.2026", "dd.MM.yyyy")]
    [Arguments("25-12-2026", "dd-MM-yyyy")]
    public async Task DayFirstDate_MonthFirstCulture_HintsWithSeparatorUsed(string value, string expected)
    {
        // The invariant culture's short date pattern is MM/dd/yyyy.
        var hint = ErrorHints.DayFirstDate(value, typeof(DateTime), null, Invariant);
        await Assert.That(hint).Contains(expected);
    }

    [Test]
    [Arguments("12/11/2026", "MM/dd/yyyy")]   // first number not greater than 12
    [Arguments("25/13/2026", "MM/dd/yyyy")]   // second number is not a month either
    [Arguments("25/12/26", "MM/dd/yyyy")]     // two-digit year
    [Arguments("2026-12-25", "MM/dd/yyyy")]   // year first
    [Arguments("25/12/2026", "dd/MM/yyyy")]   // format is day-first already
    [Arguments("25/12/2026", "yyyy-MM-dd")]   // format is not month-first
    public async Task DayFirstDate_NonMatchingValueOrFormat_NoHint(string value, string format)
    {
        await Assert.That(ErrorHints.DayFirstDate(value, typeof(DateTime), format, Invariant)).IsNull();
    }

    [Test]
    public async Task DayFirstDate_DayFirstCulture_NoHint()
    {
        await Assert.That(ErrorHints.DayFirstDate("25/12/2026", typeof(DateTime), null, Belgian)).IsNull();
    }

    [Test]
    public async Task DayFirstDate_NotDateTime_NoHint()
    {
        await Assert.That(ErrorHints.DayFirstDate("25/12/2026", typeof(string), "MM/dd/yyyy", Invariant)).IsNull();
    }

    // Boolean words

    [Test]
    [Arguments("ja", "ja|nee")]
    [Arguments("nee", "ja|nee")]
    [Arguments("Yes", "Yes|No")]
    [Arguments("N", "Y|N")]
    [Arguments("OUI", "OUI|NON")]
    [Arguments("0", "1|0")]
    public async Task BooleanWord_WithoutFormat_SuggestsFormat(string value, string pair)
    {
        var hint = ErrorHints.BooleanWord(value, typeof(bool), null);
        await Assert.That(hint).Contains($"[CsvFormat(\"{pair}\")]");
    }

    [Test]
    [Arguments("maybe", null)]       // not one of the words
    [Arguments("ja", "yes|no")]      // a format is set already
    public async Task BooleanWord_NonMatchingValueOrFormat_NoHint(string value, string format)
    {
        await Assert.That(ErrorHints.BooleanWord(value, typeof(bool), format)).IsNull();
    }

    [Test]
    public async Task BooleanWord_NotBoolean_NoHint()
    {
        await Assert.That(ErrorHints.BooleanWord("ja", typeof(int), null)).IsNull();
    }

    // Wrong delimiter

    [Test]
    public async Task SemicolonFileReadWithComma_HintsSemicolon()
    {
        var hint = ErrorHints.WrongDelimiter("1;2", typeof(int), ',', IntConverts);
        await Assert.That(hint).Contains("';'");
        await Assert.That(hint).Contains("not ','");
    }

    [Test]
    [Arguments("1\t2", "tab")]
    [Arguments("1|2", "'|'")]
    [Arguments("1;;2", "';'")]   // an empty part is allowed
    public async Task WrongDelimiter_OtherCandidates_Hint(string value, string expected)
    {
        await Assert.That(ErrorHints.WrongDelimiter(value, typeof(int), ',', IntConverts)).Contains(expected);
    }

    [Test]
    public async Task WrongDelimiter_CommaWhenDelimiterIsSemicolon_Hints()
    {
        await Assert.That(ErrorHints.WrongDelimiter("1,2", typeof(int), ';', IntConverts)).Contains("','");
    }

    [Test]
    [Arguments("1;x")]    // a part does not convert
    [Arguments("a;b")]
    [Arguments(";")]      // no part with a value
    [Arguments("12")]     // no candidate delimiter
    public async Task WrongDelimiter_PartsDoNotConvert_NoHint(string value)
    {
        await Assert.That(ErrorHints.WrongDelimiter(value, typeof(int), ',', IntConverts)).IsNull();
    }

    [Test]
    public async Task WrongDelimiter_ConfiguredDelimiterIsIgnored()
    {
        await Assert.That(ErrorHints.WrongDelimiter("1;2", typeof(int), ';', IntConverts)).IsNull();
    }

    [Test]
    public async Task WrongDelimiter_ConverterThatThrows_CountsAsNotConverting()
    {
        await Assert.That(ErrorHints.WrongDelimiter("1;2", typeof(int), ',', s => throw new OverflowException())).IsNull();
    }

    [Test]
    public async Task For_TextTarget_NoHint()
    {
        await Assert.That(ErrorHints.For("1;2", typeof(string), null, Invariant, ',', _ => true)).IsNull();
    }
}
