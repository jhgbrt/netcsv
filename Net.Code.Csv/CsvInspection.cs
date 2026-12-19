namespace Net.Code.Csv;

/// <summary>
/// How sure <see cref="CsvInspector"/> is about something it detected.
/// </summary>
public enum Confidence
{
    /// <summary>The evidence is missing, ambiguous or conflicting; check the value.</summary>
    Low,
    /// <summary>Most of the evidence agrees.</summary>
    Medium,
    /// <summary>All of the evidence agrees.</summary>
    High,
    /// <summary>The caller fixed the value in <see cref="InspectOptions"/>; it was not detected.</summary>
    Given
}

/// <summary>
/// The kind of problem an inspection found in the sampled lines.
/// </summary>
public enum CsvAnomalyKind
{
    /// <summary>A line has a different number of fields than most lines.</summary>
    FieldCount,
    /// <summary>A quoted field contains a quote that is not escaped.</summary>
    MalformedQuote,
    /// <summary>A value does not fit the type inferred for its column.</summary>
    TypeMismatch
}

/// <summary>
/// A problem found in one sampled line.
/// </summary>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="LineNumber">The line, counting from 1, as in <see cref="MalformedCsvException.LineNumber"/>.</param>
/// <param name="ColumnIndex">The column, counting from 0, or null when the whole line is concerned.</param>
/// <param name="Value">The value concerned, or null.</param>
/// <param name="Message">A short description.</param>
public sealed record CsvAnomaly(CsvAnomalyKind Kind, long LineNumber, int? ColumnIndex, string Value, string Message);

/// <summary>
/// What the inspection found about one column.
/// </summary>
public sealed record CsvColumnProfile
{
    /// <summary>The position of the column, counting from 0.</summary>
    public int Index { get; init; }

    /// <summary>The column name: the header value, or <c>Column{Index}</c> without a header.</summary>
    public string Name { get; init; }

    /// <summary>
    /// The inferred type: the narrowest of Boolean, Int32, Int64, Decimal, Double, DateTime, Guid and String that at
    /// least 95% of the non-empty sampled values fit.
    /// </summary>
    public Type Type { get; init; }

    /// <summary>The format for <see cref="DateTime"/> columns, such as <c>dd/MM/yyyy</c>; null for other types.</summary>
    public string Format { get; init; }

    /// <summary>How sure the inspector is about <see cref="Format"/>; High when there is no format.</summary>
    public Confidence FormatConfidence { get; init; } = Confidence.High;

    /// <summary>Other formats the values could have, when <see cref="FormatConfidence"/> is Low.</summary>
    public IReadOnlyList<string> FormatAlternatives { get; init; } = [];

    /// <summary>Whether empty values occur in the sample.</summary>
    public bool AllowNull => EmptyCount > 0;

    /// <summary>The number of empty values in the sample.</summary>
    public int EmptyCount { get; init; }

    /// <summary>The number of non-empty values that do not fit <see cref="Type"/>.</summary>
    public int NonFittingCount { get; init; }

    /// <summary>
    /// The line, counting from 1, of the first non-empty value that does not fit <see cref="Type"/>; null when all
    /// values fit. Unlike <see cref="CsvInspection.Anomalies"/>, this is not limited to the first 20 problems.
    /// </summary>
    public long? FirstNonFittingLine { get; init; }

    /// <summary>Up to three distinct non-empty values, in the order they appear.</summary>
    public IReadOnlyList<string> Examples { get; init; } = [];
}

/// <summary>
/// Options for <see cref="CsvInspector"/>.
/// </summary>
public sealed record InspectOptions
{
    /// <summary>The default options: 10 000 rows, 4 MiB, everything detected.</summary>
    public static InspectOptions Default => new();

    /// <summary>The most data lines to sample from the start of the input. Default 10 000.</summary>
    public int MaxRows { get; init; } = 10_000;

    /// <summary>The most bytes (or characters, for strings) to read from the start of the input. Default 4 MiB.</summary>
    public int MaxBytes { get; init; } = 4 * 1024 * 1024;

