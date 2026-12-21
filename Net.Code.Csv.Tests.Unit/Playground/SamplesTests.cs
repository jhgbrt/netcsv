#nullable enable
using System.IO;
using System.Threading.Tasks;
using Net.Code.Csv.Playground;

namespace Net.Code.Csv.Tests.Unit.Playground;

public class SamplesTests
{
    public static IEnumerable<string> Names => [.. Samples.All.Select(s => s.Name)];

    [Test]
    [MethodDataSource(nameof(Names))]
    public async Task EverySample_LoadsWithoutError(string name)
    {
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample(name));

        await Assert.That(playground.Error).IsNull();
        await Assert.That(playground.Store.RowCount > 0).IsTrue();
        await Assert.That(Samples.All[0].Name).IsEqualTo(Samples.DefaultName);
    }

    [Test]
    public async Task Samples_AreTheRepositoryFiles()
    {
        var root = RepositoryRoot();

        await Assert.That(Samples.Read("semicolon")).IsEquivalentTo(File.ReadAllBytes(Path.Combine(root, "CsvTest", "test.csv")), CollectionOrdering.Matching);
        await Assert.That(Samples.Read("windows-1252")).IsEquivalentTo(File.ReadAllBytes(Path.Combine(root, "Net.Code.Csv.Tests.Unit", "SampleFiles", "ansi.txt")), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Windows1252Sample_IsDetectedAndDecoded()
    {
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("windows-1252"));

        await Assert.That(playground.Dialect!.Encoding!.WebName).IsEqualTo("windows-1252");
        await Assert.That(playground.Store.Text(0, 1)).IsEqualTo("België");
    }

    [Test]
    public async Task UnknownSample_Throws()
    {
        await Assert.That(Samples.Find("nope")).IsNull();
        Assert.ThrowsExactly<ArgumentException>(() => Samples.Read("nope"));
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
