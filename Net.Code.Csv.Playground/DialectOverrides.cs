namespace Net.Code.Csv.Playground;

/// <summary>
/// The dialect values the user chose instead of the detected ones. A null value means: use what the inspection found.
/// </summary>
/// <param name="Delimiter">The field delimiter.</param>
/// <param name="Quote">The quote character as a one-character string, or an empty string for no quoting.</param>
/// <param name="HasHeaders">Whether the first line holds the column names.</param>
/// <param name="Encoding">The encoding name, such as <c>utf-8</c> or <c>windows-1252</c>.</param>
/// <param name="DecimalSeparator">The decimal separator of numbers: <c>.</c> or <c>,</c>.</param>
internal sealed record DialectOverrides(
    char? Delimiter = null,
    string? Quote = null,
    bool? HasHeaders = null,
    string? Encoding = null,
    char? DecimalSeparator = null)
{
    /// <summary>Everything detected.</summary>
    public static DialectOverrides None { get; } = new();

    /// <summary>Whether no value is overridden.</summary>
    public bool IsEmpty => this == None;

    /// <summary>The delimiters the playground offers.</summary>
    public static IReadOnlyList<char> Delimiters { get; } = [',', ';', '\t', '|'];

    /// <summary>The encodings the playground offers, by web name.</summary>
    public static IReadOnlyList<string> Encodings { get; } = ["utf-8", "utf-16", "utf-16BE", "windows-1252", "iso-8859-1", "iso-8859-15", "windows-1250", "windows-1253", "ibm850"];

    /// <summary>A delimiter as shown and written in links: <c>tab</c> for a tab, the character otherwise.</summary>
    public static string DelimiterName(char delimiter) => delimiter == '\t' ? "tab" : delimiter.ToString();

    /// <summary>Reads a delimiter name: one character, or <c>tab</c>.</summary>
    public static char? ParseDelimiter(string? text) => text switch
    {
        "tab" or "\t" => '\t',
        { Length: 1 } when text[0] is not ('\r' or '\n') => text[0],
        _ => null,
    };
}
