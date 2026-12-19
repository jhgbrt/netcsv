#nullable enable
using System.IO;
using System.Threading.Tasks;
using Net.Code.Csv.Playground;

namespace Net.Code.Csv.Tests.Unit.Playground;

public class SamplesTests
{
    public static TheoryData<string> Names => [.. Samples.All.Select(s => s.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public async Task EverySample_LoadsWithoutError(string name)
    {
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample(name));

        Assert.Null(playground.Error);
        Assert.True(playground.Store.RowCount > 0);
        Assert.Equal(Samples.DefaultName, Samples.All[0].Name);
    }

    [Fact]
    public void Samples_AreTheRepositoryFiles()
    {
        var root = RepositoryRoot();

        Assert.Equal(File.ReadAllBytes(Path.Combine(root, "CsvTest", "test.csv")), Samples.Read("semicolon"));
        Assert.Equal(File.ReadAllBytes(Path.Combine(root, "Net.Code.Csv.Tests.Unit", "SampleFiles", "ansi.txt")), Samples.Read("windows-1252"));
    }

    [Fact]
    public async Task Windows1252Sample_IsDetectedAndDecoded()
    {
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("windows-1252"));

        Assert.Equal("windows-1252", playground.Dialect!.Encoding!.WebName);
        Assert.Equal("België", playground.Store.Text(0, 1));
    }

    [Fact]
    public void UnknownSample_Throws()
    {
        Assert.Null(Samples.Find("nope"));
        Assert.Throws<ArgumentException>(() => Samples.Read("nope"));
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Net.Code.Csv.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
