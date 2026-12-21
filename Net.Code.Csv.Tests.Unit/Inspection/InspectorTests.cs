using System.IO;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Inspection;

internal static class Samples
{
    public const string SemicolonDecimalComma = "Name;Amount\nJan;1.234,56\nPiet;12,00\n";

    public static string IntColumnWithOutliers(int lines, Func<int, string> valueAt)
        => "Id,Age\n" + string.Join("\n", Enumerable.Range(1, lines).Select(i => $"{i},{valueAt(i)}")) + "\n";
}

public class CsvDialectTests
{
    [Test]
    public async Task Default_MatchesReadCsvDefaults()
    {
        var layout = CsvDialect.Default.ToLayout();
        await Assert.That(layout).IsEqualTo(new Net.Code.Csv.Impl.CsvLayout());
        await Assert.That(CsvDialect.Default.Culture).IsNull();
        await Assert.That(CsvDialect.Default.Encoding).IsNull();
    }

    [Test]
    public async Task ToLayout_CopiesEveryField()
    {
        var dialect = new CsvDialect(Delimiter: ';', Quote: null, Escape: '\\', Comment: null, HasHeaders: true);
        var layout = dialect.ToLayout();
        await Assert.That((layout.Delimiter, layout.Quote, layout.Escape, layout.Comment, layout.HasHeaders)).IsEqualTo((';', (char?)null, '\\', (char?)null, true));
    }
}

public class ReadCsvDialectTests
{
    private record Row(string Name, decimal Amount);

    private static readonly CsvDialect Belgian = new(
        Delimiter: ';', HasHeaders: true, Culture: CultureInfo.GetCultureInfo("nl-BE"));

    [Test]
    public async Task FromString_WithSemicolonDecimalCommaDialect_ReadsDecimal()
    {
        var row = ReadCsv.FromString<Row>(Belgian, "Name;Amount\nJan;1.234,56\n").Single();
        await Assert.That(row).IsEqualTo(new Row("Jan", 1234.56m));
    }

    [Test]
    public async Task FromString_DataReader_UsesDelimiterAndHeader()
    {
        using var reader = ReadCsv.FromString(Belgian, "Name;Amount\nJan;1.234,56\n");
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetName(0)).IsEqualTo("Name");
        await Assert.That(reader.GetString(1)).IsEqualTo("1.234,56");
    }

    [Test]
    public async Task FromStream_AndFromFile_ReadTheSameAsFromString()
    {
        var bytes = Encoding.UTF8.GetBytes("Name;Amount\nJan;1.234,56\n");
        using var stream = new MemoryStream(bytes);
        await Assert.That(ReadCsv.FromStream<Row>(Belgian, stream).Single().Amount).IsEqualTo(1234.56m);

        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, bytes);
            await Assert.That(ReadCsv.FromFile<Row>(Belgian, path).Single().Amount).IsEqualTo(1234.56m);
            using var reader = ReadCsv.FromFile(Belgian, path);
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(reader.GetString(0)).IsEqualTo("Jan");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task ExistingCallWithNullQuote_StillCompilesAndDisablesQuoting()
    {
        using var reader = ReadCsv.FromString("a,\"b\"\n", null);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetString(1)).IsEqualTo("\"b\"");
    }
}

public class InspectorSamplingTests
{
    [Test]
    public async Task LargeInput_StopsAtMaxRows_AndReportsTruncation()
    {
        var input = "Id,Value\n" + string.Join("\n", Enumerable.Range(1, 1_000_000).Select(i => $"{i},x")) + "\n";
        var inspection = CsvInspector.InspectString(input);
        await Assert.That(inspection.RowsSampled).IsEqualTo(10_000);
        await Assert.That(inspection.ReachedEnd).IsFalse();
    }

