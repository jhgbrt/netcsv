namespace Net.Code.Csv.Tool.Commands;

/// <summary>
/// Values to use instead of detecting them, shared by <see cref="InspectCommand"/> and <see cref="SchemaCommand"/>.
/// A null value means: detect it (or, for <see cref="MaxRows"/>, use the inspector's default).
/// </summary>
/// <param name="MaxRows">The most data lines to sample; at least 1.</param>
/// <param name="Delimiter">The field delimiter.</param>
/// <param name="HasHeaders">Whether the first line holds the column names.</param>
/// <param name="Encoding">The encoding name, such as <c>utf-8</c> or <c>windows-1252</c>.</param>
public sealed record DetectionOverrides(int? MaxRows = null, char? Delimiter = null, bool? HasHeaders = null, string? Encoding = null)
{
    /// <summary>Detect everything, sample the default number of rows.</summary>
    public static DetectionOverrides None { get; } = new();

    /// <summary>The library's inspection options for these overrides.</summary>
    /// <exception cref="NetcsvException">MaxRows is below 1, or the encoding name is unknown.</exception>
    public InspectOptions ToInspectOptions()
    {
        var options = InspectOptions.Default;
        if (MaxRows is int maxRows)
        {
            if (maxRows < 1) throw new NetcsvException($"The maximum number of rows must be at least 1, not {maxRows}.");
            options = options with { MaxRows = maxRows };
        }
        return options with
        {
            Delimiter = Delimiter,
            HasHeaders = HasHeaders,
            Encoding = Encoding is null ? null : Encodings.Resolve(Encoding),
        };
    }
}
