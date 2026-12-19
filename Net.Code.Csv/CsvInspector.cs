namespace Net.Code.Csv;

/// <summary>
/// Detects the dialect, column types and anomalies of an unknown CSV input by reading a prefix of it. Detection is
/// rule-based and deterministic: the same input and options always give the same result. Inspection never throws on
/// malformed CSV; it reports what it found.
/// </summary>
public static class CsvInspector
{
    private const int MaxAnomalies = 20;
    private static readonly char[] DelimiterCandidates = [',', ';', '\t', '|'];

    /// <summary>Inspect a file.</summary>
    /// <param name="path">The full or relative path name.</param>
    /// <param name="options">Sampling limits and values to use instead of detecting them.</param>
    public static CsvInspection InspectFile(string path, InspectOptions options = null)
    {
        options ??= InspectOptions.Default;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.SequentialScan);
        return Inspect(InspectionSample.FromStream(stream, options), options);
    }

    /// <summary>
    /// Inspect a stream. A seekable stream is returned to its position; a non-seekable stream is consumed as far as
    /// the sample reaches, so open it again before reading it.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="options">Sampling limits and values to use instead of detecting them.</param>
    public static CsvInspection InspectStream(Stream stream, InspectOptions options = null)
    {
        if (stream == null) throw new ArgumentNullException(nameof(stream));
        options ??= InspectOptions.Default;
        return Inspect(InspectionSample.FromStream(stream, options), options);
    }

    /// <summary>Inspect CSV text.</summary>
    /// <param name="input">The CSV text.</param>
    /// <param name="options">Sampling limits and values to use instead of detecting them.</param>
    public static CsvInspection InspectString(string input, InspectOptions options = null)
    {
        if (input == null) throw new ArgumentNullException(nameof(input));
        options ??= InspectOptions.Default;
        return Inspect(InspectionSample.FromString(input, options), options);
    }

    private static CsvInspection Inspect(InspectionSample sample, InspectOptions options)
    {
        if (options.MaxRows < 1) throw new ArgumentOutOfRangeException(nameof(options), "MaxRows must be at least 1.");
        const char quote = '"';
        var maxRecords = options.MaxRows + 1; // room for a header line

        // Delimiter: the candidate whose lines agree most on a field count above one.
        var (delimiter, delimiterConfidence, parsed, fieldCount) = DetectDelimiter(sample.Text, quote, maxRecords, options.Delimiter);
        var records = parsed.Records;
        var more = parsed.More || sample.Truncated;

        var numbers = ValueAnalysis.DetectNumberFormat(records.SelectMany(r => r.Fields));
        var culture = ValueAnalysis.CreateCulture(numbers.DecimalComma, null);

        var (hasHeaders, headerConfidence) = options.HasHeaders is bool given
            ? (given, Confidence.Given)
            : DetectHeader(records, fieldCount, culture);

        var header = hasHeaders && records.Count > 0 ? records[0] : (SampledRecord?)null;
        var data = records.Skip(hasHeaders ? 1 : 0).ToList();
        if (data.Count > options.MaxRows)
        {
            data.RemoveRange(options.MaxRows, data.Count - options.MaxRows);
            more = true;
        }

        var anomalies = new List<CsvAnomaly>();
        foreach (var record in records.Where(r => r.Fields.Length != fieldCount))
        {
            anomalies.Add(new(CsvAnomalyKind.FieldCount, record.LineNumber, null, null,
                $"{record.Fields.Length} fields, expected {fieldCount}"));
        }

        var strict = SampleParser.Parse(sample.Text, delimiter, quote, maxRecords, stopAtBadQuote: true);
        if (strict.Error is { } error)
        {
            anomalies.Add(new(CsvAnomalyKind.MalformedQuote, error.LineNumber, error.FieldNumber, null,
                "unescaped quote in a quoted field"));
        }

        var columns = new List<CsvColumnProfile>();
        string dateFormat = null;
        for (var c = 0; c < fieldCount; c++)
        {
            var values = data.Select(r => (r.LineNumber, Value: c < r.Fields.Length ? r.Fields[c] : "")).ToList();
            var nonEmpty = values.Where(v => !string.IsNullOrEmpty(v.Value)).ToList();
            var type = ValueAnalysis.InferType(nonEmpty.Select(v => v.Value).ToList(), culture);

            var nonFitting = 0;
            long? firstNonFitting = null;
            if (type.Type != typeof(string))
            {
                foreach (var (line, value) in nonEmpty.Where(v => !type.Fits(v.Value)))
                {
                    nonFitting++;
                    firstNonFitting ??= line;
                    anomalies.Add(new(CsvAnomalyKind.TypeMismatch, line, c, value, $"'{value}' is not {type.Type.Name}"));
                }
            }

            if (type.Date is { } date && !date.Format.StartsWith("yyyy", StringComparison.Ordinal))
            {
                dateFormat ??= date.Format;
            }

            var name = header is { } h && c < h.Fields.Length && !string.IsNullOrWhiteSpace(h.Fields[c]) ? h.Fields[c] : $"Column{c}";
            columns.Add(new CsvColumnProfile
            {
                Index = c,
                Name = name,
                Type = type.Type,
                Format = type.Date?.Format,
                FormatConfidence = type.Date?.Confidence ?? Confidence.High,
                FormatAlternatives = type.Date?.Alternatives ?? [],
                EmptyCount = values.Count - nonEmpty.Count,
                NonFittingCount = nonFitting,
                FirstNonFittingLine = firstNonFitting,
                Examples = nonEmpty.Select(v => v.Value).Distinct().Take(3).ToList(),
            });
        }

        var ordered = anomalies.OrderBy(a => a.LineNumber).ThenBy(a => a.ColumnIndex ?? -1).ToList();
        var needsCulture = numbers.DecimalComma || dateFormat != null;

        long? estimatedRows = null;
        if (more && sample.TotalBytes is long total && sample.Encoding != null && data.Count > 0)
        {
            var sampledBytes = sample.Encoding.GetByteCount(sample.Text);
            if (sampledBytes > 0) estimatedRows = (long)Math.Round(total * (double)data.Count / sampledBytes);
        }

        return new CsvInspection
        {
            Dialect = new CsvDialect(
                Delimiter: delimiter,
                Quote: quote,
                HasHeaders: hasHeaders,
                Encoding: sample.Encoding,
                Culture: needsCulture ? ValueAnalysis.CreateCulture(numbers.DecimalComma, dateFormat) : null),
            EncodingConfidence = sample.EncodingConfidence,
            DelimiterConfidence = delimiterConfidence,
            HeaderConfidence = headerConfidence,
            NumberFormatConfidence = numbers.Confidence,
            AmbiguousNumbers = numbers.Ambiguous,
            Columns = columns,
            Anomalies = ordered.Take(MaxAnomalies).ToList(),
            AnomalyCount = ordered.Count,
            RowsSampled = data.Count,
            ReachedEnd = !more,
            EstimatedRows = estimatedRows,
        };
    }

    private static (char delimiter, Confidence confidence, ParsedSample parsed, int fieldCount) DetectDelimiter(
        string text, char quote, int maxRecords, char? given)
    {
        if (given is char fixedDelimiter)
        {
            var parsed = SampleParser.Parse(text, fixedDelimiter, quote, maxRecords, stopAtBadQuote: false);
            return (fixedDelimiter, Confidence.Given, parsed, FieldCountMode(parsed.Records).mode);
        }

        var scored = new List<(char delimiter, ParsedSample parsed, int mode, double share, int typed, int digitSplits)>();
        ParsedSample fallback = null;
        foreach (var candidate in DelimiterCandidates)
        {
            var parsed = SampleParser.Parse(text, candidate, quote, maxRecords, stopAtBadQuote: false);
            fallback ??= parsed;
            var (mode, share) = FieldCountMode(parsed.Records);
            if (mode <= 1) continue;
            var typed = parsed.Records.Sum(r => r.Fields.Count(ValueAnalysis.LooksTyped));
            scored.Add((candidate, parsed, mode, share, typed, CountDigitSplits(text, candidate)));
        }

        if (scored.Count == 0)
        {
            return (DelimiterCandidates[0], Confidence.Low, fallback, FieldCountMode(fallback.Records).mode);
        }

        // Most consistent field count first. On a tie (Jan;1.234,56 splits into two fields on ',' as well as on ';'),
        // prefer the delimiter that yields more number- or date-like fields, then the one that splits fewer numbers
        // (a delimiter between two digits is more likely a decimal or group separator), then more fields.
        var ranked = scored
            .OrderByDescending(s => s.share)
            .ThenByDescending(s => s.typed)
            .ThenBy(s => s.digitSplits)
            .ThenByDescending(s => s.mode)
            .ToList();
        var winner = ranked[0];
        var confidence = winner.share >= 1.0 ? Confidence.High : winner.share >= 0.95 ? Confidence.Medium : Confidence.Low;
        if (confidence == Confidence.High && ranked.Count > 1 && ranked[1].share == winner.share)
        {
            confidence = Confidence.Medium; // decided by a tie-breaker, not by the field counts
        }
        return (winner.delimiter, confidence, winner.parsed, winner.mode);
    }

    private static int CountDigitSplits(string text, char delimiter)
    {
        var count = 0;
        for (var i = 1; i < text.Length - 1; i++)
        {
            if (text[i] == delimiter && char.IsDigit(text[i - 1]) && char.IsDigit(text[i + 1])) count++;
        }
        return count;
    }

    /// <summary>The most common field count (the larger on a tie) and the share of lines that have it.</summary>
    private static (int mode, double share) FieldCountMode(List<SampledRecord> records)
    {
        if (records.Count == 0) return (0, 0);
        var group = records
            .GroupBy(r => r.Fields.Length)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Key)
            .First();
        return (group.Key, (double)group.Count() / records.Count);
    }

    private static (bool hasHeaders, Confidence confidence) DetectHeader(List<SampledRecord> records, int fieldCount, CultureInfo culture)
    {
        if (records.Count < 2) return (false, Confidence.Low);

        var first = records[0].Fields;
        var data = records.Skip(1).ToList();
        string FirstValue(int c) => c < first.Length ? first[c] : "";
        List<string> Column(int c) => data.Select(r => c < r.Fields.Length ? r.Fields[c] : "").Where(v => !string.IsNullOrEmpty(v)).ToList();

        var anyTyped = false;
        for (var c = 0; c < fieldCount; c++)
        {
            var type = ValueAnalysis.InferType(Column(c), culture);
            if (type.Type == typeof(string)) continue;
            anyTyped = true;
            var value = FirstValue(c);
            if (!string.IsNullOrEmpty(value) && !type.Fits(value)) return (true, Confidence.High);
        }
        if (anyTyped) return (false, Confidence.High);

        // All text: a header has distinct values that do not occur again below it.
        var firstValues = Enumerable.Range(0, fieldCount).Select(FirstValue).ToList();
        if (firstValues.Any(string.IsNullOrEmpty) || firstValues.Distinct().Count() != firstValues.Count) return (false, Confidence.Medium);
        for (var c = 0; c < fieldCount; c++)
        {
            if (Column(c).Contains(firstValues[c])) return (false, Confidence.Medium);
        }
        return (true, Confidence.Medium);
    }
}
