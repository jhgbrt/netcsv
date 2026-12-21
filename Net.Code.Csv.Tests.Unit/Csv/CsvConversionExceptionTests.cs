using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class CsvConversionExceptionTests
{
    private static CsvConversionException Create(string rawValue = "abc", string format = null, string culture = "", string hint = null, Exception inner = null)
        => new(3, 1, "Age", rawValue, typeof(int), format, culture, hint, inner ?? new FormatException("inner"));

    [Test]
    public async Task Properties_AreSet()
    {
        var inner = new FormatException("inner");
        var e = new CsvConversionException(3, 1, "Age", "abc", typeof(int), "N0", "nl-BE", "a hint", inner);

        await Assert.That(e.LineNumber).IsEqualTo(3);
        await Assert.That(e.FieldNumber).IsEqualTo(1);
        await Assert.That(e.ColumnName).IsEqualTo("Age");
        await Assert.That(e.RawValue).IsEqualTo("abc");
        await Assert.That(e.TargetType).IsEqualTo(typeof(int));
        await Assert.That(e.Format).IsEqualTo("N0");
        await Assert.That(e.Culture).IsEqualTo("nl-BE");
        await Assert.That(e.Hint).IsEqualTo("a hint");
        await Assert.That(e.InnerException).IsSameReferenceAs(inner);
    }

    [Test]
    public async Task IsFormatException()
    {
        await Assert.That(Create()).IsAssignableTo<FormatException>();
    }

    [Test]
    public async Task Message_HasLineColumnValueAndType()
    {
        var e = Create();
        await Assert.That(e.Message).IsEqualTo("Cannot convert 'abc' to Int32 on line 3, column 'Age' (field 1), invariant culture.");
    }

    [Test]
    public async Task Message_HasFormatCultureAndHint()
    {
        var e = Create(format: "N0", culture: "nl-BE", hint: "Try something else.");
        await Assert.That(e.Message).IsEqualTo("Cannot convert 'abc' to Int32 on line 3, column 'Age' (field 1), format 'N0', culture 'nl-BE'. Try something else.");
    }

    [Test]
    public async Task Message_UnknownCulture_IsLeftOut()
    {
        var e = Create(culture: null);
        await Assert.That(e.Message).IsEqualTo("Cannot convert 'abc' to Int32 on line 3, column 'Age' (field 1).");
    }

    [Test]
    public async Task Message_RawValueOver100Characters_IsTruncated()
    {
        var raw = new string('x', 150);
        var e = Create(rawValue: raw);

        await Assert.That(e.Message).Contains($"'{new string('x', 100)}...'");
        await Assert.That(e.Message).DoesNotContain(new string('x', 101));
        await Assert.That(e.RawValue).IsEqualTo(raw);
    }

    [Test]
    public async Task Message_RawValueOf100Characters_IsNotTruncated()
    {
        var raw = new string('x', 100);
        var e = Create(rawValue: raw);

        await Assert.That(e.Message).Contains($"'{raw}'");
        await Assert.That(e.Message).DoesNotContain("...");
    }

    [Test]
    public async Task RawValue_Null_BecomesEmpty()
    {
        await Assert.That(Create(rawValue: null).RawValue).IsEqualTo("");
    }
}
