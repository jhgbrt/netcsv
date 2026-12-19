namespace Net.Code.Csv;

/// <summary>
/// The dialect of a CSV input: how fields are separated and quoted, whether the first line is a header, the encoding,
/// and the culture used to read numbers and dates. <see cref="CsvInspector"/> detects one; pass it to the
/// <see cref="ReadCsv"/> overloads that take a dialect to read the input with it.
/// </summary>
/// <param name="Delimiter">The character that separates fields.</param>
/// <param name="Quote">The quote character, or null to disable quoting.</param>
/// <param name="Escape">The character that escapes a quote inside a quoted field.</param>
/// <param name="Comment">The character that marks a comment line, or null to disable comments.</param>
/// <param name="HasHeaders">Whether the first line holds the column names.</param>
/// <param name="Encoding">The encoding of a file or stream, or null to detect it when reading. Not used for strings.</param>
/// <param name="Culture">The culture for numbers and dates, or null for the invariant culture.</param>
public sealed record CsvDialect(
    char Delimiter = ',',
    char? Quote = '"',
    char Escape = '"',
    char? Comment = '#',
    bool HasHeaders = false,
    Encoding Encoding = null,
    CultureInfo Culture = null)
{
    /// <summary>
    /// Comma-separated, double quotes, '#' comments, no header, encoding detected, invariant culture: the same
    /// defaults as the other <see cref="ReadCsv"/> methods.
    /// </summary>
    public static CsvDialect Default => new();

    internal CsvLayout ToLayout(OneOf<CsvSchema, CsvSchema[]> schema = default)
        => new(Quote, Delimiter, Escape, Comment, HasHeaders, schema);
}
