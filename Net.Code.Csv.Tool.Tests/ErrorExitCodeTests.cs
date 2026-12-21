using System.IO;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tool.Tests;

public class ErrorExitCodeTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    private static async Task AssertCouldNotRun(CliResult result, string expected)
    {
        await Assert.That(result.ExitCode).IsEqualTo(2);
        await Assert.That(result.Out).IsEqualTo("");
        await Assert.That(result.Err).Contains(expected);
        await Assert.That(result.Err).StartsWith("netcsv: ");
        await Assert.That(result.Err.Split('\n', StringSplitOptions.RemoveEmptyEntries)).HasSingleItem();
    }

    [Test]
    public async Task MissingFile_NamesThePath()
    {
        var path = _folder.Combine("missing.csv");

        await AssertCouldNotRun(Netcsv.Run("inspect", path), path);
    }

    [Test]
    public async Task MissingFile_Schema_NamesThePath()
    {
        await AssertCouldNotRun(Netcsv.Run("schema", "missing.csv"), "'missing.csv'");
    }

    [Test]
    public async Task Directory_IsNotAFile()
    {
        await AssertCouldNotRun(Netcsv.Run("inspect", _folder.Path), "is a directory");
    }

    [Test]
    public async Task NoCommand_IsAUsageError()
    {
        await AssertCouldNotRun(Netcsv.Run(), "Required command was not provided.");
    }

    [Test]
    public async Task UnknownCommand_IsAUsageError()
    {
        await AssertCouldNotRun(Netcsv.Run("convert", "x.csv"), "'convert'");
    }

    [Test]
    public async Task UnknownOption_IsAUsageError()
    {
        await AssertCouldNotRun(Netcsv.Run("inspect", "x.csv", "--colour"), "'--colour'");
    }

    [Test]
    public async Task MissingFileArgument_IsAUsageError()
    {
        await AssertCouldNotRun(Netcsv.Run("inspect"), "'file'");
    }


    [Test]
    [Arguments(";;")]
    [Arguments("")]
    public async Task InvalidDelimiter_IsAUsageError(string delimiter)
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        await AssertCouldNotRun(Netcsv.Run("inspect", path, "--delimiter", delimiter), "The delimiter must be one character or 'tab'");
    }

    [Test]
    public async Task NonNumericMaxRows_IsAUsageError()
    {
        await AssertCouldNotRun(Netcsv.Run("inspect", "x.csv", "--max-rows", "abc"), "'abc'");
    }

    [Test]
    public async Task ZeroMaxRows_CannotRun()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        await AssertCouldNotRun(Netcsv.Run("inspect", path, "--max-rows", "0"), "at least 1");
    }

    [Test]
    public async Task UnknownEncoding_CannotRun()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        await AssertCouldNotRun(Netcsv.Run("inspect", path, "--encoding", "klingon"), "Unknown encoding 'klingon'.");
    }

    [Test]
    public async Task UnwritableOut_CannotRun_AndWritesNothing()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var output = Path.Combine(_folder.Path, "no-such-folder", "s.json");

        await AssertCouldNotRun(Netcsv.Run("schema", path, "--out", output), $"Cannot write '{output}'");
        await Assert.That(File.Exists(output)).IsFalse();
    }

    [Test]
    public async Task FailedSchema_DoesNotCreateTheOutFile()
    {
        var output = _folder.Combine("s.json");

        await AssertCouldNotRun(Netcsv.Run("schema", "missing.csv", "--out", output), "missing.csv");
        await Assert.That(File.Exists(output)).IsFalse();
    }

    [Test]
    public async Task Help_ExitsWith0()
    {
        var result = Netcsv.Run("--help");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).Contains("inspect");
        await Assert.That(result.Out).Contains("schema");
        await Assert.That(result.Err).IsEqualTo("");
    }

    [Test]
    public async Task CommandHelp_ListsTheOverrides()
    {
        var result = Netcsv.Run("inspect", "--help");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).Contains("--delimiter");
        await Assert.That(result.Out).Contains("--encoding");
        await Assert.That(result.Out).Contains("--has-headers");
        await Assert.That(result.Out).Contains("--max-rows");
    }
}
