using System.Text;
using Net.Code.Csv.Tool.Cli;

namespace Net.Code.Csv.Tool.Tests;

/// <summary>The outcome of running netcsv in-process.</summary>
public sealed record CliResult(int ExitCode, string Out, string Err);

/// <summary>Runs netcsv in-process with captured standard output and standard error.</summary>
public static class Netcsv
{
    public static CliResult Run(params string[] args)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var exitCode = NetcsvCommandLine.Run(args, stdout, stderr);
        return new CliResult(exitCode, stdout.ToString(), stderr.ToString());
    }
}

/// <summary>A temporary folder for input and output files, deleted afterwards.</summary>
public sealed class TempFolder : IDisposable
{
    public const string Orders = "Name;Amount\nJan;1.234,56\nPiet;12,00\n";

    public string Path { get; } = Directory.CreateTempSubdirectory("netcsv-tests-").FullName;

    public string File(string name, string content, Encoding? encoding = null)
    {
        var path = System.IO.Path.Combine(Path, name);
        System.IO.File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
        return path;
    }

    public string Combine(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch (IOException) { }
    }
}
