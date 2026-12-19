namespace Net.Code.Csv.Impl;

/// <summary>
/// Writes the plain-text form of a <see cref="CsvReadReport"/>: the counts, one line per rejection group and one line
/// per column. Values are written in the invariant culture, so the text does not depend on the machine.
/// </summary>
internal static class ReadReportWriter
{
    private const int MaxValueLength = 40;

    public static string Write(CsvReadReport report)
    {
        var sb = new StringBuilder();
        sb.Append(Invariant($"rows read {report.RowsRead}, rejected {report.RowsRejected}, "))
          .Append(report.Completed ? "end of input reached" : "stopped before the end of input")
          .Append('\n');

        if (report.Rejections.Count > 0)
        {
            sb.Append("rejections\n");
            foreach (var rejection in report.Rejections)
            {
                sb.Append("  ").Append(Describe(rejection.Reason));
                if (rejection.ColumnName is not null)
                {
                    sb.Append(", column '").Append(Shorten(rejection.ColumnName)).Append('\'');
                }
                sb.Append(Invariant($": {rejection.Count} {(rejection.Count == 1 ? "row" : "rows")}, "))
                  .Append(rejection.Lines.Count == 1 ? "line " : "lines ")
                  .Append(string.Join(", ", rejection.Lines.Select(l => l.ToString(CultureInfo.InvariantCulture))));
                if (rejection.Count > rejection.Lines.Count)
                {
                    sb.Append(", ...");
                }
                sb.Append(", value '").Append(Shorten(rejection.RawValue)).Append('\'');
                if (rejection.Hint is not null)
                {
                    sb.Append("; ").Append(rejection.Hint);
                }
                sb.Append('\n');
            }
        }

        if (report.Columns.Count > 0)
        {
            sb.Append("columns\n");
            var several = report.ResultSetCount > 1;
            foreach (var group in report.Columns.GroupBy(c => c.ResultSet))
            {
                var indent = "  ";
                if (several)
                {
                    sb.Append(Invariant($"  result set {group.Key + 1}\n"));
                    indent = "    ";
                }
                var width = group.Max(c => Shorten(c.Name).Length);
                foreach (var column in group)
                {
                    sb.Append(indent).Append(Shorten(column.Name).PadRight(width)).Append("  ")
                      .Append(column.Type.GetUnderlyingType().Name)
                      .Append(Invariant($", {column.NonEmpty} non-empty, {column.Empty} empty"));
                    if (column.Min is not null)
                    {
                        sb.Append(", min ").Append(Show(column.Min)).Append(", max ").Append(Show(column.Max));
                    }
                    if (column.MaxLength is int maxLength)
                    {
                        sb.Append(Invariant($", max length {maxLength}"));
                    }
                    sb.Append('\n');
                }
            }
        }

        return sb.ToString();
    }

    private static string Describe(CsvRejectionReason reason) => reason switch
    {
        CsvRejectionReason.MissingField => "missing field",
        CsvRejectionReason.MalformedQuote => "malformed quote",
        _ => "conversion error",
    };

    private static string Show(object value) => value switch
    {
        DateTime d => d.TimeOfDay == TimeSpan.Zero
            ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value?.ToString() ?? string.Empty,
    };

    // One line per group: control characters (a parse error's raw data can hold line breaks) are written escaped.
    private static string Shorten(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var text = value.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
        return text.Length > MaxValueLength ? text.Substring(0, MaxValueLength) + "..." : text;
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
