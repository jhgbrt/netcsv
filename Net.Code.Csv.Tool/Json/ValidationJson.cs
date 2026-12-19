using System.Globalization;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Json;

/// <summary>
/// The JSON form of a validation, printed by <c>netcsv validate --json</c>. The property names and the value vocabulary
/// are a public contract (docs/CLI.md): reasons are <c>missingField</c>, <c>malformedQuote</c> or <c>conversion</c>;
/// types use the names of <see cref="ContractTypes"/>; minimum and maximum are strings in the invariant culture.
/// </summary>
public sealed record ValidationJson(
    bool Valid,
    long RowsRead,
    long RowsRejected,
    bool Completed,
    IReadOnlyList<RejectionJson> Rejections,
    IReadOnlyList<EmptyValuesJson> EmptyValues,
    IReadOnlyList<ColumnStatisticsJson> Columns)
{
    /// <summary>The longest value written for a rejection; a longer one is cut and ends with <c>...</c>.</summary>
    public const int MaxValueLength = 100;

    /// <summary>The JSON form of a read report against a contract's schema.</summary>
    public static ValidationJson From(CsvReadReport report, CsvSchema schema, IReadOnlyList<EmptyValuesJson> emptyValues) => new(
        report.RowsRejected == 0 && emptyValues.Count == 0,
        report.RowsRead,
        report.RowsRejected,
        report.Completed,
        report.Rejections.Select(r => new RejectionJson(
            Show(r.Reason),
            r.ColumnName,
            r.Count,
            r.Lines,
            Shorten(r.RawValue),
            r.Hint)).ToList(),
        emptyValues,
        report.Columns
            .Where(c => c.ResultSet == 0)
            .Zip(schema.Columns)
            .Select(pair => new ColumnStatisticsJson(
                pair.First.Name,
                ContractTypes.NameOf(Nullable.GetUnderlyingType(pair.First.Type) ?? pair.First.Type) ?? pair.First.Type.Name,
                pair.Second.AllowNull,
                pair.First.NonEmpty,
                pair.First.Empty,
                Show(pair.First.Min),
                Show(pair.First.Max),
                pair.First.MaxLength)).ToList());

    private static string Show(CsvRejectionReason reason) => reason switch
    {
        CsvRejectionReason.MissingField => "missingField",
        CsvRejectionReason.MalformedQuote => "malformedQuote",
        CsvRejectionReason.Conversion => "conversion",
        _ => reason.ToString(),
    };

    // The same forms as the text report: dates without a time as yyyy-MM-dd, everything in the invariant culture.
    private static string? Show(object? value) => value switch
    {
        null => null,
        DateTime d => d.TimeOfDay == TimeSpan.Zero
            ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    private static string Shorten(string value)
        => value.Length > MaxValueLength ? value[..MaxValueLength] + "..." : value;
}

/// <summary>A group of rejected rows with the same reason and column.</summary>
public sealed record RejectionJson(
    string Reason,
    string? Column,
    long Count,
    IReadOnlyList<long> Lines,
    string Value,
    string? Hint);

/// <summary>A column that is not nullable in the contract, with the number of rows where it was empty.</summary>
public sealed record EmptyValuesJson(string Column, long Count);

/// <summary>Statistics of one column over the rows read.</summary>
public sealed record ColumnStatisticsJson(
    string Name,
    string Type,
    bool Nullable,
    long NonEmpty,
    long Empty,
    string? Min,
    string? Max,
    int? MaxLength);
