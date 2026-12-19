namespace Net.Code.Csv.Tests.Unit.Csv;

public class CsvConversionExceptionTests
{
    private static CsvConversionException Create(string rawValue = "abc", string format = null, string culture = "", string hint = null, Exception inner = null)
        => new(3, 1, "Age", rawValue, typeof(int), format, culture, hint, inner ?? new FormatException("inner"));

    [Fact]
    public void Properties_AreSet()
    {
        var inner = new FormatException("inner");
        var e = new CsvConversionException(3, 1, "Age", "abc", typeof(int), "N0", "nl-BE", "a hint", inner);

        Assert.Equal(3, e.LineNumber);
        Assert.Equal(1, e.FieldNumber);
        Assert.Equal("Age", e.ColumnName);
        Assert.Equal("abc", e.RawValue);
        Assert.Equal(typeof(int), e.TargetType);
        Assert.Equal("N0", e.Format);
        Assert.Equal("nl-BE", e.Culture);
        Assert.Equal("a hint", e.Hint);
        Assert.Same(inner, e.InnerException);
    }

    [Fact]
    public void IsFormatException()
    {
        Assert.IsAssignableFrom<FormatException>(Create());
    }

    [Fact]
    public void Message_HasLineColumnValueAndType()
    {
        var e = Create();
        Assert.Equal("Cannot convert 'abc' to Int32 on line 3, column 'Age' (field 1), invariant culture.", e.Message);
    }

    [Fact]
    public void Message_HasFormatCultureAndHint()
    {
        var e = Create(format: "N0", culture: "nl-BE", hint: "Try something else.");
        Assert.Equal("Cannot convert 'abc' to Int32 on line 3, column 'Age' (field 1), format 'N0', culture 'nl-BE'. Try something else.", e.Message);
    }

    [Fact]
    public void Message_UnknownCulture_IsLeftOut()
    {
        var e = Create(culture: null);
        Assert.Equal("Cannot convert 'abc' to Int32 on line 3, column 'Age' (field 1).", e.Message);
    }

    [Fact]
    public void Message_RawValueOver100Characters_IsTruncated()
    {
        var raw = new string('x', 150);
        var e = Create(rawValue: raw);

        Assert.Contains($"'{new string('x', 100)}...'", e.Message);
        Assert.DoesNotContain(new string('x', 101), e.Message);
        Assert.Equal(raw, e.RawValue);
    }

    [Fact]
    public void Message_RawValueOf100Characters_IsNotTruncated()
    {
        var raw = new string('x', 100);
        var e = Create(rawValue: raw);

        Assert.Contains($"'{raw}'", e.Message);
        Assert.DoesNotContain("...", e.Message);
    }

    [Fact]
    public void RawValue_Null_BecomesEmpty()
    {
        Assert.Equal("", Create(rawValue: null).RawValue);
    }
}