    [Test]
    public async Task SmallInput_ReachesEnd()
    {
        var inspection = CsvInspector.InspectString("a,b\n1,2\n");
        await Assert.That(inspection.RowsSampled).IsEqualTo(1);
        await Assert.That(inspection.ReachedEnd).IsTrue();
    }

    [Test]
    public async Task ExactlyMaxRows_ReachesEnd()
    {
        var inspection = CsvInspector.InspectString("Id,V\n1,a\n2,b\n3,c\n", new InspectOptions { MaxRows = 3 });
        await Assert.That(inspection.RowsSampled).IsEqualTo(3);
        await Assert.That(inspection.ReachedEnd).IsTrue();
    }

    [Test]
    public async Task SeekableStream_IsReturnedToItsPosition()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("xx" + Samples.SemicolonDecimalComma));
        stream.Position = 2;
        var inspection = CsvInspector.InspectStream(stream);
        await Assert.That(stream.Position).IsEqualTo(2);
        await Assert.That(inspection.Dialect.Delimiter).IsEqualTo(';');
    }

    [Test]
    public async Task MaxBytes_CutsAtALineBoundary_AndEstimatesRows()
    {
        var input = "Id,Value\n" + string.Join("\n", Enumerable.Range(1, 1000).Select(i => $"{i:D4},x")) + "\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(input));
        var inspection = CsvInspector.InspectStream(stream, new InspectOptions { MaxBytes = 100 });
        await Assert.That(inspection.ReachedEnd).IsFalse();
        await Assert.That(inspection.AnomalyCount).IsEqualTo(0);
        await Assert.That(inspection.EstimatedRows.Value).IsBetween(800, 1200);
    }

    [Test]
    public async Task Utf8WithBom_IsDetectedWithHighConfidence()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("Naam;Stad\nJosé;Liège\n")).ToArray();
        var inspection = CsvInspector.InspectStream(new MemoryStream(bytes));
        await Assert.That(inspection.Dialect.Encoding.WebName).IsEqualTo("utf-8");
        await Assert.That(inspection.EncodingConfidence).IsEqualTo(Confidence.High);
        await Assert.That(inspection.Columns[0].Name).IsEqualTo("Naam");
        await Assert.That(inspection.Columns[0].Examples[0]).IsEqualTo("José");
    }
}

public class DelimiterDetectionTests
{
    [Test]
    public async Task SemicolonSeparatedFile()
    {
        var inspection = CsvInspector.InspectString(Samples.SemicolonDecimalComma);
        await Assert.That((inspection.Dialect.Delimiter, inspection.DelimiterConfidence)).IsEqualTo((';', Confidence.High));
    }

    [Test]
    public async Task DelimiterInsideQuotedFields_IsIgnored()
    {
        var inspection = CsvInspector.InspectString("a,b\n\"x;y\",1\n\"z;w\",2\n");
        await Assert.That(inspection.Dialect.Delimiter).IsEqualTo(',');
    }

    [Test]
    public async Task SingleColumnInput()
    {
        var inspection = CsvInspector.InspectString("Name\nJan\nPiet\n");
        await Assert.That(inspection.Columns).HasSingleItem();
        await Assert.That((inspection.Dialect.Delimiter, inspection.DelimiterConfidence)).IsEqualTo((',', Confidence.Low));
    }

    [Test]
    [Arguments("a\tb\n1\t2\n", '\t')]
    [Arguments("a|b\n1|2\n", '|')]
    public async Task OtherCandidates(string input, char expected)
        => await Assert.That(CsvInspector.InspectString(input).Dialect.Delimiter).IsEqualTo(expected);

    [Test]
    public async Task OneLineInTwentyDiffers_GivesMedium()
    {
        var lines = Enumerable.Range(1, 40).Select(i => i == 20 ? "1;2;3" : "1;2");
        var inspection = CsvInspector.InspectString(string.Join("\n", lines) + "\n");
        await Assert.That((inspection.Dialect.Delimiter, inspection.DelimiterConfidence)).IsEqualTo((';', Confidence.Medium));
    }

