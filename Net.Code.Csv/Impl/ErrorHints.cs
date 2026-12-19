using System.Text.RegularExpressions;

namespace Net.Code.Csv.Impl;

/// <summary>
/// Fixed rules that guess why a field did not convert. Each rule looks only at the failing value, the target type,
/// the format and the culture, and returns a hint or null. They run only after a conversion has failed. A rule matches
/// a narrow pattern: no hint is better than a wrong one.
/// </summary>
internal static class ErrorHints
{
    /// <summary>The delimiters the wrong-delimiter rule tries, in this order.</summary>
    private static readonly char[] CandidateDelimiters = [';', '\t', '|', ','];

    /// <summary>The groupings the digit-grouping rule tries, with a culture to suggest for each.</summary>
    private static readonly (int[] Sizes, string Example)[] OtherGroupings =
    [
        ([3], "CultureInfo.InvariantCulture"),
        ([3, 2], "new CultureInfo(\"hi-IN\")"),
    ];

    private static readonly Regex DecimalCommaGrouped = new(@"^-?\d{1,3}(\.\d{3})*,\d+$", RegexOptions.CultureInvariant);
    private static readonly Regex DecimalCommaPlain = new(@"^-?\d+,\d+$", RegexOptions.CultureInvariant);
    private static readonly Regex NumericDate = new(@"^(\d{1,2})([/.\-])(\d{1,2})\2(\d{4})$", RegexOptions.CultureInvariant);

    private static readonly (string @true, string @false)[] BooleanWords =
    [
        ("yes", "no"), ("y", "n"), ("ja", "nee"), ("oui", "non"), ("1", "0"),
    ];

    /// <summary>
    /// Returns the hint of the first rule that matches, or null.
    /// </summary>
    /// <param name="rawValue">The text that failed to convert.</param>
    /// <param name="targetType">The type it was converted to.</param>
    /// <param name="format">The format used, or null.</param>
    /// <param name="culture">The culture used, or null when unknown (rules that need it are skipped).</param>
    /// <param name="delimiter">The configured delimiter, or null when unknown.</param>
    /// <param name="converts">Whether a piece of text converts to the target type with the same conversion; null skips the wrong-delimiter rule.</param>
    public static string For(string rawValue, Type targetType, string format, CultureInfo culture, char? delimiter, Func<string, bool> converts)
    {
        if (rawValue is null || targetType is null || targetType == typeof(string))
        {
            return null;
        }

        return DigitGrouping(rawValue, targetType, culture)
            ?? DecimalComma(rawValue, targetType, culture)
            ?? DayFirstDate(rawValue, targetType, format, culture)
            ?? BooleanWord(rawValue, targetType, format)
            ?? WrongDelimiter(rawValue, targetType, delimiter, converts);
    }

    /// <summary>
    /// A number grouped in threes read with a culture that groups 3 then 2 (as in India), or the reverse. Only for a
    /// culture that groups with ',' and has a decimal point, and only when the value is a number in the other grouping.
    /// </summary>
    internal static string DigitGrouping(string rawValue, Type targetType, CultureInfo culture)
    {
        if (targetType != typeof(decimal) && targetType != typeof(double) && targetType != typeof(float))
        {
            return null;
        }
        if (culture is null || rawValue.IndexOf(',') < 0)
        {
            return null;
        }
        var format = culture.NumberFormat;
        if (format.NumberGroupSeparator != "," || format.NumberDecimalSeparator != ".")
        {
            return null;
        }

        var sizes = format.NumberGroupSizes;
        if (NumberGroups.IsValid(rawValue.AsSpan(), format, sizes))
        {
            // The grouping is the culture's own: the conversion failed for another reason.
            return null;
        }

        foreach (var (other, example) in OtherGroupings)
        {
            if (other.SequenceEqual(sizes) || !IsNumberGroupedAs(rawValue, format, other))
            {
                continue;
            }
            return $"The value has {NumberGroups.Describe(other)}, but {CultureDisplayName(culture)} uses {NumberGroups.Describe(sizes)}; "
                + $"read it with a culture that uses {NumberGroups.Describe(other)}, such as cultureInfo: {example}.";
        }
        return null;
    }

    private static bool IsNumberGroupedAs(string rawValue, NumberFormatInfo format, int[] sizes)
    {
        var other = (NumberFormatInfo)format.Clone();
        other.NumberGroupSizes = sizes;
        return NumberGroups.IsValid(rawValue.AsSpan(), other, sizes)
            && double.TryParse(rawValue, NumberStyles.Float | NumberStyles.AllowThousands, other, out _);
    }

