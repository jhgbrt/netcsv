using System.Data;
using Xunit;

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

    [Fact]
    public void GetLineNumber_WithHeader_CountsTheHeaderLine()
        => Assert.Equal([2, 3], Lines("Name,Amount\nJan,1\nPiet,2\n", hasHeaders: true));

    [Fact]
    public void GetLineNumber_SkippedEmptyAndCommentLines_AreCounted()
        => Assert.Equal([2, 5], Lines("a,b\n1,2\n\n# note\n3,4\n", hasHeaders: true));

    [Fact]
    public void GetLineNumber_QuotedLineBreak_IsCounted()
        // The line where the record starts, as CsvConversionException.LineNumber and MalformedCsvException.LineNumber count.
        => Assert.Equal([1, 2, 4], Lines("1,x\n2,\"two\nlines\"\n3,y\n", hasHeaders: false));

    [Fact]
    public void GetLineNumber_OtherReader_Throws()
    {
        using var table = new DataTable();
        using var reader = table.CreateDataReader();
        Assert.Throws<ArgumentException>(() => reader.GetLineNumber());
    }
}
