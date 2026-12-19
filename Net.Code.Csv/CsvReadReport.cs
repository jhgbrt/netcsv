namespace Net.Code.Csv;

/// <summary>
/// An account of one read: the rows read and rejected, the rejections grouped by reason and column, and statistics
/// per column. Create one, pass it to a <see cref="ReadCsv"/> overload that takes a report, read, and look at it
/// afterwards. <see cref="ToString"/> gives a short text report.
/// </summary>
/// <remarks>
/// The report is filled while the rows are read, so it also describes a read that stopped early (then
/// <see cref="Completed"/> is false). Use a new report for each read. A report is not thread-safe.
/// </remarks>
public sealed class CsvReadReport
{
    internal const int MaxLinesPerRejection = 5;

    private readonly List<CsvRejection> _rejections = [];
    private readonly Dictionary<(CsvRejectionReason, string), CsvRejection> _rejectionsByKey = [];
    private readonly List<CsvColumnStatistics> _columns = [];
    private int _resultSets;

    /// <summary>The number of data rows read successfully (the header not included).</summary>
    public long RowsRead { get; private set; }

    /// <summary>The number of rows left out with <see cref="InvalidRowAction.Skip"/>.</summary>
    public long RowsRejected { get; private set; }

    /// <summary>
    /// True when the read reached the end of the input (for typed reading: the end of the enumeration); false when the
    /// reader was disposed, or the enumeration stopped, before that, or when the read threw.
    /// </summary>
    public bool Completed { get; private set; }

    /// <summary>The rejected rows, one group per reason and column, in the order the groups were first seen.</summary>
    public IReadOnlyList<CsvRejection> Rejections => _rejections;

    /// <summary>Statistics per column, in column order; with several result sets, the columns of each in turn.</summary>
    public IReadOnlyList<CsvColumnStatistics> Columns => _columns;

    /// <summary>
    /// A plain-text report: the counts, one line per rejection group and one line per column. The same input and
    /// options give the same text.
    /// </summary>
    public override string ToString() => Impl.ReadReportWriter.Write(this);

    internal int ResultSetCount => _resultSets;

    internal CsvColumnStatistics[] BeginResultSet(IReadOnlyList<(string Name, Type Type)> columns)
    {
        var resultSet = _resultSets++;
        var statistics = new CsvColumnStatistics[columns.Count];
        for (var i = 0; i < statistics.Length; i++)
        {
            statistics[i] = new CsvColumnStatistics(columns[i].Name, columns[i].Type, resultSet);
            _columns.Add(statistics[i]);
        }
        return statistics;
    }

    internal void AddRow() => RowsRead++;

    internal void Complete() => Completed = true;

    internal void Reject(CsvConversionException error)
        => Reject(CsvRejectionReason.Conversion, error.ColumnName, error.LineNumber, error.RawValue, error.Hint);

    // A method group for typed reading, which reads one result set: no line offset, and no closure.
    internal void Reject(MalformedCsvException error, string columnName) => Reject(error, columnName, lineOffset: 0);

    internal void Reject(MalformedCsvException error, string columnName, long lineOffset)
        => Reject(
            error is MissingFieldCsvException ? CsvRejectionReason.MissingField : CsvRejectionReason.MalformedQuote,
            columnName,
            lineOffset + error.LineNumber,
            LastLine(error.RawData),
            hint: null);

    // RawData is a window of the last characters read, which can include earlier lines: keep the bad line's part.
    private static string LastLine(string rawData)
    {
        var text = (rawData ?? string.Empty).TrimEnd('\r', '\n');
        return text.Substring(text.LastIndexOf('\n') + 1);
    }

    private void Reject(CsvRejectionReason reason, string columnName, long lineNumber, string rawValue, string hint)
    {
        RowsRejected++;
        var key = (reason, columnName ?? string.Empty);
        if (!_rejectionsByKey.TryGetValue(key, out var rejection))
        {
            rejection = new CsvRejection(reason, columnName, rawValue, hint);
            _rejectionsByKey.Add(key, rejection);
            _rejections.Add(rejection);
        }
        rejection.Add(lineNumber);
    }
}

/// <summary>Why a row was rejected.</summary>
public enum CsvRejectionReason
{
    /// <summary>The line has fewer fields than the first line (<see cref="MissingFieldCsvException"/>).</summary>
    MissingField,
    /// <summary>A quote in the wrong place (<see cref="MalformedCsvException"/>).</summary>
    MalformedQuote,
    /// <summary>A field does not convert to the type of its column (<see cref="CsvConversionException"/>).</summary>
    Conversion,
}

