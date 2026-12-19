using System.CommandLine;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Cli;

/// <summary><c>netcsv validate &lt;file&gt; --schema &lt;contract&gt; [--json] [--delimiter c] [--encoding name]</c>.</summary>
internal static class ValidateCli
{
    public static Command Build()
    {
        var file = FileArgument.Create();
        var schema = new Option<string>("--schema", "-s")
        {
            Description = "The JSON schema contract to validate the file against.",
            HelpName = "contract",
            Required = true,
        };
        var json = new Option<bool>("--json") { Description = "Print the report as one JSON object." };

        // The delimiter and encoding options of inspect and schema, with the same parsing; here they override the contract.
        var detection = new DetectionOptions();
        var delimiter = detection.Delimiter;
        delimiter.Description = "The field delimiter to use instead of the contract's: one character, or 'tab'.";
        var encoding = detection.Encoding;
        encoding.Description = "The encoding to use instead of the contract's, such as utf-8 or windows-1252.";

        var command = new Command("validate", "Read a whole CSV file with a schema contract and report the rows that do not fit.")
        {
            file,
            schema,
            json,
            delimiter,
            encoding,
        };

        command.SetAction(parseResult => NetcsvCommandLine.Execute(parseResult, () =>
        {
            var request = new ValidateRequest(
                parseResult.GetValue(file)!,
                SchemaPath: parseResult.GetValue(schema),
                Delimiter: parseResult.GetValue(delimiter),
                Encoding: parseResult.GetValue(encoding));
            var result = ValidateCommand.Run(request);
            return (parseResult.GetValue(json) ? result.ToJson() : result.ToText(), result.ExitCode);
        }));
        return command;
    }
}
