namespace Net.Code.Csv.Playground;

/// <summary>One column of the sheet: its name, the type it is read as, and its converter.</summary>
/// <param name="Index">The position, counting from 0.</param>
/// <param name="Name">The header name, or <c>Column{Index}</c>.</param>
/// <param name="TypeName">The type name as in the schema contract, such as <c>Int32</c>.</param>
/// <param name="Format">The format of Boolean and date columns, or null.</param>
/// <param name="Schema">The schema column the sheet converts cells with.</param>
internal sealed record PlaygroundColumn(int Index, string Name, string TypeName, string? Format, CsvColumn Schema)
{
    /// <summary>The .NET type.</summary>
    public Type Type => Schema.Type;

    /// <summary>Whether the column is read as text, so that nothing can fail to fit it.</summary>
    public bool IsText => Type == typeof(string);
}

/// <summary>Where a problem was found.</summary>
internal enum ProblemSource
{
    /// <summary>In the sample the inspection read (<see cref="CsvInspection.Anomalies"/>).</summary>
    Inspection,

    /// <summary>In a read of the whole input with <see cref="InvalidRowAction.Skip"/> and a <see cref="CsvReadReport"/>.</summary>
    Read,
}

/// <summary>A problem on one line, as the inspection or the read report gives it.</summary>
/// <param name="Source">Where it was found.</param>
/// <param name="Reason">The anomaly kind or rejection reason, such as <c>TypeMismatch</c> or <c>Conversion</c>.</param>
/// <param name="LineNumber">The line, counting from 1.</param>
/// <param name="ColumnIndex">The column, or null when the whole line is concerned.</param>
/// <param name="ColumnName">The column name, or null.</param>
/// <param name="Value">The value concerned, or null.</param>
/// <param name="Message">A short description.</param>
/// <param name="Hint">The library's hint for a conversion error, or null.</param>
internal sealed record PlaygroundProblem(
    ProblemSource Source,
    string Reason,
    long LineNumber,
    int? ColumnIndex,
    string? ColumnName,
    string? Value,
    string Message,
    string? Hint);

/// <summary>The problems of one input.</summary>
/// <param name="Items">The problems to list, by line: the inspection's anomalies and the first lines of each group of rejected rows.</param>
/// <param name="RowsRejected">The rows the read rejected, including those not listed.</param>
/// <param name="AnomalyCount">The anomalies the inspection found, including those not listed.</param>
/// <param name="Report">The read report as text (<see cref="CsvReadReport.ToString"/>).</param>
internal sealed record PlaygroundProblems(IReadOnlyList<PlaygroundProblem> Items, long RowsRejected, int AnomalyCount, string Report)
{
    /// <summary>No problems.</summary>
    public static PlaygroundProblems None { get; } = new([], 0, 0, string.Empty);
}

/// <summary>What one cell holds.</summary>
/// <param name="ColumnName">The column.</param>
/// <param name="TypeName">The type the column is read as.</param>
/// <param name="LineNumber">The line of the row.</param>
/// <param name="Raw">The text in the file.</param>
/// <param name="State">Empty, a value, or does not fit.</param>
/// <param name="Value">The converted value, written in the invariant culture, or null.</param>
/// <param name="Error">Why the text does not convert, or null.</param>
/// <param name="Hint">The library's hint on how to read it, or null.</param>
internal sealed record CellDetails(
    string ColumnName,
    string TypeName,
    long LineNumber,
    string Raw,
    CellState State,
    string? Value,
    string? Error,
    string? Hint);
