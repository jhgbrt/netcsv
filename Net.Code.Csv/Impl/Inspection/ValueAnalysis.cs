using System.Text.RegularExpressions;

namespace Net.Code.Csv.Impl;

/// <summary>The separators found in numeric values.</summary>
internal sealed record NumberFormatEvidence(bool DecimalComma, Confidence Confidence, IReadOnlyList<string> Ambiguous);

/// <summary>The date format found in a column, if any.</summary>
internal sealed record DateFormatEvidence(string Format, Confidence Confidence, IReadOnlyList<string> Alternatives);

/// <summary>The type inferred for a column and a test for whether a value fits it.</summary>
internal sealed record ColumnType(Type Type, DateFormatEvidence Date, Func<string, bool> Fits);

/// <summary>
/// Rules for separators, date formats and column types. Parsing uses the same number styles as <see cref="Converter"/>,
/// so a value that fits a type here also converts when the file is read.
/// </summary>
internal static class ValueAnalysis
{
    private static readonly Regex CommaDecimalGrouped = new(@"^[+-]?\d{1,3}(\.\d{3})+,\d+$", RegexOptions.CultureInvariant);
    private static readonly Regex CommaDecimal = new(@"^[+-]?\d+,(\d{1,2}|\d{4,})$", RegexOptions.CultureInvariant);
    private static readonly Regex DotGroupsOnly = new(@"^[+-]?\d{1,3}(\.\d{3}){2,}$", RegexOptions.CultureInvariant);
    private static readonly Regex DotDecimalGrouped = new(@"^[+-]?\d{1,3}(,\d{3})+\.\d+$", RegexOptions.CultureInvariant);
    private static readonly Regex DotDecimal = new(@"^[+-]?\d+\.(\d{1,2}|\d{4,})$", RegexOptions.CultureInvariant);
    private static readonly Regex CommaGroupsOnly = new(@"^[+-]?\d{1,3}(,\d{3}){2,}$", RegexOptions.CultureInvariant);
    private static readonly Regex EitherReading = new(@"^[+-]?\d{1,3}[.,]\d{3}$", RegexOptions.CultureInvariant);

    private static readonly Regex IsoDate = new(@"^\d{4}-\d{2}-\d{2}(?<t>(?<ts>[T ])\d{2}:\d{2}(?<s>:\d{2})?)?$", RegexOptions.CultureInvariant);
    private static readonly Regex DayMonthYear = new(@"^(?<a>\d{1,2})(?<sep>[/.\-])(?<b>\d{1,2})\k<sep>\d{4}(?<t> \d{2}:\d{2}(?<s>:\d{2})?)?$", RegexOptions.CultureInvariant);

    public static NumberFormatEvidence DetectNumberFormat(IEnumerable<string> values)
    {
        int comma = 0, dot = 0;
        var ambiguous = new List<string>();
        foreach (var value in values)
        {
            if (string.IsNullOrEmpty(value) || !char.IsDigit(value[value.Length - 1])) continue;
            if (CommaDecimalGrouped.IsMatch(value) || CommaDecimal.IsMatch(value) || DotGroupsOnly.IsMatch(value)) comma++;
            else if (DotDecimalGrouped.IsMatch(value) || DotDecimal.IsMatch(value) || CommaGroupsOnly.IsMatch(value)) dot++;
            else if (EitherReading.IsMatch(value) && ambiguous.Count < 3 && !ambiguous.Contains(value)) ambiguous.Add(value);
        }

        return (comma, dot) switch
        {
            ( > 0, 0) => new(true, Confidence.High, []),
            (0, > 0) => new(false, Confidence.High, []),
            ( > 0, > 0) => new(false, Confidence.Low, []),
            _ when ambiguous.Count > 0 => new(false, Confidence.Low, ambiguous),
            _ => new(false, Confidence.High, [])
        };
    }

