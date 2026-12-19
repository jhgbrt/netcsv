namespace Net.Code.Csv.Tool.Tests;

public class ErrorExitCodeTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    private static void AssertCouldNotRun(CliResult result, string expected)
    {
        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Out);
        Assert.Contains(expected, result.Err);
        Assert.StartsWith("netcsv: ", result.Err);
        Assert.Single(result.Err.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void MissingFile_NamesThePath()
    {
        var path = _folder.Combine("missing.csv");

        AssertCouldNotRun(Netcsv.Run("inspect", path), path);
    }

    [Fact]
    public void MissingFile_Schema_NamesThePath()
    {
        AssertCouldNotRun(Netcsv.Run("schema", "missing.csv"), "'missing.csv'");
    }

    [Fact]
    public void Directory_IsNotAFile()
    {
        AssertCouldNotRun(Netcsv.Run("inspect", _folder.Path), "is a directory");
    }

    [Fact]
    public void NoCommand_IsAUsageError()
    {
        AssertCouldNotRun(Netcsv.Run(), "Required command was not provided.");
    }

    [Fact]
    public void UnknownCommand_IsAUsageError()
    {
        AssertCouldNotRun(Netcsv.Run("convert", "x.csv"), "'convert'");
    }

    [Fact]
    public void UnknownOption_IsAUsageError()
    {
        AssertCouldNotRun(Netcsv.Run("inspect", "x.csv", "--colour"), "'--colour'");
    }

    [Fact]
    public void MissingFileArgument_IsAUsageError()
    {
        AssertCouldNotRun(Netcsv.Run("inspect"), "'file'");
    }

    [Fact]
    public void JsonOnSchema_IsAUsageError()
    {
        // schema writes JSON by default; --json belongs to inspect (and validate).
        AssertCouldNotRun(Netcsv.Run("schema", "x.csv", "--json"), "'--json'");
    }

    [Theory]
    [InlineData(";;")]
    [InlineData("")]
    public void InvalidDelimiter_IsAUsageError(string delimiter)
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        AssertCouldNotRun(Netcsv.Run("inspect", path, "--delimiter", delimiter), "The delimiter must be one character or 'tab'");
    }

    [Fact]
    public void NonNumericMaxRows_IsAUsageError()
    {
        AssertCouldNotRun(Netcsv.Run("inspect", "x.csv", "--max-rows", "abc"), "'abc'");
    }

    [Fact]
    public void ZeroMaxRows_CannotRun()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        AssertCouldNotRun(Netcsv.Run("inspect", path, "--max-rows", "0"), "at least 1");
    }

    [Fact]
    public void UnknownEncoding_CannotRun()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        AssertCouldNotRun(Netcsv.Run("inspect", path, "--encoding", "klingon"), "Unknown encoding 'klingon'.");
    }

    [Fact]
    public void UnwritableOut_CannotRun_AndWritesNothing()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var output = Path.Combine(_folder.Path, "no-such-folder", "s.json");

        AssertCouldNotRun(Netcsv.Run("schema", path, "--out", output), $"Cannot write '{output}'");
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void FailedSchema_DoesNotCreateTheOutFile()
    {
        var output = _folder.Combine("s.json");

        AssertCouldNotRun(Netcsv.Run("schema", "missing.csv", "--out", output), "missing.csv");
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Help_ExitsWith0()
    {
        var result = Netcsv.Run("--help");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("inspect", result.Out);
        Assert.Contains("schema", result.Out);
        Assert.Equal("", result.Err);
    }

    [Fact]
    public void CommandHelp_ListsTheOverrides()
    {
        var result = Netcsv.Run("inspect", "--help");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("--delimiter", result.Out);
        Assert.Contains("--encoding", result.Out);
        Assert.Contains("--has-headers", result.Out);
        Assert.Contains("--max-rows", result.Out);
    }
}
