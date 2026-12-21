using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class EncodingDetectionTests
{
    // Encoding detection only samples the first 16 KB. When that sample is pure ASCII,
    // non-ASCII UTF-8 characters later in the file must still be decoded correctly.
    private static byte[] AsciiPrefixThenUtf8(string tail)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < 2000; i++)
        {
            sb.Append("abcdefghij\n");
        }
        sb.Append(tail).Append('\n');
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(sb.ToString());
    }

    private static string LastValue(IDataReader reader)
    {
        string last = null;
        while (reader.Read())
        {
            last = reader.GetString(0);
        }
        return last;
    }

    [Test]
    public async Task FromFile_WhenEncodingNotSpecified_AndFirst16KbIsAscii_DecodesLaterUtf8()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, AsciiPrefixThenUtf8("café"));
            using var reader = ReadCsv.FromFile(path);
            await Assert.That(LastValue(reader)).IsEqualTo("café");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FromStream_WhenEncodingNotSpecified_AndFirst16KbIsAscii_DecodesLaterUtf8()
    {
        using var stream = new MemoryStream(AsciiPrefixThenUtf8("café"));
        using var reader = ReadCsv.FromStream(stream);
        await Assert.That(LastValue(reader)).IsEqualTo("café");
    }

    [Test]
    public async Task FromFileTyped_WhenEncodingNotSpecified_AndFirst16KbIsAscii_DecodesLaterUtf8()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, AsciiPrefixThenUtf8("café"));
            var last = ReadCsv.FromFile<Row>(path).Last();
            await Assert.That(last.Value).IsEqualTo("café");
        }
        finally
        {
            File.Delete(path);
        }
    }

    public record Row(string Value);
}
