using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.SampleFiles;

// First of all the tests: once a test registers the code pages provider, it stays registered (xUnit ran this class
// first through its collection name, A_NoCodePages).
[NotInParallel(TestAssemblyInfo.OneAtATime, Order = -1)]
public class EncodingFallbackTests
{
    [Test]
    public async Task AutoDetect_UnsupportedCodePage_FallsBackToUtf8()
    {
        Assert.ThrowsExactly<NotSupportedException>(() => Encoding.GetEncoding(1252));

        using var stream = GetResourceStream("ansi.txt");
        using var reader = ReadCsv.FromStream(stream, delimiter: ';', hasHeaders: true);

        reader.Read();
        await Assert.That(reader[1]).IsEqualTo("Belgi\uFFFD");
    }

    private static Stream GetResourceStream(string resourceName)
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        return assembly.GetManifestResourceStream($"Net.Code.Csv.Tests.Unit.SampleFiles.{resourceName}");
    }
}
