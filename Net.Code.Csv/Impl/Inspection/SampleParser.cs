namespace Net.Code.Csv.Impl;

/// <summary>A sampled line: its number and the fields it really has (no padding).</summary>
internal readonly record struct SampledRecord(int LineNumber, string[] Fields);

/// <summary>The lines parsed from a sample with one delimiter.</summary>
internal sealed class ParsedSample
{
    public List<SampledRecord> Records { get; } = [];

    /// <summary>Whether the sample has more lines than were parsed.</summary>
    public bool More { get; set; }

    /// <summary>The error that stopped parsing, if any (only when quote errors throw).</summary>
    public MalformedCsvException Error { get; set; }
}

/// <summary>
/// Parses sampled text with the library's own parser, so that inspection follows exactly the quoting rules that
/// reading uses. Never throws on malformed input.
/// </summary>
internal static class SampleParser
{
    public static ParsedSample Parse(string text, char delimiter, char? quote, int maxRecords, bool stopAtBadQuote)
    {
        var layout = new CsvLayout(quote, delimiter, '"', '#', false);
        var behaviour = new CsvBehaviour(
            ValueTrimmingOptions.UnquotedOnly,
            MissingFieldAction.ReplaceByNull,
            EmptyLineAction.Skip,
            stopAtBadQuote ? QuotesInsideQuotedFieldAction.ThrowException : QuotesInsideQuotedFieldAction.Ignore);
        var machine = new CsvStateMachine(new StringReader(text), layout, behaviour);

        var result = new ParsedSample();
        using var lines = (CsvStateMachine.LineEnumerator)machine.Lines().GetEnumerator();
        try
        {
            while (result.Records.Count < maxRecords && lines.MoveNext())
            {
                var line = lines.Current;
                // Short lines are padded with null fields; parsed fields are never null, so the padding is the null tail.
                var count = line.Length;
                while (count > 0 && line.GetField(count - 1).IsNull)
                {
                    count--;
                }
                var fields = new string[count];
                for (var i = 0; i < count; i++)
                {
                    fields[i] = line.GetString(i);
                }
                result.Records.Add(new SampledRecord(lines.LineNumber, fields));
            }
            if (result.Records.Count == maxRecords)
            {
                result.More = lines.MoveNext();
            }
        }
        catch (MalformedCsvException e) when (stopAtBadQuote)
        {
            result.Error = e;
        }
        return result;
    }
}
