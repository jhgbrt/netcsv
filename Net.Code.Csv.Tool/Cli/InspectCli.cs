using System.CommandLine;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Cli;

/// <summary><c>netcsv inspect &lt;file&gt; [--json] [overrides]</c>.</summary>
internal static class InspectCli
{
    public static Command Build()
    {
        var file = FileArgument.Create();
        var json = new Option<bool>("--json") { Description = "Print the inspection as one JSON object." };
        var detection = new DetectionOptions();

        var command = new Command("inspect", "Detect the dialect, column types and anomalies of a CSV file and print a report.")
        {
            file,
            json,
        };
        foreach (var option in detection.All) command.Add(option);

        command.SetAction(parseResult => NetcsvCommandLine.Execute(parseResult, () =>
        {
            var result = InspectCommand.Run(new InspectRequest(parseResult.GetValue(file)!, detection.ToOverrides(parseResult)));
            return (parseResult.GetValue(json) ? result.ToJson() : result.ToText(), ExitCodes.Success);
        }));
        return command;
    }
}
