using System.IO;

namespace Net.Code.Csv.Tests.Unit.Inspection;

internal static class Samples
{
    public const string SemicolonDecimalComma = "Name;Amount\nJan;1.234,56\nPiet;12,00\n";

    public static string IntColumnWithOutliers(int lines, Func<int, string> valueAt)
        => "Id,Age\n" + string.Join("\n", Enumerable.Range(1, lines).Select(i => $"{i},{valueAt(i)}")) + "\n";
}

public class CsvDialectTests
{
    [Fact]
    public void Default_MatchesReadCsvDefaults()
    {
        var layout = CsvDialect.Default.ToLayout();
        Assert.Equal(new Net.Code.Csv.Impl.CsvLayout(), layout);
        Assert.Null(CsvDialect.Default.Culture);
        Assert.Null(CsvDialect.Default.Encoding);
    }

    [Fact]
    public void ToLayout_CopiesEveryField()
    {
        var dialect = new CsvDialect(Delimiter: ';', Quote: null, Escape: '\\', Comment: null, HasHeaders: true);
        var layout = dialect.ToLayout();
        Assert.Equal((';', (char?)null, '\\', (char?)null, true), (layout.Delimiter, layout.Quote, layout.Escape, layout.Comment, layout.HasHeaders));
    }
}

public class ReadCsvDialectTests
{
    private record Row(string Name, decimal Amount);

    private static readonly CsvDialect Belgian = new(
        Delimiter: ';', HasHeaders: true, Culture: CultureInfo.GetCultureInfo("nl-BE"));

    [Fact]
    public void FromString_WithSemicolonDecimalCommaDialect_ReadsDecimal()
    {
        var row = ReadCsv.FromString<Row>(Belgian, "Name;Amount\nJan;1.234,56\n").Single();
        Assert.Equal(new Row("Jan", 1234.56m), row);
    }

    [Fact]
    public void FromString_DataReader_UsesDelimiterAndHeader()
    {
        using var reader = ReadCsv.FromString(Belgian, "Name;Amount\nJan;1.234,56\n");
        Assert.True(reader.Read());
        Assert.Equal("Name", reader.GetName(0));
        Assert.Equal("1.234,56", reader.GetString(1));
    }

    [Fact]
    public void FromStream_AndFromFile_ReadTheSameAsFromString()
    {
        var bytes = Encoding.UTF8.GetBytes("Name;Amount\nJan;1.234,56\n");
        using var stream = new MemoryStream(bytes);
        Assert.Equal(1234.56m, ReadCsv.FromStream<Row>(Belgian, stream).Single().Amount);

        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, bytes);
            Assert.Equal(1234.56m, ReadCsv.FromFile<Row>(Belgian, path).Single().Amount);
            using var reader = ReadCsv.FromFile(Belgian, path);
            Assert.True(reader.Read());
            Assert.Equal("Jan", reader.GetString(0));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ExistingCallWithNullQuote_StillCompilesAndDisablesQuoting()
    {
        using var reader = ReadCsv.FromString("a,\"b\"\n", null);
        Assert.True(reader.Read());
        Assert.Equal("\"b\"", reader.GetString(1));
    }
}

public class InspectorSamplingTests
{
    [Fact]
    public void LargeInput_StopsAtMaxRows_AndReportsTruncation()
    {
        var input = "Id,Value\n" + string.Join("\n", Enumerable.Range(1, 1_000_000).Select(i => $"{i},x")) + "\n";
        var inspection = CsvInspector.InspectString(input);
        Assert.Equal(10_000, inspection.RowsSampled);
        Assert.False(inspection.ReachedEnd);
    }

    [Fact]
    public void SmallInput_ReachesEnd()
    {
        var inspection = CsvInspector.InspectString("a,b\n1,2\n");
        Assert.Equal(1, inspection.RowsSampled);
        Assert.True(inspection.ReachedEnd);
    }

    [Fact]
    public void ExactlyMaxRows_ReachesEnd()
    {
        var inspection = CsvInspector.InspectString("Id,V\n1,a\n2,b\n3,c\n", new InspectOptions { MaxRows = 3 });
        Assert.Equal(3, inspection.RowsSampled);
        Assert.True(inspection.ReachedEnd);
    }

