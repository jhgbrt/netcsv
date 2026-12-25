using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// The converter reads yyyy-MM-dd and hh:mm:ss itself, because the general parsers of .NET are slow. The result, or the
/// type of the exception, must be what those parsers give, in every culture (some have a calendar of their own).
/// </summary>
public class DateTimeShortcutTests
{
    private static readonly string[] Dates =
    [
        "1987-06-05", "2024-02-29", "2023-02-29", "2100-02-29", "0001-01-01", "0000-01-01", "9999-12-31", "2024-13-01",
        "2024-00-10", "2024-01-00", "2024-01-32", "2024-04-31", "2024-1-05", "2024/01/05", "2024-01-0x", "20x4-01-05",
        " 2024-01-05", "2024-01-05 ", "2024-01-05T10:11:12", "05-06-1987",
    ];

    private static readonly string[] Times =
    [
        "00:00:00", "03:25:45", "23:59:59", "24:00:00", "23:60:00", "23:59:60", "99:99:99", "3:25:45", "03:25", "0x:25:45",
        "03-25-45", " 03:25:45", "-03:25:45", "03:25:45.5", "1.03:25:45",
    ];

    [Test]
    public async Task ToDateTime_EveryCulture_MatchesDateTimeParse()
    {
        var differences = new List<string>();
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.AllCultures))
        {
            var converter = new Converter(culture);
            foreach (var text in Dates)
            {
                var expected = Describe(() => DateTime.Parse(text, culture));
                var actual = Describe(() => converter.ToDateTime(text));
                if (actual != expected)
                {
                    differences.Add($"{culture.Name} '{text}': {actual} instead of {expected}");
                }
            }
        }

        await Assert.That(differences).IsEmpty();
    }

    [Test]
    public async Task ToTimeSpan_EveryCulture_MatchesTimeSpanParse()
    {
        var differences = new List<string>();
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.AllCultures))
        {
            var converter = new Converter(culture);
            foreach (var text in Times)
            {
                var expected = Describe(() => TimeSpan.Parse(text, culture).Ticks);
                foreach (var actual in new[] { Describe(() => converter.ToTimeSpan(text).Ticks), Describe(() => converter.ToTimeSpan(text, null).Ticks) })
                {
                    if (actual != expected)
                    {
                        differences.Add($"{culture.Name} '{text}': {actual} instead of {expected}");
                    }
                }
            }
        }

        await Assert.That(differences).IsEmpty();
    }

    private static string Describe(Func<DateTime> parse) => Describe(() => (object)(parse() is var d ? $"{d.Ticks} {d.Kind}" : null));

    private static string Describe(Func<long> parse) => Describe(() => (object)parse());

    private static string Describe(Func<object> parse)
    {
        try
        {
            return parse().ToString();
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            return e.GetType().Name;
        }
    }
}