    /// <summary>A number with a decimal comma, read with a culture whose decimal separator is a point.</summary>
    internal static string DecimalComma(string rawValue, Type targetType, CultureInfo culture)
    {
        if (targetType != typeof(decimal) && targetType != typeof(double) && targetType != typeof(float))
        {
            return null;
        }
        if (culture is null || culture.NumberFormat.NumberDecimalSeparator != ".")
        {
            return null;
        }
        if (!DecimalCommaGrouped.IsMatch(rawValue) && !DecimalCommaPlain.IsMatch(rawValue))
        {
            return null;
        }

        return $"The value looks like it uses ',' as decimal separator, but {CultureDisplayName(culture)} uses '.'; "
            + "read it with a culture that uses ',', such as cultureInfo: new CultureInfo(\"nl-BE\").";
    }

    /// <summary>A day-first date (day greater than 12) read with a month-first format or culture.</summary>
    internal static string DayFirstDate(string rawValue, Type targetType, string format, CultureInfo culture)
    {
        if (targetType != typeof(DateTime))
        {
            return null;
        }

        var match = NumericDate.Match(rawValue);
        if (!match.Success)
        {
            return null;
        }

        var first = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var second = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        if (first <= 12 || first > 31 || second < 1 || second > 12)
        {
            return null;
        }

        var pattern = string.IsNullOrEmpty(format) ? culture?.DateTimeFormat.ShortDatePattern : format;
        if (!IsMonthFirst(pattern))
        {
            return null;
        }

        var separator = match.Groups[2].Value;
        var dayFirst = $"dd{separator}MM{separator}yyyy";
        return $"The value looks day-first; read it with the format \"{dayFirst}\", for example [CsvFormat(\"{dayFirst}\")].";
    }

    /// <summary>A yes/no-like word read as Boolean without a format.</summary>
    internal static string BooleanWord(string rawValue, Type targetType, string format)
    {
        if (targetType != typeof(bool) || !string.IsNullOrEmpty(format))
        {
            return null;
        }

        foreach (var (@true, @false) in BooleanWords)
        {
            if (string.Equals(rawValue, @true, StringComparison.OrdinalIgnoreCase)
                || string.Equals(rawValue, @false, StringComparison.OrdinalIgnoreCase))
            {
                var pair = $"{InCaseOf(rawValue, @true)}|{InCaseOf(rawValue, @false)}";
                return $"Boolean fields are read as 'true' or 'false'; for this value use [CsvFormat(\"{pair}\")].";
            }
        }

        return null;
    }

    /// <summary>
    /// A value that holds several values separated by another common delimiter: the file probably uses that
    /// delimiter. Matches only when every part converts to the target type (or is empty).
    /// </summary>
    internal static string WrongDelimiter(string rawValue, Type targetType, char? delimiter, Func<string, bool> converts)
    {
        if (converts is null || targetType == typeof(string))
        {
            return null;
        }

        foreach (var candidate in CandidateDelimiters)
        {
            if (candidate == delimiter || rawValue.IndexOf(candidate) < 0)
            {
                continue;
            }

            var parts = rawValue.Split(candidate);
            var nonEmpty = 0;
            var allConvert = true;
            foreach (var part in parts)
            {
                if (part.Length == 0)
                {
                    continue;
                }
                nonEmpty++;
                if (!Converts(converts, part))
                {
                    allConvert = false;
                    break;
                }
            }

            if (allConvert && nonEmpty > 0)
            {
                var configured = delimiter is { } d ? $", not {Display(d)}" : string.Empty;
                return $"The value splits on {Display(candidate)} into values that each convert to {targetType.Name}; "
                    + $"the file probably uses {Display(candidate)} as delimiter{configured}.";
            }
        }

        return null;
    }

    private static bool Converts(Func<string, bool> converts, string part)
    {
        try
        {
            return converts(part);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool IsMonthFirst(string pattern)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            return false;
        }
        // Month-first: the month comes before both the day and the year (MM/dd/yyyy, M-d-yyyy; not yyyy-MM-dd).
        var first = pattern.IndexOfAny(['M', 'd', 'y']);
        return first >= 0 && pattern[first] == 'M' && pattern.IndexOf('d') > first;
    }

    private static string InCaseOf(string sample, string word)
    {
        var letters = sample.Where(char.IsLetter).ToArray();
        if (letters.Length == 0)
        {
            return word;
        }
        if (letters.All(char.IsUpper))
        {
            return word.ToUpperInvariant();
        }
        if (char.IsUpper(letters[0]))
        {
            return char.ToUpperInvariant(word[0]) + word.Substring(1);
        }
        return word;
    }

    private static string Display(char c) => c == '\t' ? "tab" : $"'{c}'";

    private static string CultureDisplayName(CultureInfo culture)
        => culture.Name.Length == 0 ? "the invariant culture" : $"culture '{culture.Name}'";
}