    [Fact]
    public void SeekableStream_IsReturnedToItsPosition()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("xx" + Samples.SemicolonDecimalComma));
        stream.Position = 2;
        var inspection = CsvInspector.InspectStream(stream);
        Assert.Equal(2, stream.Position);
        Assert.Equal(';', inspection.Dialect.Delimiter);
    }

    [Fact]
    public void MaxBytes_CutsAtALineBoundary_AndEstimatesRows()
    {
        var input = "Id,Value\n" + string.Join("\n", Enumerable.Range(1, 1000).Select(i => $"{i:D4},x")) + "\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(input));
        var inspection = CsvInspector.InspectStream(stream, new InspectOptions { MaxBytes = 100 });
        Assert.False(inspection.ReachedEnd);
        Assert.Equal(0, inspection.AnomalyCount);
        Assert.InRange(inspection.EstimatedRows.Value, 800, 1200);
    }

    [Fact]
    public void Utf8WithBom_IsDetectedWithHighConfidence()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("Naam;Stad\nJosé;Liège\n")).ToArray();
        var inspection = CsvInspector.InspectStream(new MemoryStream(bytes));
        Assert.Equal("utf-8", inspection.Dialect.Encoding.WebName);
        Assert.Equal(Confidence.High, inspection.EncodingConfidence);
        Assert.Equal("Naam", inspection.Columns[0].Name);
        Assert.Equal("José", inspection.Columns[0].Examples[0]);
    }
}

public class DelimiterDetectionTests
{
    [Fact]
    public void SemicolonSeparatedFile()
    {
        var inspection = CsvInspector.InspectString(Samples.SemicolonDecimalComma);
        Assert.Equal((';', Confidence.High), (inspection.Dialect.Delimiter, inspection.DelimiterConfidence));
    }

    [Fact]
    public void DelimiterInsideQuotedFields_IsIgnored()
    {
        var inspection = CsvInspector.InspectString("a,b\n\"x;y\",1\n\"z;w\",2\n");
        Assert.Equal(',', inspection.Dialect.Delimiter);
    }

    [Fact]
    public void SingleColumnInput()
    {
        var inspection = CsvInspector.InspectString("Name\nJan\nPiet\n");
        Assert.Single(inspection.Columns);
        Assert.Equal((',', Confidence.Low), (inspection.Dialect.Delimiter, inspection.DelimiterConfidence));
    }

    [Theory]
    [InlineData("a\tb\n1\t2\n", '\t')]
    [InlineData("a|b\n1|2\n", '|')]
    public void OtherCandidates(string input, char expected)
        => Assert.Equal(expected, CsvInspector.InspectString(input).Dialect.Delimiter);

    [Fact]
    public void OneLineInTwentyDiffers_GivesMedium()
    {
        var lines = Enumerable.Range(1, 40).Select(i => i == 20 ? "1;2;3" : "1;2");
        var inspection = CsvInspector.InspectString(string.Join("\n", lines) + "\n");
        Assert.Equal((';', Confidence.Medium), (inspection.Dialect.Delimiter, inspection.DelimiterConfidence));
    }

    [Fact]
    public void DecimalCommaWithoutHeader_TieGoesToSemicolon()
    {
        // ',' also splits every line into two fields here: "Jan;1.234" and "56".
        var inspection = CsvInspector.InspectString("Jan;1.234,56\nPiet;12,00\n");
        Assert.Equal((';', Confidence.Medium), (inspection.Dialect.Delimiter, inspection.DelimiterConfidence));
        Assert.Equal(typeof(decimal), inspection.Columns[1].Type);
    }

    [Fact]
    public void DecimalCommaWithStrayLine_TieGoesToSemicolon()
    {
        var lines = new[] { "Name;Amount" }.Concat(Enumerable.Range(1, 30).Select(i => $"N{i};{i},50")).Append("X;y;z");
        var inspection = CsvInspector.InspectString(string.Join("\n", lines) + "\n");
        Assert.Equal(';', inspection.Dialect.Delimiter);
        Assert.Equal(typeof(decimal), inspection.Columns[1].Type);
    }

    [Fact]
    public void NumbersWithDecimalComma_InBothCandidates_TieGoesToTypedFields()
        => Assert.Equal(';', CsvInspector.InspectString("1;2,5\n3;4,5\n").Dialect.Delimiter);
}