/// <summary>A group of rejected rows with the same reason and column.</summary>
public sealed class CsvRejection
{
    private readonly List<long> _lines = new(CsvReadReport.MaxLinesPerRejection);

    internal CsvRejection(CsvRejectionReason reason, string columnName, string rawValue, string hint)
    {
        Reason = reason;
        ColumnName = columnName;
        RawValue = rawValue ?? string.Empty;
        Hint = hint;
    }

    /// <summary>Why the rows were rejected.</summary>
    public CsvRejectionReason Reason { get; }

    /// <summary>
    /// The column: for a conversion error the column read; for a missing field the first missing column; for a
    /// malformed quote the column of the field where the parser stopped.
    /// </summary>
    public string ColumnName { get; }

    /// <summary>The number of rows rejected for this reason and column.</summary>
    public long Count { get; private set; }

    /// <summary>The line numbers of the first five rows, counting from 1 as in <see cref="MalformedCsvException.LineNumber"/>.</summary>
    public IReadOnlyList<long> Lines => _lines;

    /// <summary>
    /// For the first row: the text of the field that did not convert, or, for a parse error, the line up to where the
    /// parser stopped, from <see cref="MalformedCsvException.RawData"/> (at most its last 32 characters).
    /// </summary>
    public string RawValue { get; }

    /// <summary>The <see cref="CsvConversionException.Hint"/> of the first row, if any.</summary>
    public string Hint { get; }

    internal void Add(long lineNumber)
    {
        Count++;
        if (_lines.Count < CsvReadReport.MaxLinesPerRejection)
        {
            _lines.Add(lineNumber);
        }
    }
}

/// <summary>Statistics of one column over the rows read (rejected rows not included).</summary>
public sealed class CsvColumnStatistics
{
    private readonly Kind _kind;

    internal CsvColumnStatistics(string name, Type type, int resultSet)
    {
        Name = name;
        Type = type;
        ResultSet = resultSet;
        _kind = KindOf(type);
        if (_kind == Kind.Text)
        {
            MaxLength = 0;
        }
    }

    /// <summary>The column name.</summary>
    public string Name { get; }

    /// <summary>The type the column is read as; <see cref="string"/> when the read has no schema.</summary>
    public Type Type { get; }

    /// <summary>The result set the column belongs to, counting from 0.</summary>
    public int ResultSet { get; }

    /// <summary>The number of rows with a value in this column.</summary>
    public long NonEmpty { get; private set; }

    /// <summary>The number of rows where this column is empty or missing.</summary>
    public long Empty { get; private set; }

    /// <summary>The smallest value, for numeric, date and time columns; otherwise null.</summary>
    public object Min { get; private set; }

    /// <summary>The largest value, for numeric, date and time columns; otherwise null.</summary>
    public object Max { get; private set; }

    /// <summary>The length of the longest value, for text columns; otherwise null.</summary>
    public int? MaxLength { get; private set; }

    internal void AddEmpty() => Empty++;

    /// <summary>A non-empty value that did not convert (only when the read throws on such values, later).</summary>
    internal void AddUnconverted() => NonEmpty++;

    internal void AddText(int length)
    {
        NonEmpty++;
        if (length > MaxLength)
        {
            MaxLength = length;
        }
    }

    internal void AddValue(object value)
    {
        switch (_kind)
        {
            case Kind.Text:
                AddText(value is string s ? s.Length : value?.ToString()?.Length ?? 0);
                return;
            case Kind.Range when value is IComparable comparable:
                NonEmpty++;
                if (Min is null || comparable.CompareTo(Min) < 0) Min = value;
                if (Max is null || comparable.CompareTo(Max) > 0) Max = value;
                return;
            default:
                NonEmpty++;
                return;
        }
    }

    private enum Kind { Other, Text, Range }

    private static Kind KindOf(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string)) return Kind.Text;
        if (type.IsEnum) return Kind.Other;
        switch (Type.GetTypeCode(type))
        {
            case TypeCode.Byte:
            case TypeCode.SByte:
            case TypeCode.Int16:
            case TypeCode.UInt16:
            case TypeCode.Int32:
            case TypeCode.UInt32:
            case TypeCode.Int64:
            case TypeCode.UInt64:
            case TypeCode.Single:
            case TypeCode.Double:
            case TypeCode.Decimal:
            case TypeCode.DateTime:
                return Kind.Range;
        }
        return type == typeof(DateTimeOffset) || type == typeof(TimeSpan) ? Kind.Range : Kind.Other;
    }
}
