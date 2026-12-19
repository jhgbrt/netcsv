using System.CommandLine;
using System.CommandLine.Parsing;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Cli;

/// <summary>
/// The command line of <c>netcsv</c>: parses arguments with System.CommandLine, calls the command classes in
/// <see cref="Commands"/> and turns their results and errors into output and exit codes. System.CommandLine is used
/// here only.
/// </summary>
public static class NetcsvCommandLine
{
    private const string Name = "netcsv";

    /// <summary>
    /// Run netcsv with these arguments. Usage errors, unreadable files and invalid input write one line to
    /// <paramref name="stderr"/>, nothing to <paramref name="stdout"/>, and return <see cref="ExitCodes.CouldNotRun"/>.
    /// </summary>
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var parseResult = BuildRootCommand().Parse(args);

        // System.CommandLine's own parse error action prints help to standard output and returns 1; netcsv keeps
        // standard output empty and reserves 1 for "rows rejected", so parse errors are reported here.
        if (parseResult.Errors.Count > 0)
        {
            var messages = parseResult.Errors.Select(e => OneLine(e.Message)).Distinct();
            stderr.WriteLine($"{Name}: {string.Join(" ", messages)} Run '{Name} --help' for usage.");
            return ExitCodes.CouldNotRun;
        }

        return parseResult.Invoke(new InvocationConfiguration
        {
            Output = stdout,
            Error = stderr,
            EnableDefaultExceptionHandler = false,
        });
    }

    /// <summary>The root command with its subcommands.</summary>
    public static RootCommand BuildRootCommand() => new("Inspect CSV files, write schemas for them and validate them against a schema.")
    {
        InspectCli.Build(),
        SchemaCli.Build(),
        ValidateCli.Build(),
        McpCli.Build(),
    };

    /// <summary>
    /// Run a command's work: write its output to standard output when it succeeds, or one line to standard error and
    /// return <see cref="ExitCodes.CouldNotRun"/> when it fails. Output is only written once the work is complete.
    /// </summary>
    internal static int Execute(ParseResult parseResult, Func<(string Output, int ExitCode)> work)
    {
        var stdout = parseResult.InvocationConfiguration.Output;
        var stderr = parseResult.InvocationConfiguration.Error;
        try
        {
            var (output, exitCode) = work();
            stdout.Write(output);
            return exitCode;
        }
        catch (NetcsvException e)
        {
            stderr.WriteLine($"{Name}: {OneLine(e.Message)}");
            return ExitCodes.CouldNotRun;
        }
        catch (Exception e)
        {
            stderr.WriteLine($"{Name}: unexpected error: {e.GetType().Name}: {OneLine(e.Message)}");
            return ExitCodes.CouldNotRun;
        }
    }

    private static string OneLine(string message)
        => string.Join(" ", message.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
