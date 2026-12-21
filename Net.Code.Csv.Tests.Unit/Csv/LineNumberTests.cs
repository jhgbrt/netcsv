using System.Data;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class LineNumberTests
{
    private static List<long> Lines(string input, bool hasHeaders)
    {
        using var reader = ReadCsv.FromString(new CsvDialect(HasHeaders: hasHeaders), input);
        var lines = new List<long>();
        while (reader.Read()) lines.Add(reader.GetLineNumber());
        return lines;
    }

    [Test]
    public async Task GetLineNumber_WithHeader_CountsTheHeaderLine()
        => await Assert.That(Lines("Name,Amount\nJan,1\nPiet,2\n", hasHeaders: true)).IsEquivalentTo([2L, 3L], CollectionOrdering.Matching);

    [Test]
    public async Task GetLineNumber_SkippedEmptyAndCommentLines_AreCounted()
        => await Assert.That(Lines("a,b\n1,2\n\n# note\n3,4\n", hasHeaders: true)).IsEquivalentTo([2L, 5L], CollectionOrdering.Matching);

    [Test]
    public async Task GetLineNumber_QuotedLineBreak_IsCounted()
        // The line where the record starts, as CsvConversionException.LineNumber and MalformedCsvException.LineNumber count.
        => await Assert.That(Lines("1,x\n2,\"two\nlines\"\n3,y\n", hasHeaders: false)).IsEquivalentTo([1L, 2L, 4L], CollectionOrdering.Matching);

    [Test]
    public void GetLineNumber_OtherReader_Throws()
    {
        using var table = new DataTable();
        using var reader = table.CreateDataReader();
        Assert.ThrowsExactly<ArgumentException>(() => reader.GetLineNumber());
    }
}
