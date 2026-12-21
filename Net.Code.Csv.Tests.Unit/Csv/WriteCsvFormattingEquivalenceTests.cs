using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// Verifies that the writer formats each supported type exactly as
/// <see cref="Net.Code.Csv.Impl.Converter.ToString(object, string)"/> (the TypeDescriptor based reference) does,
/// for many values and cultures (including cultures with non-ASCII digits, minus signs and separators).
/// </summary>
public class WriteCsvFormattingEquivalenceTests
{
    public record Holder<T>(T V);

    static readonly string[] CultureNames = ["", "nl-BE", "en-US", "fr-FR", "de-CH", "sv-SE", "nb-NO", "ar-SA", "fa-IR", "hi-IN", "ja-JP"];

    static async Task AssertSame<T>(IEnumerable<T> values)
    {
        foreach (var name in CultureNames)
        {
            var culture = name == "" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(name);
            var converter = new Net.Code.Csv.Impl.Converter(culture);
            foreach (var value in values)
            {
                var expected = new StringBuilder(converter.ToString(value, null)).QuoteIfNecessary('"', ',', '"').ToString() + Environment.NewLine;
                var actual = WriteCsv.ToString([new Holder<T>(value)], cultureInfo: culture);
                await Assert.That(expected == actual).IsTrue().Because($"{typeof(T).Name} {value} [{name}]: expected '{expected}' but got '{actual}'");
                var boxed = WriteCsv.ToString([new Holder<object>(value)], cultureInfo: culture);
                await Assert.That(boxed).IsEqualTo(expected);
            }
        }
    }

    static IEnumerable<long> Longs()
    {
        var rnd = new Random(42);
        long[] fixedValues = [0, 1, -1, 9, 10, -10, 999, 1000, -1000, 1234567, int.MinValue, int.MaxValue, long.MinValue, long.MaxValue];
        foreach (var v in fixedValues) yield return v;
        for (var i = 0; i < 200; i++) yield return rnd.NextInt64(long.MinValue, long.MaxValue) >> rnd.Next(0, 63);
    }

    static IEnumerable<double> Doubles()
    {
        var rnd = new Random(7);
        double[] fixedValues = [0.0, -0.0, 1, -1, 0.1, 0.2 + 0.1, 1e15, 1e16, 1e17, 1e-5, 1e-7, 123456789.123456789, double.Epsilon, double.MaxValue, double.MinValue, double.NaN, double.PositiveInfinity, double.NegativeInfinity, Math.PI, -Math.E];
        foreach (var v in fixedValues) yield return v;
        for (var i = 0; i < 300; i++) yield return (rnd.NextDouble() - 0.5) * Math.Pow(10, rnd.Next(-30, 30));
    }

    static IEnumerable<decimal> Decimals()
    {
        var rnd = new Random(3);
        decimal[] fixedValues = [0m, -0m, 0.0m, 1.10m, -1.10m, 0.000001m, 123456789.123456789m, decimal.MaxValue, decimal.MinValue, decimal.One / 3];
        foreach (var v in fixedValues) yield return v;
        for (var i = 0; i < 200; i++) yield return new decimal(rnd.Next(), rnd.Next(), rnd.Next(), rnd.Next(2) == 0, (byte)rnd.Next(0, 29));
    }

    [Test] public Task Int32() => AssertSame(Longs().Select(v => (int)v));
    [Test] public Task NullableInt32() => AssertSame(Longs().Select(v => (int?)v).Append(null));
    [Test] public Task Int64() => AssertSame(Longs());
    [Test] public Task NullableInt64() => AssertSame(Longs().Select(v => (long?)v).Append(null));
    [Test] public Task Int16() => AssertSame(Longs().Select(v => (short)v));
    [Test] public Task SByte() => AssertSame(Longs().Select(v => (sbyte)v));
    [Test] public Task Byte() => AssertSame(Longs().Select(v => (byte)v));
    [Test] public Task UInt16() => AssertSame(Longs().Select(v => (ushort)v));
    [Test] public Task UInt32() => AssertSame(Longs().Select(v => (uint)v));
    [Test] public Task UInt64() => AssertSame(Longs().Select(v => (ulong)v));
    [Test] public Task Double() => AssertSame(Doubles());
    [Test] public Task NullableDouble() => AssertSame(Doubles().Select(v => (double?)v).Append(null));
    [Test] public Task Single() => AssertSame(Doubles().Select(v => (float)v));
    [Test] public Task NullableSingle() => AssertSame(Doubles().Select(v => (float?)v).Append(null));
    [Test] public Task Decimal() => AssertSame(Decimals());
    [Test] public Task NullableDecimal() => AssertSame(Decimals().Select(v => (decimal?)v).Append(null));
    [Test] public Task Char() => AssertSame(new[] { 'a', '\0', ',', '"', '\n', '\r', ' ', 'é', '￿' });
    [Test] public Task NullableChar() => AssertSame(new char?[] { 'a', '\0', ',', null });
    [Test] public Task Boolean() => AssertSame(new[] { true, false });
    [Test] public Task NullableBoolean() => AssertSame(new bool?[] { true, false, null });
    [Test] public Task Guid() => AssertSame(new System.Guid?[] { System.Guid.Empty, new System.Guid("0f8fad5b-d9cb-469f-a165-70867728950e"), null });
    [Test] public Task String() => AssertSame(new[] { null, "", "a", "a,b", "a\"b", "\"", "\r\n", "x\ny", "∞" });

    [Test]
    public Task DateTime() => AssertSame(new System.DateTime?[]
    {
        System.DateTime.MinValue, System.DateTime.MaxValue, new System.DateTime(2021, 3, 4, 5, 6, 7, 890, DateTimeKind.Utc),
        new System.DateTime(2021, 3, 4, 5, 6, 7, DateTimeKind.Local), new System.DateTime(637_500_000_000_123_456), null
    });

    [Test]
    public Task DateTimeOffset() => AssertSame(new System.DateTimeOffset?[]
    {
        System.DateTimeOffset.MinValue, System.DateTimeOffset.MaxValue,
        new System.DateTimeOffset(2020, 11, 13, 10, 20, 30, System.TimeSpan.FromMinutes(-330)), null
    });

    [Test]
    public Task TimeSpan() => AssertSame(new System.TimeSpan?[]
    {
        System.TimeSpan.Zero, System.TimeSpan.MinValue, System.TimeSpan.MaxValue, new System.TimeSpan(-1, -2, -3, -4, -5),
        System.TimeSpan.FromTicks(1), null
    });
}