    /// <summary>Use this delimiter instead of detecting one.</summary>
    public char? Delimiter { get; init; }

    /// <summary>Use this header setting instead of detecting it.</summary>
    public bool? HasHeaders { get; init; }

    /// <summary>Use this encoding instead of detecting it (files and streams only).</summary>
    public Encoding Encoding { get; init; }
}

/// <summary>
/// The result of inspecting a CSV input: the detected dialect, a profile per column and the anomalies found.
/// <see cref="ToString"/> gives a short text report.
/// </summary>
public sealed class CsvInspection
{
    internal CsvInspection() { }

    /// <summary>The detected dialect, ready to pass to <see cref="ReadCsv"/>.</summary>
    public CsvDialect Dialect { get; internal set; }

    /// <summary>How sure the inspector is about the encoding.</summary>
    public Confidence EncodingConfidence { get; internal set; }

    /// <summary>How sure the inspector is about the delimiter.</summary>
    public Confidence DelimiterConfidence { get; internal set; }

    /// <summary>How sure the inspector is about the header.</summary>
    public Confidence HeaderConfidence { get; internal set; }

    /// <summary>The decimal separator found in numeric values.</summary>
    public string DecimalSeparator => Culture.NumberFormat.NumberDecimalSeparator;

    /// <summary>The group (thousands) separator found in numeric values.</summary>
    public string GroupSeparator => Culture.NumberFormat.NumberGroupSeparator;

    /// <summary>How sure the inspector is about the separators.</summary>
    public Confidence NumberFormatConfidence { get; internal set; }

    /// <summary>Values that fit both a '.' and a ',' decimal separator, when they are all the evidence there is.</summary>
    public IReadOnlyList<string> AmbiguousNumbers { get; internal set; } = [];

    /// <summary>One profile per column, in file order.</summary>
    public IReadOnlyList<CsvColumnProfile> Columns { get; internal set; } = [];

    /// <summary>The first 20 anomalies found, by line.</summary>
    public IReadOnlyList<CsvAnomaly> Anomalies { get; internal set; } = [];

    /// <summary>The number of anomalies found, including those not in <see cref="Anomalies"/>.</summary>
    public int AnomalyCount { get; internal set; }

    /// <summary>The number of data lines sampled (the header not included).</summary>
    public int RowsSampled { get; internal set; }

    /// <summary>Whether the sample reached the end of the input.</summary>
    public bool ReachedEnd { get; internal set; }

    /// <summary>
    /// For a file or seekable stream that was not read to the end, the number of data lines estimated from its length;
    /// otherwise null.
    /// </summary>
    public long? EstimatedRows { get; internal set; }

    internal CultureInfo Culture => Dialect.Culture ?? CultureInfo.InvariantCulture;

    /// <summary>
    /// A schema with one column per inspected column, in file order: the inferred type, null allowed when empty values
    /// were seen, the detected date format, and the culture of <see cref="Dialect"/>. Read the input with it and
    /// <see cref="Dialect"/>, for example <c>ReadCsv.FromString(inspection.Dialect, input, inspection.ToSchema())</c>.
    /// </summary>
    public CsvSchema ToSchema() => SchemaExport.ToSchema(this);

    /// <summary>
    /// The C# source of a positional record with one property per column, to review and add to a project. Reading the
    /// input with it and <see cref="Dialect"/> gives the same values as reading with <see cref="ToSchema"/>. Choices
    /// made with low confidence are marked with a <c>// check:</c> comment.
    /// </summary>
    /// <param name="typeName">The name of the record.</param>
    /// <param name="namespace">The namespace, declared file-scoped; null or empty for none.</param>
    public string ToCSharp(string typeName, string @namespace = null) => SchemaExport.ToCSharp(this, typeName, @namespace);

    /// <summary>A short plain-text report of the inspection.</summary>
    public override string ToString() => InspectionReport.Write(this);
}