public class TypeInferenceTests
{
    [Fact]
    public void NullableIntegerColumn()
    {
        var column = CsvInspector.InspectString("Id,V\n1,1\n2,\n3,3\n").Columns[1];
        Assert.Equal((typeof(int), true, 1, 0), (column.Type, column.AllowNull, column.EmptyCount, column.NonFittingCount));
    }

    [Fact]
    public void TooManyOutliers_GivesString()
    {
        var input = Samples.IntColumnWithOutliers(100, i => i > 90 ? "n/a" : $"{i}");
        Assert.Equal(typeof(string), CsvInspector.InspectString(input).Columns[1].Type);
    }

    [Theory]
    [InlineData("true|False|TRUE", typeof(bool))]
    [InlineData("1|2|3", typeof(int))]
    [InlineData("1|3000000000|3", typeof(long))]
    [InlineData("1|2.5|3", typeof(decimal))]
    [InlineData("1|2.5e3|3", typeof(double))]
    [InlineData("2026-01-02|2026-12-31|2026-06-30", typeof(DateTime))]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e|7c9e6679-7425-40de-944b-e07fc1f90ae7|2c1b6a8e-1f3a-4f6b-9c5d-8e7f6a5b4c3d", typeof(Guid))]
    [InlineData("a|b|c", typeof(string))]
    public void NarrowestType(string values, Type expected)
    {
        var input = "Id,V\n" + string.Join("\n", values.Split('|').Select((v, i) => $"{i},{v}")) + "\n";
        Assert.Equal(expected, CsvInspector.InspectString(input).Columns[1].Type);
    }

    [Fact]
    public void Examples_AreThreeDistinctValuesInOrder()
    {
        var column = CsvInspector.InspectString("Id,V\n1,a\n2,a\n3,b\n4,\n5,c\n6,d\n").Columns[1];
        Assert.Equal(["a", "b", "c"], column.Examples);
    }

    [Fact]
    public void LeadingZeros_StayText()
    {
        var column = CsvInspector.InspectString("Code,N\n0123,1\n0456,2\n").Columns[0];
        Assert.Equal(typeof(string), column.Type);
    }

    [Fact]
    public void ZeroAndDecimalsBelowOne_AreNumbers()
        => Assert.Equal(typeof(decimal), CsvInspector.InspectString("Id,V\n1,0\n2,0.5\n3,-0.25\n").Columns[1].Type);

    [Fact]
    public void IntegersWithOneDecimal_GiveDecimal()
    {
        var input = Samples.IntColumnWithOutliers(100, i => i == 50 ? "2.5" : $"{i}");
        var column = CsvInspector.InspectString(input).Columns[1];
        Assert.Equal((typeof(decimal), 0), (column.Type, column.NonFittingCount));
    }
}

public class SeparatorDetectionTests
{
    [Fact]
    public void DecimalComma()
    {
        var inspection = CsvInspector.InspectString(Samples.SemicolonDecimalComma);
        Assert.Equal((",", ".", Confidence.High), (inspection.DecimalSeparator, inspection.GroupSeparator, inspection.NumberFormatConfidence));
        Assert.Equal(typeof(decimal), inspection.Columns[1].Type);
    }

    [Fact]
    public void AmbiguousValuesOnly()
    {
        var inspection = CsvInspector.InspectString("Amount\n1.234\n5.678\n");
        Assert.Equal(Confidence.Low, inspection.NumberFormatConfidence);
        Assert.Equal(["1.234", "5.678"], inspection.AmbiguousNumbers);
        Assert.Contains("ambiguous 1.234, 5.678", inspection.ToString());
    }

    [Fact]
    public void ConflictingEvidence_KeepsInvariant()
    {
        var inspection = CsvInspector.InspectString("A;B\n1,5;2.5\n");
        Assert.Equal((".", Confidence.Low), (inspection.DecimalSeparator, inspection.NumberFormatConfidence));
    }

    [Fact]
    public void ConflictingEvidence_DoesNotReadCommaValuesAsLargeNumbers()
    {
        // In the invariant culture NumberStyles.Number reads 1,5 as 15 and 12,00 as 1200.
        var inspection = CsvInspector.InspectString("A;B\n1,5;2.5\n12,00;3.5\n");
        Assert.Equal(typeof(string), inspection.Columns[0].Type);
        Assert.Equal(typeof(decimal), inspection.Columns[1].Type);
    }

