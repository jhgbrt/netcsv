using System.Data;
using System.IO;
using System.Text;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// <see cref="InvalidRowAction.Skip"/> leaves out lines that fail to parse and rows that fail to convert, and goes on
/// with the next line; <see cref="InvalidRowAction.Throw"/> (the default) throws as before.
/// </summary>
public class SkipInvalidRowsTests
{
    private const string OneBadValue = "Id,Age\n1,42\n2,abc\n3,7\n";

    private record Row(int Id, int Age);

    private static readonly CsvDialect WithHeader = new(HasHeaders: true);
    private static readonly CsvDialect NoHeader = new(HasHeaders: false);
    private static readonly CsvBehaviour Skip = CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip };
    private static readonly CsvBehaviour SkipStrictQuotes = Skip with { QuotesInsideQuotedFieldAction = QuotesInsideQuotedFieldAction.ThrowException };

    private static List<string[]> ReadAll(IDataReader reader)
    {
        var rows = new List<string[]>();
        using (reader)
        {
            while (reader.Read())
            {
                var row = new string[reader.FieldCount];
                for (var i = 0; i < row.Length; i++) row[i] = reader.GetString(i);
                rows.Add(row);
            }
        }
        return rows;
    }

    private static string Show(List<string[]> rows) => string.Join("|", rows.Select(r => string.Join(",", r)));

    [Fact]
    public void Presets_KeepThrow()
    {
        Assert.Equal(InvalidRowAction.Throw, CsvBehaviour.Default.InvalidRowAction);
        Assert.Equal(InvalidRowAction.Throw, new CsvBehaviour().InvalidRowAction);
        Assert.Equal(InvalidRowAction.Throw, CsvBehaviour.Strict().InvalidRowAction);
        Assert.Equal(InvalidRowAction.Throw, CsvBehaviour.Forgiving().InvalidRowAction);
    }

    [Fact]
    public void InvalidRowAction_IsPartOfEquality()
    {
        Assert.NotEqual(CsvBehaviour.Default, Skip);
        Assert.Equal(Skip, CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip });
        Assert.Equal(InvalidRowAction.Skip, (CsvBehaviour.Strict() with { InvalidRowAction = InvalidRowAction.Skip }).InvalidRowAction);
    }

    [Fact]
    public void MissingField_IsSkipped_AndReadingContinues()
    {
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n", report, behaviour: Skip));

        Assert.Equal("1,2|4,5", Show(rows));
        Assert.Equal(2, report.RowsRead);
        Assert.Equal(1, report.RowsRejected);
        var rejection = Assert.Single(report.Rejections);
        Assert.Equal(CsvRejectionReason.MissingField, rejection.Reason);
        Assert.Equal("b", rejection.ColumnName);
        Assert.Equal([3L], rejection.Lines);
        Assert.Equal("3", rejection.RawValue);
        Assert.Null(rejection.Hint);
        Assert.True(report.Completed);
    }

    [Fact]
    public void MalformedQuote_IsSkipped_AndReadingContinues()
    {
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, "a,b\n\"x\"y,1\n2,3\n", report, behaviour: SkipStrictQuotes));

        Assert.Equal("2,3", Show(rows));
        var rejection = Assert.Single(report.Rejections);
        Assert.Equal(CsvRejectionReason.MalformedQuote, rejection.Reason);
        Assert.Equal("a", rejection.ColumnName);
        Assert.Equal([2L], rejection.Lines);
        Assert.Equal(1, report.RowsRejected);
    }

    [Theory]
    [InlineData("a,b\n1, \"x\"\n2,3\n")]   // whitespace before an opening quote
    [InlineData("a,b\n\"x\" ,1\n2,3\n")]   // whitespace after a closing quote
    public void StrictWhitespaceAroundQuotes_IsSkipped(string input)
    {
        var behaviour = CsvBehaviour.Strict() with { TrimmingOptions = ValueTrimmingOptions.All, InvalidRowAction = InvalidRowAction.Skip };
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, input, report, behaviour: behaviour));

        Assert.Equal("2,3", Show(rows));
        Assert.Equal(CsvRejectionReason.MalformedQuote, Assert.Single(report.Rejections).Reason);
    }

    [Theory]
    [InlineData("a,b\n1,2\n\"x\"y,3")]   // malformed, no line break at the end
    [InlineData("a,b\n1,2\n3")]          // missing field, no line break at the end
    public void BadLastLine_WithoutLineBreak_IsSkipped(string input)
    {
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, input, report, behaviour: SkipStrictQuotes));

        Assert.Equal("1,2", Show(rows));
        Assert.Equal(1, report.RowsRejected);
        Assert.Equal([3L], Assert.Single(report.Rejections).Lines);
        Assert.True(report.Completed);
    }

    [Fact]
    public void MalformedQuote_RecoversAtTheNextLineBreak_EvenInsideAQuotedField()
    {
        // As with AdvanceToNextLine, the parser resumes after the next line break, also one inside a quoted field
        // later on the bad line: the rest of that field is read as a line of its own.
        var rows = ReadAll(ReadCsv.FromString(NoHeader, "\"x\"y,\"multi\nline\"\n1,2\n", new CsvReadReport(), behaviour: SkipStrictQuotes));
        Assert.Equal("line\"|1", Show(rows));
    }

    [Fact]
    public void BadHeader_StillThrows()
    {
        Assert.Throws<MalformedCsvException>(() =>
            ReadAll(ReadCsv.FromString(WithHeader, "\"a\"x,b\n1,2\n", new CsvReadReport(), behaviour: SkipStrictQuotes)));
    }

    [Fact]
    public void WithoutHeader_BadFirstLine_IsSkipped()
    {
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(NoHeader, "\"x\"y,1\n2,3\n4,5\n", report, behaviour: SkipStrictQuotes));

        Assert.Equal("2,3|4,5", Show(rows));
        var rejection = Assert.Single(report.Rejections);
        Assert.Equal("Column0", rejection.ColumnName);
        Assert.Equal([1L], rejection.Lines);
    }

    [Fact]
    public void WithoutReport_SkipsSilently()
    {
        var rows = ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n", behaviour: Skip));
        Assert.Equal("1,2|4,5", Show(rows));

        var typed = ReadCsv.FromString<Row>(WithHeader, OneBadValue, Skip).ToList();
        Assert.Equal([1, 3], typed.Select(r => r.Id));
    }

    [Fact]
    public void SkippedLine_IsNotReturnedAsAnEmptyLine_WhenEmptyLinesAreKept()
    {
        var behaviour = Skip with { EmptyLineAction = EmptyLineAction.None, MissingFieldAction = MissingFieldAction.ParseError };
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5", report, behaviour: behaviour));

        Assert.Equal("1,2|4,5", Show(rows));
        Assert.Equal(1, report.RowsRejected);
    }

    [Fact]
    public void SkippedLine_DoesNotStartAResultSet()
    {
        var behaviour = Skip with { EmptyLineAction = EmptyLineAction.NextResult };
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n\nc,d\n6\n7,8\n", report, behaviour: behaviour);

        var first = new List<string>();
        while (reader.Read()) first.Add(reader.GetString(0));
        Assert.True(reader.NextResult());
        var second = new List<string>();
        while (reader.Read()) second.Add(reader.GetString(0));
        Assert.False(reader.NextResult());

        Assert.Equal(["1", "4"], first);
        Assert.Equal(["7"], second);
        // Line numbers count across result sets.
        Assert.Equal([3L, 7L], report.Rejections.SelectMany(r => r.Lines));
        Assert.Equal(["b", "d"], report.Rejections.Select(r => r.ColumnName));
        Assert.True(report.Completed);
    }

    [Fact]
    public void ParseAndConversionRejections_KeepTheirLineNumbers()
    {
        var schema = new CsvSchemaBuilder().AddInt32("Id").AddInt32("Age").Schema;
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, "Id,Age\n1\n2,abc\n#comment\n3,4\n", report, schema, Skip);

        Assert.True(reader.Read());
        Assert.Equal(3, reader.GetInt32(0));
        Assert.False(reader.Read());
        Assert.Equal([(CsvRejectionReason.MissingField, 2L), (CsvRejectionReason.Conversion, 3L)],
            report.Rejections.Select(r => (r.Reason, r.Lines.Single())));
    }

    // Typed reading

    [Fact]
    public void OneBadValue_IsSkipped()
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(WithHeader, OneBadValue, report, Skip).ToList();

        Assert.Equal([new Row(1, 42), new Row(3, 7)], rows);
        Assert.Equal(2, report.RowsRead);
        Assert.Equal(1, report.RowsRejected);
        var rejection = Assert.Single(report.Rejections);
        Assert.Equal(CsvRejectionReason.Conversion, rejection.Reason);
        Assert.Equal("Age", rejection.ColumnName);
        Assert.Equal("abc", rejection.RawValue);
        Assert.Equal([3L], rejection.Lines);
    }

    [Fact]
    public void OneBadValue_IsSkipped_FromFileAndStream()
    {
        var path = Path.Combine(Path.GetTempPath(), $"netcsv-skip-{Guid.NewGuid():N}.csv");
        File.WriteAllText(path, OneBadValue);
        try
        {
            var fileReport = new CsvReadReport();
            Assert.Equal([1, 3], ReadCsv.FromFile<Row>(WithHeader, path, fileReport, Skip).Select(r => r.Id));
            Assert.Equal((2L, 1L, true), (fileReport.RowsRead, fileReport.RowsRejected, fileReport.Completed));

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(OneBadValue));
            var streamReport = new CsvReadReport();
            Assert.Equal([1, 3], ReadCsv.FromStream<Row>(WithHeader, stream, streamReport, Skip).Select(r => r.Id));
            Assert.Equal((2L, 1L, true), (streamReport.RowsRead, streamReport.RowsRejected, streamReport.Completed));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void DefaultStillThrows()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>(WithHeader, OneBadValue).ToList());
        Assert.Equal(3, e.LineNumber);

        var report = new CsvReadReport();
        e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>(WithHeader, OneBadValue, report).ToList());
        Assert.Equal(3, e.LineNumber);
        Assert.Equal(1, report.RowsRead);
        Assert.Equal(0, report.RowsRejected);
        Assert.False(report.Completed);
    }

    [Fact]
    public void DefaultStillThrows_ParseErrors()
    {
        var e = Assert.Throws<MissingFieldCsvException>(() => ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n")));
        Assert.Equal(3, e.LineNumber);

        var report = new CsvReadReport();
        Assert.Throws<MissingFieldCsvException>(() => ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n", report)));
        Assert.Equal(1, report.RowsRead);
        Assert.False(report.Completed);
    }

    // A value out of range for its type (OverflowException) is a conversion error like any other

    private const string OutOfRange = "A;B\n1;x\n99999999999;y\n3;z\n";
    private static readonly CsvDialect Semicolon = new(Delimiter: ';', HasHeaders: true);

    private record OverflowRow(int A, string B);

    private static void AssertOverflowRejected(CsvReadReport report)
    {
        Assert.Equal(2, report.RowsRead);
        Assert.Equal(1, report.RowsRejected);
        Assert.True(report.Completed);
        var rejection = Assert.Single(report.Rejections);
        Assert.Equal(CsvRejectionReason.Conversion, rejection.Reason);
        Assert.Equal("A", rejection.ColumnName);
        Assert.Equal([3L], rejection.Lines);
        Assert.Equal("99999999999", rejection.RawValue);
    }

    [Fact]
    public void Overflow_IsSkipped_TypedReading()
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<OverflowRow>(Semicolon, OutOfRange, report, Skip).ToList();

        Assert.Equal([new OverflowRow(1, "x"), new OverflowRow(3, "z")], rows);
        AssertOverflowRejected(report);
    }

    [Fact]
    public void Overflow_StillThrowsByDefault_WithLineAndColumn()
    {
        var rows = ReadCsv.FromString<OverflowRow>(Semicolon, OutOfRange);
        using var enumerator = rows.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        var e = Assert.Throws<CsvConversionException>(() => enumerator.MoveNext());
        Assert.IsType<OverflowException>(e.InnerException);
        Assert.Equal(3, e.LineNumber);
        Assert.Equal("A", e.ColumnName);
        Assert.Equal("99999999999", e.RawValue);
        Assert.Equal(typeof(int), e.TargetType);
    }

    [Fact]
    public void Overflow_IsSkipped_DataReaderWithSchema()
    {
        var report = new CsvReadReport();
        var rows = new List<(int, string)>();
        using (var reader = ReadCsv.FromString(Semicolon, OutOfRange, report, Schema.From<OverflowRow>(), Skip))
        {
            while (reader.Read())
            {
                rows.Add((reader.GetInt32(0), reader.GetString(1)));
            }
        }

        Assert.Equal([(1, "x"), (3, "z")], rows);
        AssertOverflowRejected(report);
    }

    [Fact]
    public void Overflow_IsSkipped_DataReaderWithoutSchema_AsEnumerable()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(Semicolon, OutOfRange, report, behaviour: Skip);

        Assert.Equal([1, 3], reader.AsEnumerable<OverflowRow>().Select(r => r.A));
        Assert.Equal(1, report.RowsRejected);
        var rejection = Assert.Single(report.Rejections);
        Assert.Equal((CsvRejectionReason.Conversion, "A", "99999999999"), (rejection.Reason, rejection.ColumnName, rejection.RawValue));
        Assert.Equal([3L], rejection.Lines);
    }

    [Fact]
    public void Overflow_IsSkipped_DataReaderWithSchema_AsEnumerable()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(Semicolon, OutOfRange, report, Schema.From<OverflowRow>(), Skip);

        Assert.Equal([1, 3], reader.AsEnumerable<OverflowRow>().Select(r => r.A));
        AssertOverflowRejected(report);
    }

    [Fact]
    public void Overflow_IsSkipped_DataReaderWithSchema_AsEnumerableOfType()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(Semicolon, OutOfRange, report, Schema.From<OverflowRow>(), Skip);

        Assert.Equal([1, 3], reader.AsEnumerable(typeof(OverflowRow)).Cast<OverflowRow>().Select(r => r.A));
        AssertOverflowRejected(report);
    }

    // Data reader

    [Fact]
    public void DataReaderWithSchema_SkipsRowWithBadValue_InRead()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>(), Skip);

        var ids = new List<int>();
        while (reader.Read())
        {
            ids.Add(reader.GetInt32(0));
            Assert.IsType<int>(reader.GetValue(1));
        }

        Assert.Equal([1, 3], ids);
        Assert.Equal((2L, 1L), (report.RowsRead, report.RowsRejected));
        Assert.Equal("abc", Assert.Single(report.Rejections).RawValue);
    }

    [Fact]
    public void DataReaderWithSchema_DefaultStillThrowsInTheGetter()
    {
        // Without Skip, Read() does not convert: the getter throws, as before, with or without a report.
        foreach (var report in new[] { null, new CsvReadReport() })
        {
            using var reader = report is null
                ? ReadCsv.FromString(WithHeader, OneBadValue, Schema.From<Row>())
                : ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>());
            Assert.True(reader.Read());
            Assert.True(reader.Read());
            Assert.Equal(2, reader.GetInt32(0));
            Assert.Throws<CsvConversionException>(() => reader.GetInt32(1));
            Assert.True(reader.Read());
            Assert.False(reader.Read());
        }
    }

    [Fact]
    public void DataReaderWithoutSchema_AsEnumerable_SkipsAndCountsOnce()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, report, behaviour: Skip);

        var rows = reader.AsEnumerable<Row>().ToList();

        Assert.Equal([1, 3], rows.Select(r => r.Id));
        Assert.Equal(2, report.RowsRead);
        Assert.Equal(1, report.RowsRejected);
        Assert.Equal(3, report.RowsRead + report.RowsRejected);
        // Without a schema the reader keeps text statistics; the rejected row is not counted in them.
        Assert.Equal(2, report.Columns.Single(c => c.Name == "Age").NonEmpty);
    }

    [Fact]
    public void DataReaderWithSchema_AsEnumerable_Skips()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>(), Skip);

        Assert.Equal([1, 3], reader.AsEnumerable<Row>().Select(r => r.Id));
        Assert.Equal((2L, 1L, true), (report.RowsRead, report.RowsRejected, report.Completed));
    }

    [Fact]
    public void DataReaderWithSchema_AsEnumerableOfType_Skips()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>(), Skip);

        var rows = reader.AsEnumerable(typeof(Row)).Cast<Row>().ToList();

        Assert.Equal([1, 3], rows.Select(r => r.Id));
        Assert.Equal((2L, 1L, true), (report.RowsRead, report.RowsRejected, report.Completed));
    }

    [Fact]
    public void DataReaderWithoutSchema_Skip_CannotCatchConversionErrors_TheGetterThrows()
    {
        // Without a schema the reader does not know the types, so Read() cannot reject the row.
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, new CsvReadReport(), behaviour: Skip);
        Assert.True(reader.Read());
        Assert.True(reader.Read());
        Assert.Equal("abc", reader.GetString(1));
        Assert.Throws<CsvConversionException>(() => reader.GetInt32(1));
    }

    [Fact]
    public void DataReaderWithoutSchema_AsEnumerable_WithoutSkip_Throws()
    {
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, new CsvReadReport());
        Assert.Throws<CsvConversionException>(() => reader.AsEnumerable<Row>().ToList());
    }

    [Fact]
    public void LegacyOverload_AcceptsSkipBehaviour()
    {
        var rows = ReadCsv.FromString<Row>(OneBadValue, hasHeaders: true, behaviour: Skip).ToList();
        Assert.Equal([1, 3], rows.Select(r => r.Id));
    }
}
