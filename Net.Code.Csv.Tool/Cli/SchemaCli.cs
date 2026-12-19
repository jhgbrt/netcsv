using System.CommandLine;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Cli;

/// <summary><c>netcsv schema &lt;file&gt; [--csharp TypeName [--namespace ns]] [--out path] [--json] [overrides]</c>.</summary>
internal static class SchemaCli
{
    public static Command Build()
    {
        var file = FileArgument.Create();
        var csharp = new Option<string?>("--csharp")
        {
            Description = "Write the source of a C# record with this name instead of the JSON schema contract.",
            HelpName = "TypeName",
        };
        var @namespace = new Option<string?>("--namespace")
        {
            Description = "The file-scoped namespace of the C# record (with --csharp).",
            HelpName = "name",
        };
        var output = new Option<string?>("--out", "-o")
        {
            Description = "Write to this file instead of standard output.",
            HelpName = "path",
        };
        // schema writes JSON by default; --json is accepted, and ignored, because agents pass it to every command.
        var json = new Option<bool>("--json") { Description = "Accepted for symmetry with the other commands; has no effect." };
        var detection = new DetectionOptions();

        var command = new Command("schema", "Write a JSON schema contract (default) or a C# record for a CSV file.")
        {
            file,
            csharp,
            @namespace,
            output,
            json,
        };
        foreach (var option in detection.All) command.Add(option);

        command.SetAction(parseResult => NetcsvCommandLine.Execute(parseResult, () =>
        {
            var request = new SchemaRequest(
                parseResult.GetValue(file)!,
                detection.ToOverrides(parseResult),
                parseResult.GetValue(csharp),
                parseResult.GetValue(@namespace));
            var text = SchemaCommand.Run(request).ToText();

            if (parseResult.GetValue(output) is not { } path) return (text, ExitCodes.Success);
            WriteFile(path, text);
            return ("", ExitCodes.Success);
        }));
        return command;
    }

    private static void WriteFile(string path, string text)
    {
        try
        {
            File.WriteAllText(path, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new NetcsvException($"Cannot write '{path}': {e.Message}", e);
        }
    }
}