    [Fact]
    public void GroupSeparatorOutOfPlace_DoesNotFit()
        => Assert.Equal(typeof(string), CsvInspector.InspectString("Id,V\n1,\"1,2,3\"\n2,\"12,34\"\n").Columns[1].Type);

    [Fact]
    public void DotDecimal_KeepsInvariantCulture()
    {
        var inspection = CsvInspector.InspectString("Id,Amount\n1,10.5\n2,11.25\n");
        Assert.Equal((".", Confidence.High), (inspection.DecimalSeparator, inspection.NumberFormatConfidence));
        Assert.Null(inspection.Dialect.Culture);
    }
}

public class DateFormatDetectionTests
{
    private static CsvColumnProfile DateColumn(params string[] values)
        => CsvInspector.InspectString("Id;Date\n" + string.Join("\n", values.Select((v, i) => $"{i};{v}")) + "\n").Columns[1];

    [Fact]
    public void UnambiguousDayFirstDates()
    {
        var column = DateColumn("03/04/2026", "25/12/2026");
        Assert.Equal((typeof(DateTime), "dd/MM/yyyy", Confidence.High), (column.Type, column.Format, column.FormatConfidence));
    }

    [Fact]
    public void UnambiguousMonthFirstDates()
        => Assert.Equal("MM/dd/yyyy", DateColumn("03/04/2026", "12/25/2026").Format);

    [Fact]
    public void AmbiguousDates()
    {
        var column = DateColumn("03/04/2026", "05/06/2026");
        Assert.Equal(Confidence.Low, column.FormatConfidence);
        Assert.Equal(["dd/MM/yyyy", "MM/dd/yyyy"], new[] { column.Format }.Concat(column.FormatAlternatives));
    }

    [Theory]
    [InlineData("2026-12-25", "yyyy-MM-dd")]
    [InlineData("2026-12-25T10:30:00", "yyyy-MM-dd'T'HH:mm:ss")]
    [InlineData("25.12.2026", "dd.MM.yyyy")]
    [InlineData("25-12-2026 10:30", "dd-MM-yyyy HH:mm")]
    [InlineData("5/1/2026", "d/M/yyyy")]
    public void Patterns(string value, string format)
        => Assert.Equal(format, DateColumn(value, value).Format);

    [Fact]
    public void DayFirstDates_AreReadBackWithTheDialectCulture()
    {
        var input = "Id;Date\n1;03/04/2026\n2;25/12/2026\n";
        var inspection = CsvInspector.InspectString(input);
        var dates = ReadCsv.FromString<DateRow>(inspection.Dialect, input).Select(r => r.Date).ToList();
        Assert.Equal([new DateTime(2026, 4, 3), new DateTime(2026, 12, 25)], dates);
    }

    private record DateRow(int Id, DateTime Date);

    [Theory]
    [InlineData("25.12.2026", "03.04.2026")]
    [InlineData("25-12-2026", "03-04-2026")]
    [InlineData("25/12/2026", "3/4/2026")]
    public void OtherDayFirstSeparators_AreReadBackWithTheDialectCulture(string christmas, string april)
    {
        var input = $"Id;Date\n1;{christmas}\n2;{april}\n";
        var inspection = CsvInspector.InspectString(input);
        var dates = ReadCsv.FromString<DateRow>(inspection.Dialect, input).Select(r => r.Date).ToList();
        Assert.Equal([new DateTime(2026, 12, 25), new DateTime(2026, 4, 3)], dates);
    }
}

public class HeaderDetectionTests
{
    [Fact]
    public void HeaderAboveNumericData()
    {
        var inspection = CsvInspector.InspectString("Id,Amount\n1,10.5\n2,11.0\n");
        Assert.True(inspection.Dialect.HasHeaders);
        Assert.Equal(["Id", "Amount"], inspection.Columns.Select(c => c.Name));
    }

    [Fact]
    public void NoHeader()
    {
        var inspection = CsvInspector.InspectString("1,10.5\n2,11.0\n");
        Assert.False(inspection.Dialect.HasHeaders);
        Assert.Equal(["Column0", "Column1"], inspection.Columns.Select(c => c.Name));
    }

    [Fact]
    public void AllTextWithRepeatedFirstValue_HasNoHeader()
    {
        var inspection = CsvInspector.InspectString("a,b\nc,d\na,e\n");
        Assert.Equal((false, Confidence.Medium), (inspection.Dialect.HasHeaders, inspection.HeaderConfidence));
    }

