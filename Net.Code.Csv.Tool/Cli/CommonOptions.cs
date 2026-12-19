using System.CommandLine;
using System.CommandLine.Parsing;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Cli;

/// <summary>
/// The options that override detection. Each command gets its own instances; <see cref="ToOverrides"/> reads them
/// back into the <see cref="DetectionOverrides"/> of the command classes.
/// </summary>
internal sealed class DetectionOptions
{
    public Option<int?> MaxRows { get; } = new("--max-rows")
    {
        Description = "The most data lines to sample (default 10000).",
        HelpName = "n",
    };

    public Option<char?> Delimiter { get; } = new("--delimiter", "-d")
    {
        Description = "The field delimiter: one character, or 'tab'. Detected when omitted.",
        HelpName = "char",
        CustomParser = ParseDelimiter,
    };

    public Option<bool?> HasHeaders { get; } = new("--has-headers")
    {
        Description = "Whether the first line holds the column names (true or false). Detected when omitted.",
        HelpName = "true|false",
    };

    public Option<string?> Encoding { get; } = new("--encoding")
    {
        Description = "The encoding, such as utf-8 or windows-1252. Detected when omitted.",
        HelpName = "name",
    };

    public IEnumerable<Option> All => [MaxRows, Delimiter, HasHeaders, Encoding];

    public DetectionOverrides ToOverrides(ParseResult parseResult) => new(
        parseResult.GetValue(MaxRows),
        parseResult.GetValue(Delimiter),
        parseResult.GetValue(HasHeaders),
        parseResult.GetValue(Encoding));

    private static char? ParseDelimiter(ArgumentResult result)
    {
        var token = result.Tokens.Count > 0 ? result.Tokens[0].Value : "";
        switch (token)
        {
            case "tab" or "\\t":
                return '\t';
            case { Length: 1 }:
                return token[0];
            default:
                result.AddError($"The delimiter must be one character or 'tab', not '{token}'.");
                return null;
        }
    }
}

internal static class FileArgument
{
    public static Argument<string> Create() => new("file") { Description = "The CSV file." };
}
