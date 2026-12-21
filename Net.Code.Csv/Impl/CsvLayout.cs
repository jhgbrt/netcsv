namespace Net.Code.Csv.Impl;

/// <summary>
/// Describes a CSV file layout (quote character, delimiter, escape character, comment marker, does the CSV have headers or not)
/// </summary>
/// <param name="Quote">The character used as a field quote. Set to null to disable quoting.</param>
/// <param name="Delimiter">The character that delimits the fields</param>
/// <param name="Escape">The character to be used for escaping quotes inside a field</param>
/// <param name="Comment">The character that marks a line as a comment. Set to null to disable comments.</param>
/// <param name="HasHeaders">Indicates whether or not the input file has a header</param>
/// <param name="Schema">Represents the schema of the file</param>
internal record CsvLayout(
            char? Quote = '"',
            char Delimiter = ',',
            char Escape = '"',
            char? Comment = '#',
            bool HasHeaders = false,
            OneOf<CsvSchema, CsvSchema[]> Schema = default
    )

{
    /// <summary>
    /// The default CSV layout. Uses double quote, comma as separator,
    /// double quote as escape character (quotes are doubled), hash (#) as a comment marker and assumes no header.
    /// </summary>
    public static CsvLayout Default => new();

    public IEnumerable<CsvSchema> Schemas => Schema == null ? [] : Schema.Match(s => [s], s => s);

    internal bool IsEscape(char currentChar, char? nextChar)
    {
        if (!Quote.HasValue)
        {
            return false;
        }

        var quote = Quote.Value;
        return currentChar == Escape && (nextChar == quote || nextChar == Escape);
    }
}