    [Fact]
    public void SingleLine_HasNoHeader()
    {
        var inspection = CsvInspector.InspectString("a,b\n");
        Assert.Equal((false, Confidence.Low), (inspection.Dialect.HasHeaders, inspection.HeaderConfidence));
    }
}

public class InspectOverrideTests
{
    [Fact]
    public void FixedDelimiter()
    {
        var inspection = CsvInspector.InspectString("a|b\n1|2\n", new InspectOptions { Delimiter = '|' });
        Assert.Equal(('|', Confidence.Given), (inspection.Dialect.Delimiter, inspection.DelimiterConfidence));
        Assert.All(inspection.Columns, c => Assert.Equal(typeof(int), c.Type));
        Assert.Equal(2, inspection.Columns.Count);
    }

    [Fact]
    public void FixedHeader()
    {
        var inspection = CsvInspector.InspectString("1,10.5\n2,11.0\n", new InspectOptions { HasHeaders = true });
        Assert.Equal((true, Confidence.Given), (inspection.Dialect.HasHeaders, inspection.HeaderConfidence));
        Assert.Equal("1", inspection.Columns[0].Name);
        Assert.Equal(1, inspection.RowsSampled);
    }

    [Fact]
    public void FixedEncoding()
    {
        var latin1 = Encoding.GetEncoding("iso-8859-1");
        var inspection = CsvInspector.InspectStream(new MemoryStream(latin1.GetBytes("Stad\nLiège\nGent\n")), new InspectOptions { Encoding = latin1 });
        Assert.Equal(Confidence.Given, inspection.EncodingConfidence);
        Assert.Equal("Liège", inspection.Columns[0].Examples[0]);
    }

    [Fact]
    public void NonUtf8Stream_WithoutEncoding_IsDecodedByGuess()
    {
        // The guessed encoding depends on whether code pages are registered; 'è' is the same byte in both candidates.
        var text = "Stad;Opmerking\n" + string.Join("\n", Enumerable.Range(1, 50).Select(i => $"Liège;très belle ville, café numéro {i} à côté"));
        var inspection = CsvInspector.InspectStream(new MemoryStream(Encoding.GetEncoding("iso-8859-1").GetBytes(text + "\n")));
        Assert.NotEqual(Confidence.High, inspection.EncodingConfidence);
        Assert.Equal("Liège", inspection.Columns[0].Examples[0]);
    }
}

public class AnomalyTests
{
    [Fact]
    public void LineWithAnExtraField()
    {
        var anomaly = Assert.Single(CsvInspector.InspectString("a;b\n1;2\n3;4;5\n6;7\n").Anomalies);
        Assert.Equal((CsvAnomalyKind.FieldCount, 3L), (anomaly.Kind, anomaly.LineNumber));
        Assert.Equal("3 fields, expected 2", anomaly.Message);
    }

    [Fact]
    public void OneValueBreaksANumericColumn()
    {
        var input = Samples.IntColumnWithOutliers(99, i => i == 56 ? "n/a" : $"{i}");
        var inspection = CsvInspector.InspectString(input);
        Assert.Equal(typeof(int), inspection.Columns[1].Type);
        var anomaly = Assert.Single(inspection.Anomalies);
        Assert.Equal((CsvAnomalyKind.TypeMismatch, 57L, (int?)1, "n/a"), (anomaly.Kind, anomaly.LineNumber, anomaly.ColumnIndex, anomaly.Value));
    }

    [Fact]
    public void MalformedQuote_IsReportedAndDoesNotThrow()
    {
        var inspection = CsvInspector.InspectString("a,b\n\"x\"y\",1\n2,3\n");
        var anomaly = Assert.Single(inspection.Anomalies);
        Assert.Equal((CsvAnomalyKind.MalformedQuote, 2L), (anomaly.Kind, anomaly.LineNumber));
    }

    [Fact]
    public void ShortLine_IsReportedAndDoesNotThrow()
    {
        var inspection = CsvInspector.InspectString("a,b,c\n1,2,3\n4\n5,6,7\n");
        Assert.Equal(3, inspection.Columns.Count);
        Assert.Equal("1 fields, expected 3", Assert.Single(inspection.Anomalies).Message);
    }

