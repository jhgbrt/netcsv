using System.Text.Json.Serialization;

namespace Net.Code.Csv.Tool.Contract;

/// <summary>
/// The JSON schema contract (format version 1): the dialect of a CSV file and its columns. It maps one-to-one onto a
/// <see cref="CsvDialect"/> and a <see cref="CsvSchema"/>; see <see cref="SchemaContractMapping"/>.
/// </summary>
public sealed record SchemaContract
{
    /// <summary>The only format version this tool reads and writes.</summary>
    public const int CurrentVersion = 1;

    /// <summary>The format version, written as <c>"netcsv-schema"</c>.</summary>
    [JsonPropertyName("netcsv-schema")]
    public int Version { get; set; } = CurrentVersion;

    /// <summary>How the file is written.</summary>
    public DialectContract? Dialect { get; set; }

    /// <summary>The columns, in file order.</summary>
    public IReadOnlyList<ColumnContract>? Columns { get; set; }
}

/// <summary>
/// A CSV dialect as JSON: the same values as <see cref="CsvDialect"/>, with the culture reduced to its decimal and
/// group separators. Missing properties take the <see cref="CsvDialect"/> defaults. Also used for the dialect in
/// <c>netcsv inspect --json</c>.
/// </summary>
public sealed record DialectContract
{
    /// <summary>The field delimiter: one character.</summary>
    public string? Delimiter { get; set; } = ",";

    /// <summary>The quote character, or null for no quoting.</summary>
    public string? Quote { get; set; } = "\"";

    /// <summary>The character that escapes a quote inside a quoted field.</summary>
    public string? Escape { get; set; } = "\"";

    /// <summary>The character that starts a comment line, or null for no comments.</summary>
    public string? Comment { get; set; } = "#";

    /// <summary>Whether the first line holds the column names.</summary>
    public bool HasHeaders { get; set; }

    /// <summary>The encoding name (such as <c>utf-8</c>), or null to detect it when reading.</summary>
    public string? Encoding { get; set; }

    /// <summary>The decimal separator of numbers.</summary>
    public string? DecimalSeparator { get; set; } = ".";

    /// <summary>The group (thousands) separator of numbers.</summary>
    public string? GroupSeparator { get; set; } = ",";
}

/// <summary>One column of the contract.</summary>
public sealed record ColumnContract
{
    /// <summary>The column name, as in the header.</summary>
    public string? Name { get; set; }

    /// <summary>The type name, one of <see cref="ContractTypes.Names"/>.</summary>
    public string? Type { get; set; }

    /// <summary>Whether the column may be empty (read as null).</summary>
    public bool Nullable { get; set; }

    /// <summary>
    /// The format for Boolean (<c>true|false</c> words, such as <c>yes|no</c>), DateTime, DateTimeOffset and TimeSpan
    /// columns, or null.
    /// </summary>
    public string? Format { get; set; }
}