    /// <summary>
    /// The invariant culture with the detected separators and, for a day-first or month-first date format, a matching
    /// short date pattern and date separator, so that <c>DateTime.Parse</c> reads such dates the right way round.
    /// </summary>
    public static CultureInfo CreateCulture(bool decimalComma, string dateFormat)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        var (dec, group) = decimalComma ? (",", ".") : (".", ",");
        var numbers = culture.NumberFormat;
        numbers.NumberDecimalSeparator = numbers.CurrencyDecimalSeparator = numbers.PercentDecimalSeparator = dec;
        numbers.NumberGroupSeparator = numbers.CurrencyGroupSeparator = numbers.PercentGroupSeparator = group;
        var datePart = dateFormat?.Split(' ')[0];
        var separator = datePart?.FirstOrDefault(ch => ch is '/' or '.' or '-');
        if (datePart != null && separator is char sep and not '\0' && !datePart.StartsWith("yyyy", StringComparison.Ordinal))
        {
            culture.DateTimeFormat.DateSeparator = sep.ToString();
            culture.DateTimeFormat.ShortDatePattern = datePart.Replace(sep, '/');
        }
        return culture;
    }

    public static ColumnType InferType(IReadOnlyList<string> nonEmpty, CultureInfo culture)
    {
        var n = nonEmpty.Count;
        if (n == 0) return new(typeof(string), null, _ => true);
        var threshold = (int)Math.Ceiling(n * 0.95);

        Func<string, bool> isBool = v => bool.TryParse(v, out _);
        if (nonEmpty.Count(isBool) >= threshold) return new(typeof(bool), null, isBool);

        // Narrowest numeric type among those that fit the most values. A value must also have the shape of a number
        // in this culture: group separators only between groups of three digits, and no leading zero (codes such as
        // 0123 lose it when read as numbers). NumberStyles alone would accept 12,00 as 1200 in the invariant culture.
        var integer = new Regex(@"^[+-]?(0|[1-9]\d*)$", RegexOptions.CultureInvariant);
        var dec = Regex.Escape(culture.NumberFormat.NumberDecimalSeparator);
        var grp = Regex.Escape(culture.NumberFormat.NumberGroupSeparator);
        var number = new Regex($@"^[+-]?(0|[1-9]\d*|[1-9]\d{{0,2}}({grp}\d{{3}})+)({dec}\d+)?$", RegexOptions.CultureInvariant);
        var floating = new Regex($@"^[+-]?(0|[1-9]\d*|[1-9]\d{{0,2}}({grp}\d{{3}})+)({dec}\d+)?([eE][+-]?\d+)?$", RegexOptions.CultureInvariant);
        (Type type, Func<string, bool> fits)[] numeric =
        [
            (typeof(int), v => integer.IsMatch(v) && int.TryParse(v, NumberStyles.Integer, culture, out _)),
            (typeof(long), v => integer.IsMatch(v) && long.TryParse(v, NumberStyles.Integer, culture, out _)),
            (typeof(decimal), v => number.IsMatch(v) && decimal.TryParse(v, NumberStyles.Number, culture, out _)),
            (typeof(double), v => floating.IsMatch(v) && double.TryParse(v, NumberStyles.Float | NumberStyles.AllowThousands, culture, out _)),
        ];
        var fitCounts = numeric.Select(t => nonEmpty.Count(t.fits)).ToArray();
        var best = fitCounts.Max();
        if (best >= threshold)
        {
            var chosen = numeric[Array.IndexOf(fitCounts, best)];
            return new(chosen.type, null, chosen.fits);
        }

        var date = DetectDateFormat(nonEmpty);
        if (date != null)
        {
            Func<string, bool> isDate = v => DateTime.TryParseExact(v, date.Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
            if (nonEmpty.Count(isDate) >= threshold) return new(typeof(DateTime), date, isDate);
        }

        Func<string, bool> isGuid = v => Guid.TryParse(v, out _);
        if (nonEmpty.Count(isGuid) >= threshold) return new(typeof(Guid), null, isGuid);

        return new(typeof(string), null, _ => true);
    }

    private sealed class DateShape(string key)
    {
        public string Key { get; } = key;
        public int Count { get; set; }
        public int DayFirst { get; set; }
        public int MonthFirst { get; set; }
        public bool SingleDigit { get; set; }
        public bool Iso { get; set; }
        public char Separator { get; set; }
        public string Time { get; set; } = "";
    }

    private static readonly Regex NumberLike = new(@"^[+-]?\d+([.,]\d+)*$", RegexOptions.CultureInvariant);

    /// <summary>Whether a field looks like a number or a date in any of the supported conventions.</summary>
    public static bool LooksTyped(string value)
        => !string.IsNullOrEmpty(value) && (NumberLike.IsMatch(value) || IsoDate.IsMatch(value) || DayMonthYear.IsMatch(value));

    public static DateFormatEvidence DetectDateFormat(IReadOnlyList<string> nonEmpty)
    {
        var shapes = new List<DateShape>();
        foreach (var value in nonEmpty)
        {
            var iso = IsoDate.Match(value);
            if (iso.Success)
            {
                var time = iso.Groups["t"].Success
                    ? (iso.Groups["ts"].Value == "T" ? "'T'HH:mm" : " HH:mm") + (iso.Groups["s"].Success ? ":ss" : "")
                    : "";
                Get(shapes, "iso" + time, s => { s.Iso = true; s.Time = time; }).Count++;
                continue;
            }

            var dmy = DayMonthYear.Match(value);
            if (!dmy.Success) continue;
            var a = int.Parse(dmy.Groups["a"].Value, CultureInfo.InvariantCulture);
            var b = int.Parse(dmy.Groups["b"].Value, CultureInfo.InvariantCulture);
            var sep = dmy.Groups["sep"].Value[0];
            var t = dmy.Groups["t"].Success ? " HH:mm" + (dmy.Groups["s"].Success ? ":ss" : "") : "";
            var shape = Get(shapes, $"dmy{sep}{t}", s => { s.Separator = sep; s.Time = t; });
            shape.Count++;
            if (a > 12 && b <= 12) shape.DayFirst++;
            if (b > 12 && a <= 12) shape.MonthFirst++;
            if (dmy.Groups["a"].Length == 1 || dmy.Groups["b"].Length == 1) shape.SingleDigit = true;
        }

        if (shapes.Count == 0) return null;
        var best = shapes.OrderByDescending(s => s.Count).First();
        if (best.Iso) return new("yyyy-MM-dd" + best.Time, Confidence.High, []);

        var (d, m) = best.SingleDigit ? ("d", "M") : ("dd", "MM");
        var dayFirst = $"{d}{best.Separator}{m}{best.Separator}yyyy{best.Time}";
        var monthFirst = $"{m}{best.Separator}{d}{best.Separator}yyyy{best.Time}";
        return (best.DayFirst, best.MonthFirst) switch
        {
            ( > 0, 0) => new(dayFirst, Confidence.High, []),
            (0, > 0) => new(monthFirst, Confidence.High, []),
            var (df, mf) when mf > df => new(monthFirst, Confidence.Low, [dayFirst]),
            ( > 0, > 0) => new(dayFirst, Confidence.Low, [monthFirst]),
            _ => new(dayFirst, Confidence.Low, [monthFirst]),
        };
    }

    private static DateShape Get(List<DateShape> shapes, string key, Action<DateShape> init)
    {
        var shape = shapes.FirstOrDefault(s => s.Key == key);
        if (shape == null)
        {
            shape = new DateShape(key);
            init(shape);
            shapes.Add(shape);
        }
        return shape;
    }
}