    [Fact]
    public void ManyAnomalies_AreCappedAtTwenty_WithTotal()
    {
        var input = Samples.IntColumnWithOutliers(1000, i => i % 25 == 0 ? "n/a" : $"{i}");
        var inspection = CsvInspector.InspectString(input);
        Assert.Equal(40, inspection.AnomalyCount);
        Assert.Equal(20, inspection.Anomalies.Count);
        Assert.Equal(26L, inspection.Anomalies[0].LineNumber);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("\"unterminated")]
    [InlineData("a,\"b\nc")]
    [InlineData("#only a comment\n")]
    public void OddInput_NeverThrows(string input)
    {
        var inspection = CsvInspector.InspectString(input);
        Assert.NotNull(inspection.ToString());
    }
}

public class InspectorApiTests
{
    [Fact]
    public void SameInput_GivesTheSameResultTwice()
    {
        var input = Samples.IntColumnWithOutliers(500, i => i % 50 == 0 ? "n/a" : $"{i}");
        Assert.Equal(CsvInspector.InspectString(input).ToString(), CsvInspector.InspectString(input).ToString());
    }

    [Fact]
    public void InspectFile_MatchesInspectString()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, Samples.SemicolonDecimalComma);
            var fromFile = CsvInspector.InspectFile(path);
            var fromString = CsvInspector.InspectString(Samples.SemicolonDecimalComma);
            Assert.Equal(fromString.Columns, fromFile.Columns, ColumnComparer.Instance);
            Assert.Equal(fromString.Dialect.Delimiter, fromFile.Dialect.Delimiter);
            Assert.Equal("utf-8", fromFile.Dialect.Encoding.WebName);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip()
    {
        const string input = "Name;Amount\nJan;1.234,56\n";
        var inspection = CsvInspector.InspectString(input);
        var row = ReadCsv.FromString<Row>(inspection.Dialect, input).First();
        Assert.Equal(new Row("Jan", 1234.56m), row);
    }

    [Fact]
    public void RoundTrip_AfterAnInvariantReadOfTheSameType()
    {
        _ = ReadCsv.FromString<Row2>("Name;Amount\nJan;1.5\n", delimiter: ';', hasHeaders: true).Single();
        const string input = "Name;Amount\nJan;1.234,56\n";
        var inspection = CsvInspector.InspectString(input);
        Assert.Equal(1234.56m, ReadCsv.FromString<Row2>(inspection.Dialect, input).Single().Amount);
    }

    private record Row(string Name, decimal Amount);
    private record Row2(string Name, decimal Amount);

    private sealed class ColumnComparer : IEqualityComparer<CsvColumnProfile>
    {
        public static readonly ColumnComparer Instance = new();
        public bool Equals(CsvColumnProfile x, CsvColumnProfile y)
            => (x.Name, x.Type, x.Format, x.EmptyCount, x.NonFittingCount) == (y.Name, y.Type, y.Format, y.EmptyCount, y.NonFittingCount)
               && x.Examples.SequenceEqual(y.Examples);
        public int GetHashCode(CsvColumnProfile obj) => obj.Name.GetHashCode();
    }
}

public class InspectionReportTests
{
    [Fact]
    public void ReportContent()
    {
        var report = CsvInspector.InspectString(Samples.SemicolonDecimalComma).ToString();
        Assert.Equal(
            """
            rows       2 read, end of input reached
            encoding   n/a (text input)
            delimiter  ';' (high)
            header     yes (high)
            numbers    decimal ',' group '.' (high)
            columns    2
              Name    String; e.g. Jan | Piet
              Amount  Decimal; e.g. 1.234,56 | 12,00
            anomalies  none

            """.Replace("\r\n", "\n"),
            report);
    }

    [Fact]
    public void FiftyColumns_WithManyAnomalies_FitInEightyLines()
    {
        var header = string.Join(",", Enumerable.Range(0, 50).Select(i => $"C{i}"));
        var rows = Enumerable.Range(1, 200).Select(r => string.Join(",", Enumerable.Range(0, 50).Select(c => r % 20 == 0 ? "x" : $"{r}")));
        var report = CsvInspector.InspectString(header + "\n" + string.Join("\n", rows) + "\n").ToString();
        Assert.InRange(report.Split('\n').Length - 1, 1, 80);
        Assert.Contains("... and", report);
    }
}
