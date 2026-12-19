using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Json;

/// <summary>
/// The JSON form of a <see cref="CsvInspection"/>, printed by <c>netcsv inspect --json</c>. The property names and
/// the value vocabulary are a public contract (docs/CLI.md): confidences are <c>low</c>, <c>medium</c>, <c>high</c>
/// or <c>given</c>; types use the names of <see cref="ContractTypes"/>.
/// </summary>
public sealed record InspectionJson(
    int RowsSampled,
    bool ReachedEnd,
    long? EstimatedRows,
    DialectContract Dialect,
    ConfidenceJson Confidence,
    IReadOnlyList<string> AmbiguousNumbers,
    IReadOnlyList<ColumnJson> Columns,
    int AnomalyCount,
    IReadOnlyList<AnomalyJson> Anomalies)
{
    /// <summary>The JSON form of an inspection.</summary>
    public static InspectionJson From(CsvInspection inspection) => new(
        inspection.RowsSampled,
        inspection.ReachedEnd,
        inspection.EstimatedRows,
        SchemaContractMapping.ToContract(inspection.Dialect),
        new ConfidenceJson(
            Show(inspection.EncodingConfidence),
            Show(inspection.DelimiterConfidence),
            Show(inspection.HeaderConfidence),
            Show(inspection.NumberFormatConfidence)),
        inspection.AmbiguousNumbers,
        inspection.Columns.Select(c => new ColumnJson(
            c.Index,
            c.Name,
            ContractTypes.NameOf(c.Type) ?? c.Type.Name,
            c.AllowNull,
            c.Format,
            Show(c.FormatConfidence),
            c.FormatAlternatives,
            c.EmptyCount,
            c.NonFittingCount,
            c.FirstNonFittingLine,
            c.Examples)).ToList(),
        inspection.AnomalyCount,
        inspection.Anomalies.Select(a => new AnomalyJson(
            Show(a.Kind),
            a.LineNumber,
            a.ColumnIndex,
            a.ColumnIndex is int i && i < inspection.Columns.Count ? inspection.Columns[i].Name : null,
            a.Value,
            a.Message)).ToList());

    private static string Show(Confidence confidence) => confidence switch
    {
        Csv.Confidence.Low => "low",
        Csv.Confidence.Medium => "medium",
        Csv.Confidence.High => "high",
        Csv.Confidence.Given => "given",
        _ => confidence.ToString().ToLowerInvariant(),
    };

    private static string Show(CsvAnomalyKind kind) => kind switch
    {
        CsvAnomalyKind.FieldCount => "fieldCount",
        CsvAnomalyKind.MalformedQuote => "malformedQuote",
        CsvAnomalyKind.TypeMismatch => "typeMismatch",
        _ => kind.ToString(),
    };
}

/// <summary>How sure the inspector is about each part of the dialect.</summary>
public sealed record ConfidenceJson(string Encoding, string Delimiter, string Header, string NumberFormat);

/// <summary>The profile of one column.</summary>
public sealed record ColumnJson(
    int Index,
    string Name,
    string Type,
    bool Nullable,
    string? Format,
    string FormatConfidence,
    IReadOnlyList<string> FormatAlternatives,
    int EmptyCount,
    int NonFittingCount,
    long? FirstNonFittingLine,
    IReadOnlyList<string> Examples);

/// <summary>One anomaly in the sampled lines.</summary>
public sealed record AnomalyJson(
    string Kind,
    long LineNumber,
    int? ColumnIndex,
    string? ColumnName,
    string? Value,
    string Message);