    [Test]
    public async Task DecimalCommaWithoutHeader_TieGoesToSemicolon()
    {
        // ',' also splits every line into two fields here: "Jan;1.234" and "56".
        var inspection = CsvInspector.InspectString("Jan;1.234,56\nPiet;12,00\n");
        await Assert.That((inspection.Dialect.Delimiter, inspection.DelimiterConfidence)).IsEqualTo((';', Confidence.Medium));
        await Assert.That(inspection.Columns[1].Type).IsEqualTo(typeof(decimal));
    }

    [Test]
    public async Task DecimalCommaWithStrayLine_TieGoesToSemicolon()
    {
        var lines = new[] { "Name;Amount" }.Concat(Enumerable.Range(1, 30).Select(i => $"N{i};{i},50")).Append("X;y;z");
        var inspection = CsvInspector.InspectString(string.Join("\n", lines) + "\n");
        await Assert.That(inspection.Dialect.Delimiter).IsEqualTo(';');
        await Assert.That(inspection.Columns[1].Type).IsEqualTo(typeof(decimal));
    }

    [Test]
    public async Task NumbersWithDecimalComma_InBothCandidates_TieGoesToTypedFields()
        => await Assert.That(CsvInspector.InspectString("1;2,5\n3;4,5\n").Dialect.Delimiter).IsEqualTo(';');
}

public class TypeInferenceTests
{
    [Test]
    public async Task NullableIntegerColumn()
    {
        var column = CsvInspector.InspectString("Id,V\n1,1\n2,\n3,3\n").Columns[1];
        await Assert.That((column.Type, column.AllowNull, column.EmptyCount, column.NonFittingCount)).IsEqualTo((typeof(int), true, 1, 0));
    }

    [Test]
    public async Task TooManyOutliers_GivesString()
    {
        var input = Samples.IntColumnWithOutliers(100, i => i > 90 ? "n/a" : $"{i}");
        await Assert.That(CsvInspector.InspectString(input).Columns[1].Type).IsEqualTo(typeof(string));
    }

    [Test]
    [Arguments("true|False|TRUE", typeof(bool))]
    [Arguments("1|2|3", typeof(int))]
    [Arguments("1|3000000000|3", typeof(long))]
    [Arguments("1|2.5|3", typeof(decimal))]
    [Arguments("1|2.5e3|3", typeof(double))]
    [Arguments("2026-01-02|2026-12-31|2026-06-30", typeof(DateTime))]
    [Arguments("0f8fad5b-d9cb-469f-a165-70867728950e|7c9e6679-7425-40de-944b-e07fc1f90ae7|2c1b6a8e-1f3a-4f6b-9c5d-8e7f6a5b4c3d", typeof(Guid))]
    [Arguments("a|b|c", typeof(string))]
    public async Task NarrowestType(string values, Type expected)
    {
        var input = "Id,V\n" + string.Join("\n", values.Split('|').Select((v, i) => $"{i},{v}")) + "\n";
        await Assert.That(CsvInspector.InspectString(input).Columns[1].Type).IsEqualTo(expected);
    }

