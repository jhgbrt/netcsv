namespace Net.Code.Csv.Impl;

/// <summary>
/// Writes the plain-text report of an inspection: the dialect with confidences, one line per column, and the first
/// anomalies. Meant to be short enough to read at a glance and to paste into a conversation.
/// </summary>
internal static class InspectionReport
{
    private const int MaxAnomalyLines = 10;
    private const int MaxValueLength = 30;

    public static string Write(CsvInspection inspection)
    {
        var sb = new StringBuilder();
        void Line(string label, string text) => sb.Append(label.PadRight(11)).Append(text).Append('\n');

        var rows = inspection.ReachedEnd
            ? $"{inspection.RowsSampled} read, end of input reached"
            : $"{inspection.RowsSampled} sampled, input continues"
              + (inspection.EstimatedRows is long estimate ? $" (about {estimate} in total)" : "");
        Line("rows", rows);

        var dialect = inspection.Dialect;
        Line("encoding", dialect.Encoding == null ? "n/a (text input)" : $"{dialect.Encoding.WebName} ({Show(inspection.EncodingConfidence)})");
        Line("delimiter", $"{Show(dialect.Delimiter)} ({Show(inspection.DelimiterConfidence)})");
        Line("header", $"{(dialect.HasHeaders ? "yes" : "no")} ({Show(inspection.HeaderConfidence)})");

        var numbers = $"decimal '{inspection.DecimalSeparator}' group '{inspection.GroupSeparator}' ({Show(inspection.NumberFormatConfidence)}";
        numbers += inspection.AmbiguousNumbers.Count > 0
            ? $": ambiguous {string.Join(", ", inspection.AmbiguousNumbers.Select(Shorten))})"
            : ")";
        Line("numbers", numbers);

        Line("columns", inspection.Columns.Count.ToString(CultureInfo.InvariantCulture));
        var width = Math.Min(MaxValueLength, inspection.Columns.Select(c => c.Name.Length).DefaultIfEmpty(0).Max());
        foreach (var column in inspection.Columns)
        {
            sb.Append("  ").Append(Shorten(column.Name).PadRight(width)).Append("  ").Append(DescribeType(column));
            if (column.EmptyCount > 0) sb.Append($", {column.EmptyCount} empty");
            if (column.NonFittingCount > 0) sb.Append($", {column.NonFittingCount} not {column.Type.Name}");
            if (column.Examples.Count > 0) sb.Append("; e.g. ").Append(string.Join(" | ", column.Examples.Select(Shorten)));
            sb.Append('\n');
        }

        if (inspection.AnomalyCount == 0)
        {
            Line("anomalies", "none");
        }
        else
        {
            Line("anomalies", inspection.AnomalyCount.ToString(CultureInfo.InvariantCulture));
            foreach (var anomaly in inspection.Anomalies.Take(MaxAnomalyLines))
            {
                sb.Append($"  line {anomaly.LineNumber}");
                if (anomaly.ColumnIndex is int c && anomaly.Kind == CsvAnomalyKind.TypeMismatch && c < inspection.Columns.Count)
                {
                    sb.Append($", {Shorten(inspection.Columns[c].Name)}");
                }
                sb.Append(": ").Append(anomaly.Kind == CsvAnomalyKind.TypeMismatch
                    ? $"'{Shorten(anomaly.Value)}' is not {inspection.Columns[anomaly.ColumnIndex.Value].Type.Name}"
                    : anomaly.Message).Append('\n');
            }
            var notShown = inspection.AnomalyCount - Math.Min(MaxAnomalyLines, inspection.Anomalies.Count);
            if (notShown > 0) sb.Append($"  ... and {notShown} more\n");
        }

        return sb.ToString();
    }

    private static string DescribeType(CsvColumnProfile column)
    {
        var text = column.Type.Name;
        if (column.Format != null)
        {
            text += " " + column.Format;
            if (column.FormatConfidence != Confidence.High)
            {
                text += $" ({Show(column.FormatConfidence)}";
                text += column.FormatAlternatives.Count > 0 ? $": or {string.Join(", ", column.FormatAlternatives)})" : ")";
            }
        }
        return text;
    }

    private static string Show(Confidence confidence) => confidence.ToString().ToLowerInvariant();

    private static string Show(char delimiter) => delimiter switch
    {
        '\t' => "tab",
        ' ' => "space",
        _ => $"'{delimiter}'"
    };

    private static string Shorten(string value)
    {
        value = value.Replace("\r", "\\r").Replace("\n", "\\n");
        return value.Length <= MaxValueLength ? value : value.Substring(0, MaxValueLength - 3) + "...";
    }
}
