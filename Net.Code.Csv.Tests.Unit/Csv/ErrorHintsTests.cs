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

    [Theory]
    [InlineData("1.234,56", typeof(decimal))]
    [InlineData("-1.234.567,5", typeof(double))]
    [InlineData("12,5", typeof(float))]
    public void DecimalComma_WithPointCulture_Hints(string value, Type type)
    {
        var hint = ErrorHints.DecimalComma(value, type, Invariant);
        Assert.NotNull(hint);
        Assert.Contains("','", hint);
        Assert.Contains("'.'", hint);
        Assert.Contains("decimal separator", hint);
    }

    [Fact]
    public void DecimalComma_DecimalCommaWithInvariantCulture_IsFirstRule()
    {
        // 1.234,56 also splits on ',' into two decimals: the decimal-comma rule must win over the delimiter rule.
        var hint = ErrorHints.For("1.234,56", typeof(decimal), null, Invariant, ';', s => decimal.TryParse(s, NumberStyles.Number, Invariant, out _));
        Assert.Contains("decimal separator", hint);
    }

    [Theory]
    [InlineData("1.234,56", typeof(int))]        // not a floating-point type
    [InlineData("1,234.56", typeof(decimal))]    // point is the decimal separator already
    [InlineData("1.23,56", typeof(decimal))]     // groups of the wrong size
    [InlineData("abc", typeof(decimal))]
    public void DecimalComma_NonMatchingValue_NoHint(string value, Type type)
    {
        Assert.Null(ErrorHints.DecimalComma(value, type, Invariant));
    }

    [Fact]
    public void DecimalComma_CommaCulture_NoHint()
    {
        Assert.Null(ErrorHints.DecimalComma("1.234,56", typeof(decimal), Belgian));
    }

    [Fact]
    public void DecimalComma_UnknownCulture_NoHint()
    {
        Assert.Null(ErrorHints.DecimalComma("1.234,56", typeof(decimal), null));
    }

    // Day-first dates

    [Fact]
    public void DayFirstDate_UsFormat_HintsDayFirstFormat()
    {
        var hint = ErrorHints.DayFirstDate("25/12/2026", typeof(DateTime), "MM/dd/yyyy", Invariant);
        Assert.Contains("dd/MM/yyyy", hint);
    }

    [Theory]
    [InlineData("25.12.2026", "dd.MM.yyyy")]
    [InlineData("25-12-2026", "dd-MM-yyyy")]
    public void DayFirstDate_MonthFirstCulture_HintsWithSeparatorUsed(string value, string expected)
    {
        // The invariant culture's short date pattern is MM/dd/yyyy.
        var hint = ErrorHints.DayFirstDate(value, typeof(DateTime), null, Invariant);
        Assert.Contains(expected, hint);
    }

    [Theory]
    [InlineData("12/11/2026", "MM/dd/yyyy")]   // first number not greater than 12
    [InlineData("25/13/2026", "MM/dd/yyyy")]   // second number is not a month either
    [InlineData("25/12/26", "MM/dd/yyyy")]     // two-digit year
    [InlineData("2026-12-25", "MM/dd/yyyy")]   // year first
    [InlineData("25/12/2026", "dd/MM/yyyy")]   // format is day-first already
    [InlineData("25/12/2026", "yyyy-MM-dd")]   // format is not month-first
    public void DayFirstDate_NonMatchingValueOrFormat_NoHint(string value, string format)
    {
        Assert.Null(ErrorHints.DayFirstDate(value, typeof(DateTime), format, Invariant));
    }

    [Fact]
    public void DayFirstDate_DayFirstCulture_NoHint()
    {
        Assert.Null(ErrorHints.DayFirstDate("25/12/2026", typeof(DateTime), null, Belgian));
    }

    [Fact]
    public void DayFirstDate_NotDateTime_NoHint()
    {
        Assert.Null(ErrorHints.DayFirstDate("25/12/2026", typeof(string), "MM/dd/yyyy", Invariant));
    }

    // Boolean words

    [Theory]
    [InlineData("ja", "ja|nee")]
    [InlineData("nee", "ja|nee")]
    [InlineData("Yes", "Yes|No")]
    [InlineData("N", "Y|N")]
    [InlineData("OUI", "OUI|NON")]
    [InlineData("0", "1|0")]
    public void BooleanWord_WithoutFormat_SuggestsFormat(string value, string pair)
    {
        var hint = ErrorHints.BooleanWord(value, typeof(bool), null);
        Assert.Contains($"[CsvFormat(\"{pair}\")]", hint);
    }

    [Theory]
    [InlineData("maybe", null)]       // not one of the words
    [InlineData("ja", "yes|no")]      // a format is set already
    public void BooleanWord_NonMatchingValueOrFormat_NoHint(string value, string format)
    {
        Assert.Null(ErrorHints.BooleanWord(value, typeof(bool), format));
    }

    [Fact]
    public void BooleanWord_NotBoolean_NoHint()
    {
        Assert.Null(ErrorHints.BooleanWord("ja", typeof(int), null));
    }

    // Wrong delimiter

    [Fact]
    public void SemicolonFileReadWithComma_HintsSemicolon()
    {
        var hint = ErrorHints.WrongDelimiter("1;2", typeof(int), ',', IntConverts);
        Assert.Contains("';'", hint);
        Assert.Contains("not ','", hint);
    }

    [Theory]
    [InlineData("1\t2", "tab")]
    [InlineData("1|2", "'|'")]
    [InlineData("1;;2", "';'")]   // an empty part is allowed
    public void WrongDelimiter_OtherCandidates_Hint(string value, string expected)
    {
        Assert.Contains(expected, ErrorHints.WrongDelimiter(value, typeof(int), ',', IntConverts));
    }

    [Fact]
    public void WrongDelimiter_CommaWhenDelimiterIsSemicolon_Hints()
    {
        Assert.Contains("','", ErrorHints.WrongDelimiter("1,2", typeof(int), ';', IntConverts));
    }

    [Theory]
    [InlineData("1;x")]    // a part does not convert
    [InlineData("a;b")]
    [InlineData(";")]      // no part with a value
    [InlineData("12")]     // no candidate delimiter
    public void WrongDelimiter_PartsDoNotConvert_NoHint(string value)
    {
        Assert.Null(ErrorHints.WrongDelimiter(value, typeof(int), ',', IntConverts));
    }

    [Fact]
    public void WrongDelimiter_ConfiguredDelimiterIsIgnored()
    {
        Assert.Null(ErrorHints.WrongDelimiter("1;2", typeof(int), ';', IntConverts));
    }

    [Fact]
    public void WrongDelimiter_ConverterThatThrows_CountsAsNotConverting()
    {
        Assert.Null(ErrorHints.WrongDelimiter("1;2", typeof(int), ',', s => throw new OverflowException()));
    }

    [Fact]
    public void For_TextTarget_NoHint()
    {
        Assert.Null(ErrorHints.For("1;2", typeof(string), null, Invariant, ',', _ => true));
    }
}