    [Test]
    public async Task Examples_AreThreeDistinctValuesInOrder()
    {
        var column = CsvInspector.InspectString("Id,V\n1,a\n2,a\n3,b\n4,\n5,c\n6,d\n").Columns[1];
        await Assert.That(column.Examples).IsEquivalentTo(["a", "b", "c"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task LeadingZeros_StayText()
    {
        var column = CsvInspector.InspectString("Code,N\n0123,1\n0456,2\n").Columns[0];
        await Assert.That(column.Type).IsEqualTo(typeof(string));
    }

    [Test]
    public async Task ZeroAndDecimalsBelowOne_AreNumbers()
        => await Assert.That(CsvInspector.InspectString("Id,V\n1,0\n2,0.5\n3,-0.25\n").Columns[1].Type).IsEqualTo(typeof(decimal));

    [Test]
    public async Task IntegersWithOneDecimal_GiveDecimal()
    {
        var input = Samples.IntColumnWithOutliers(100, i => i == 50 ? "2.5" : $"{i}");
        var column = CsvInspector.InspectString(input).Columns[1];
        await Assert.That((column.Type, column.NonFittingCount)).IsEqualTo((typeof(decimal), 0));
    }
}

public class SeparatorDetectionTests
{
    [Test]
    public async Task DecimalComma()
    {
        var inspection = CsvInspector.InspectString(Samples.SemicolonDecimalComma);
        await Assert.That((inspection.DecimalSeparator, inspection.GroupSeparator, inspection.NumberFormatConfidence)).IsEqualTo((",", ".", Confidence.High));
        await Assert.That(inspection.Columns[1].Type).IsEqualTo(typeof(decimal));
    }

    [Test]
    public async Task AmbiguousValuesOnly()
    {
        var inspection = CsvInspector.InspectString("Amount\n1.234\n5.678\n");
        await Assert.That(inspection.NumberFormatConfidence).IsEqualTo(Confidence.Low);
        await Assert.That(inspection.AmbiguousNumbers).IsEquivalentTo(["1.234", "5.678"], CollectionOrdering.Matching);
        await Assert.That(inspection.ToString()).Contains("ambiguous 1.234, 5.678");
    }

    [Test]
    public async Task ConflictingEvidence_KeepsInvariant()
    {
        var inspection = CsvInspector.InspectString("A;B\n1,5;2.5\n");
        await Assert.That((inspection.DecimalSeparator, inspection.NumberFormatConfidence)).IsEqualTo((".", Confidence.Low));
    }

    [Test]
    public async Task ConflictingEvidence_DoesNotReadCommaValuesAsLargeNumbers()
    {
        // In the invariant culture NumberStyles.Number reads 1,5 as 15 and 12,00 as 1200.
        var inspection = CsvInspector.InspectString("A;B\n1,5;2.5\n12,00;3.5\n");
        await Assert.That(inspection.Columns[0].Type).IsEqualTo(typeof(string));
        await Assert.That(inspection.Columns[1].Type).IsEqualTo(typeof(decimal));
    }

    [Test]
    public async Task GroupSeparatorOutOfPlace_DoesNotFit()
        => await Assert.That(CsvInspector.InspectString("Id,V\n1,\"1,2,3\"\n2,\"12,34\"\n").Columns[1].Type).IsEqualTo(typeof(string));

    [Test]
    public async Task DotDecimal_KeepsInvariantCulture()
    {
        var inspection = CsvInspector.InspectString("Id,Amount\n1,10.5\n2,11.25\n");
        await Assert.That((inspection.DecimalSeparator, inspection.NumberFormatConfidence)).IsEqualTo((".", Confidence.High));
        await Assert.That(inspection.Dialect.Culture).IsNull();
    }
}

public class DateFormatDetectionTests
{
    private static CsvColumnProfile DateColumn(params string[] values)
        => CsvInspector.InspectString("Id;Date\n" + string.Join("\n", values.Select((v, i) => $"{i};{v}")) + "\n").Columns[1];

    [Test]
    public async Task UnambiguousDayFirstDates()
    {
        var column = DateColumn("03/04/2026", "25/12/2026");
        await Assert.That((column.Type, column.Format, column.FormatConfidence)).IsEqualTo((typeof(DateTime), "dd/MM/yyyy", Confidence.High));
    }

    [Test]
    public async Task UnambiguousMonthFirstDates()
        => await Assert.That(DateColumn("03/04/2026", "12/25/2026").Format).IsEqualTo("MM/dd/yyyy");

    [Test]
    public async Task AmbiguousDates()
    {
        var column = DateColumn("03/04/2026", "05/06/2026");
        await Assert.That(column.FormatConfidence).IsEqualTo(Confidence.Low);
        await Assert.That(new[] { column.Format }.Concat(column.FormatAlternatives)).IsEquivalentTo(["dd/MM/yyyy", "MM/dd/yyyy"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("2026-12-25", "yyyy-MM-dd")]
    [Arguments("2026-12-25T10:30:00", "yyyy-MM-dd'T'HH:mm:ss")]
    [Arguments("25.12.2026", "dd.MM.yyyy")]
    [Arguments("25-12-2026 10:30", "dd-MM-yyyy HH:mm")]
    [Arguments("5/1/2026", "d/M/yyyy")]
    public async Task Patterns(string value, string format)
        => await Assert.That(DateColumn(value, value).Format).IsEqualTo(format);

    [Test]
    public async Task DayFirstDates_AreReadBackWithTheDialectCulture()
    {
        var input = "Id;Date\n1;03/04/2026\n2;25/12/2026\n";
        var inspection = CsvInspector.InspectString(input);
        var dates = ReadCsv.FromString<DateRow>(inspection.Dialect, input).Select(r => r.Date).ToList();
        await Assert.That(dates).IsEquivalentTo([new DateTime(2026, 4, 3), new DateTime(2026, 12, 25)], CollectionOrdering.Matching);
    }

    private record DateRow(int Id, DateTime Date);

    [Test]
    [Arguments("25.12.2026", "03.04.2026")]
    [Arguments("25-12-2026", "03-04-2026")]
    [Arguments("25/12/2026", "3/4/2026")]
    public async Task OtherDayFirstSeparators_AreReadBackWithTheDialectCulture(string christmas, string april)
    {
        var input = $"Id;Date\n1;{christmas}\n2;{april}\n";
        var inspection = CsvInspector.InspectString(input);
        var dates = ReadCsv.FromString<DateRow>(inspection.Dialect, input).Select(r => r.Date).ToList();
        await Assert.That(dates).IsEquivalentTo([new DateTime(2026, 12, 25), new DateTime(2026, 4, 3)], CollectionOrdering.Matching);
    }
}

public class HeaderDetectionTests
{
    [Test]
    public async Task HeaderAboveNumericData()
    {
        var inspection = CsvInspector.InspectString("Id,Amount\n1,10.5\n2,11.0\n");
        await Assert.That(inspection.Dialect.HasHeaders).IsTrue();
        await Assert.That(inspection.Columns.Select(c => c.Name)).IsEquivalentTo(["Id", "Amount"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task NoHeader()
    {
        var inspection = CsvInspector.InspectString("1,10.5\n2,11.0\n");
        await Assert.That(inspection.Dialect.HasHeaders).IsFalse();
        await Assert.That(inspection.Columns.Select(c => c.Name)).IsEquivalentTo(["Column0", "Column1"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AllTextWithRepeatedFirstValue_HasNoHeader()
    {
        var inspection = CsvInspector.InspectString("a,b\nc,d\na,e\n");
        await Assert.That((inspection.Dialect.HasHeaders, inspection.HeaderConfidence)).IsEqualTo((false, Confidence.Medium));
    }

    [Test]
    public async Task SingleLine_HasNoHeader()
    {
        var inspection = CsvInspector.InspectString("a,b\n");
        await Assert.That((inspection.Dialect.HasHeaders, inspection.HeaderConfidence)).IsEqualTo((false, Confidence.Low));
    }
}

public class InspectOverrideTests
{
    [Test]
    public async Task FixedDelimiter()
    {
        var inspection = CsvInspector.InspectString("a|b\n1|2\n", new InspectOptions { Delimiter = '|' });
        await Assert.That((inspection.Dialect.Delimiter, inspection.DelimiterConfidence)).IsEqualTo(('|', Confidence.Given));
        await Assert.That(inspection.Columns).All(c => c.Type == typeof(int));
        await Assert.That(inspection.Columns.Count).IsEqualTo(2);
    }

    [Test]
    public async Task FixedHeader()
    {
        var inspection = CsvInspector.InspectString("1,10.5\n2,11.0\n", new InspectOptions { HasHeaders = true });
        await Assert.That((inspection.Dialect.HasHeaders, inspection.HeaderConfidence)).IsEqualTo((true, Confidence.Given));
        await Assert.That(inspection.Columns[0].Name).IsEqualTo("1");
        await Assert.That(inspection.RowsSampled).IsEqualTo(1);
    }

    [Test]
    public async Task FixedEncoding()
    {
        var latin1 = Encoding.GetEncoding("iso-8859-1");
        var inspection = CsvInspector.InspectStream(new MemoryStream(latin1.GetBytes("Stad\nLiège\nGent\n")), new InspectOptions { Encoding = latin1 });
        await Assert.That(inspection.EncodingConfidence).IsEqualTo(Confidence.Given);
        await Assert.That(inspection.Columns[0].Examples[0]).IsEqualTo("Liège");
    }

    [Test]
    public async Task NonUtf8Stream_WithoutEncoding_IsDecodedByGuess()
    {
        // The guessed encoding depends on whether code pages are registered; 'è' is the same byte in both candidates.
        var text = "Stad;Opmerking\n" + string.Join("\n", Enumerable.Range(1, 50).Select(i => $"Liège;très belle ville, café numéro {i} à côté"));
        var inspection = CsvInspector.InspectStream(new MemoryStream(Encoding.GetEncoding("iso-8859-1").GetBytes(text + "\n")));
        await Assert.That(inspection.EncodingConfidence).IsNotEqualTo(Confidence.High);
        await Assert.That(inspection.Columns[0].Examples[0]).IsEqualTo("Liège");
    }
}

public class AnomalyTests
{
    [Test]
    public async Task LineWithAnExtraField()
    {
        var anomaly = await Assert.That(CsvInspector.InspectString("a;b\n1;2\n3;4;5\n6;7\n").Anomalies).HasSingleItem();
        await Assert.That((anomaly.Kind, anomaly.LineNumber)).IsEqualTo((CsvAnomalyKind.FieldCount, 3L));
        await Assert.That(anomaly.Message).IsEqualTo("3 fields, expected 2");
    }

    [Test]
    public async Task OneValueBreaksANumericColumn()
    {
        var input = Samples.IntColumnWithOutliers(99, i => i == 56 ? "n/a" : $"{i}");
        var inspection = CsvInspector.InspectString(input);
        await Assert.That(inspection.Columns[1].Type).IsEqualTo(typeof(int));
        var anomaly = await Assert.That(inspection.Anomalies).HasSingleItem();
        await Assert.That((anomaly.Kind, anomaly.LineNumber, anomaly.ColumnIndex, anomaly.Value)).IsEqualTo((CsvAnomalyKind.TypeMismatch, 57L, (int?)1, "n/a"));
    }

    [Test]
    public async Task MalformedQuote_IsReportedAndDoesNotThrow()
    {
        var inspection = CsvInspector.InspectString("a,b\n\"x\"y\",1\n2,3\n");
        var anomaly = await Assert.That(inspection.Anomalies).HasSingleItem();
        await Assert.That((anomaly.Kind, anomaly.LineNumber)).IsEqualTo((CsvAnomalyKind.MalformedQuote, 2L));
    }

    [Test]
    public async Task ShortLine_IsReportedAndDoesNotThrow()
    {
        var inspection = CsvInspector.InspectString("a,b,c\n1,2,3\n4\n5,6,7\n");
        await Assert.That(inspection.Columns.Count).IsEqualTo(3);
        await Assert.That((await Assert.That(inspection.Anomalies).HasSingleItem()).Message).IsEqualTo("1 fields, expected 3");
    }

    [Test]
    public async Task ManyAnomalies_AreCappedAtTwenty_WithTotal()
    {
        var input = Samples.IntColumnWithOutliers(1000, i => i % 25 == 0 ? "n/a" : $"{i}");
        var inspection = CsvInspector.InspectString(input);
        await Assert.That(inspection.AnomalyCount).IsEqualTo(40);
        await Assert.That(inspection.Anomalies.Count).IsEqualTo(20);
        await Assert.That(inspection.Anomalies[0].LineNumber).IsEqualTo(26L);
    }

    [Test]
    [Arguments("")]
    [Arguments("\n\n")]
    [Arguments("\"unterminated")]
    [Arguments("a,\"b\nc")]
    [Arguments("#only a comment\n")]
    public async Task OddInput_NeverThrows(string input)
    {
        var inspection = CsvInspector.InspectString(input);
        await Assert.That(inspection.ToString()).IsNotNull();
    }
}

public class InspectorApiTests
{
    [Test]
    public async Task SameInput_GivesTheSameResultTwice()
    {
        var input = Samples.IntColumnWithOutliers(500, i => i % 50 == 0 ? "n/a" : $"{i}");
        await Assert.That(CsvInspector.InspectString(input).ToString()).IsEqualTo(CsvInspector.InspectString(input).ToString());
    }

    [Test]
    public async Task InspectFile_MatchesInspectString()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, Samples.SemicolonDecimalComma);
            var fromFile = CsvInspector.InspectFile(path);
            var fromString = CsvInspector.InspectString(Samples.SemicolonDecimalComma);
            await Assert.That(fromFile.Columns).IsEquivalentTo(fromString.Columns, ColumnComparer.Instance, CollectionOrdering.Matching);
            await Assert.That(fromFile.Dialect.Delimiter).IsEqualTo(fromString.Dialect.Delimiter);
            await Assert.That(fromFile.Dialect.Encoding.WebName).IsEqualTo("utf-8");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task RoundTrip()
    {
        const string input = "Name;Amount\nJan;1.234,56\n";
        var inspection = CsvInspector.InspectString(input);
        var row = ReadCsv.FromString<Row>(inspection.Dialect, input).First();
        await Assert.That(row).IsEqualTo(new Row("Jan", 1234.56m));
    }

    [Test]
    public async Task RoundTrip_AfterAnInvariantReadOfTheSameType()
    {
        _ = ReadCsv.FromString<Row2>("Name;Amount\nJan;1.5\n", delimiter: ';', hasHeaders: true).Single();
        const string input = "Name;Amount\nJan;1.234,56\n";
        var inspection = CsvInspector.InspectString(input);
        await Assert.That(ReadCsv.FromString<Row2>(inspection.Dialect, input).Single().Amount).IsEqualTo(1234.56m);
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
    [Test]
    public async Task ReportContent()
    {
        var report = CsvInspector.InspectString(Samples.SemicolonDecimalComma).ToString();
        await Assert.That(report).IsEqualTo("""
            rows       2 read, end of input reached
            encoding   n/a (text input)
            delimiter  ';' (high)
            header     yes (high)
            numbers    decimal ',' group '.' (high)
            columns    2
              Name    String; e.g. Jan | Piet
              Amount  Decimal; e.g. 1.234,56 | 12,00
            anomalies  none

            """.Replace("\r\n", "\n"));
    }

    [Test]
    public async Task FiftyColumns_WithManyAnomalies_FitInEightyLines()
    {
        var header = string.Join(",", Enumerable.Range(0, 50).Select(i => $"C{i}"));
        var rows = Enumerable.Range(1, 200).Select(r => string.Join(",", Enumerable.Range(0, 50).Select(c => r % 20 == 0 ? "x" : $"{r}")));
        var report = CsvInspector.InspectString(header + "\n" + string.Join("\n", rows) + "\n").ToString();
        await Assert.That(report.Split('\n').Length - 1).IsBetween(1, 80);
        await Assert.That(report).Contains("... and");
    }
}
