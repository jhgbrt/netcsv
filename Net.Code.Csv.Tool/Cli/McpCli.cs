using System.CommandLine;
using Net.Code.Csv.Tool.Commands;
using Net.Code.Csv.Tool.Mcp;

namespace Net.Code.Csv.Tool.Cli;

/// <summary><c>netcsv mcp [--root folder]...</c>.</summary>
internal static class McpCli
{
    public static Command Build()
    {
        var roots = new Option<string[]>("--root")
        {
            Description = "A folder the tools may read files from; repeat for more. Default: the working directory.",
            HelpName = "folder",
            Arity = ArgumentArity.ZeroOrMore,
        };

        var command = new Command("mcp", "Run an MCP server for agents on standard input and output (read-only tools: " +
            "csv_inspect, csv_schema, csv_validate, csv_preview).")
        {
            roots,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var stderr = parseResult.InvocationConfiguration.Error;
            RootPolicy policy;
            try
            {
                policy = RootPolicy.Create(parseResult.GetValue(roots) ?? [], Directory.GetCurrentDirectory());
            }
            catch (NetcsvException e)
            {
                stderr.WriteLine($"netcsv: {e.Message}");
                return ExitCodes.CouldNotRun;
            }

            // Standard output carries the protocol only: the server writes to the raw stream, and anything written to
            // Console.Out goes to standard error instead.
            var output = Console.OpenStandardOutput();
            Console.SetOut(stderr);
            await NetcsvMcpServer.RunAsync(Console.OpenStandardInput(), output, policy, stderr, cancellationToken);
            return ExitCodes.Success;
        });
        return command;
    }
}
