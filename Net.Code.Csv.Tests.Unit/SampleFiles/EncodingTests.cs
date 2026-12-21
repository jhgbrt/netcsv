using System.Reflection;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.SampleFiles;

public class EncodingTests
{
    static EncodingTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }


    [Test]
    public async Task Cp1253()
    {
        await Test("1253", Encoding.GetEncoding(1253), "Βέλγιο");
    }
    [Test]
    public async Task Utf8()
    {
        await Test("utf8", Encoding.UTF8, "België");
    }
    [Test]
    public async Task Ansi()
    {
        await Test("ansi", Encoding.GetEncoding(1252), "België");
    }
    [Test]
    public async Task Utf7()
    {
#pragma warning disable SYSLIB0001 // Type or member is obsolete
        await Test("utf7", Encoding.UTF7, "België");
#pragma warning restore SYSLIB0001 // Type or member is obsolete
    }

    private static async Task Test(string encodingName, Encoding encoding, string expected)
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        var resourceName = "Net.Code.Csv.Tests.Unit.SampleFiles." + encodingName + ".txt";

        using var stream = assembly.GetManifestResourceStream(resourceName);
        using var reader = ReadCsv.FromStream(stream, encoding: encoding, delimiter: ';', hasHeaders: true);
        reader.Read();
        await Assert.That(reader[1]).IsEqualTo(expected);
    }
}
