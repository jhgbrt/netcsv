using System.Data;
using System.IO;
using System.Text;
using System.Threading.Tasks;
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

    [Test]
    public async Task Presets_KeepThrow()
    {
        await Assert.That(CsvBehaviour.Default.InvalidRowAction).IsEqualTo(InvalidRowAction.Throw);
        await Assert.That(new CsvBehaviour().InvalidRowAction).IsEqualTo(InvalidRowAction.Throw);
        await Assert.That(CsvBehaviour.Strict().InvalidRowAction).IsEqualTo(InvalidRowAction.Throw);
        await Assert.That(CsvBehaviour.Forgiving().InvalidRowAction).IsEqualTo(InvalidRowAction.Throw);
    }

    [Test]
    public async Task InvalidRowAction_IsPartOfEquality()
    {
        await Assert.That(Skip).IsNotEqualTo(CsvBehaviour.Default);
        await Assert.That(CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip }).IsEqualTo(Skip);
        await Assert.That((CsvBehaviour.Strict() with { InvalidRowAction = InvalidRowAction.Skip }).InvalidRowAction).IsEqualTo(InvalidRowAction.Skip);
    }

    [Test]
    public async Task MissingField_IsSkipped_AndReadingContinues()
    {
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n", report, behaviour: Skip));

        await Assert.That(Show(rows)).IsEqualTo("1,2|4,5");
        await Assert.That(report.RowsRead).IsEqualTo(2);
        await Assert.That(report.RowsRejected).IsEqualTo(1);
        var rejection = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(rejection.Reason).IsEqualTo(CsvRejectionReason.MissingField);
        await Assert.That(rejection.ColumnName).IsEqualTo("b");
        await Assert.That(rejection.Lines).IsEquivalentTo([3L], CollectionOrdering.Matching);
        await Assert.That(rejection.RawValue).IsEqualTo("3");
        await Assert.That(rejection.Hint).IsNull();
        await Assert.That(report.Completed).IsTrue();
    }

    [Test]
    public async Task MalformedQuote_IsSkipped_AndReadingContinues()
    {
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, "a,b\n\"x\"y,1\n2,3\n", report, behaviour: SkipStrictQuotes));

        await Assert.That(Show(rows)).IsEqualTo("2,3");
        var rejection = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(rejection.Reason).IsEqualTo(CsvRejectionReason.MalformedQuote);
        await Assert.That(rejection.ColumnName).IsEqualTo("a");
        await Assert.That(rejection.Lines).IsEquivalentTo([2L], CollectionOrdering.Matching);
        await Assert.That(report.RowsRejected).IsEqualTo(1);
    }

    [Test]
    [Arguments("a,b\n1, \"x\"\n2,3\n")]   // whitespace before an opening quote
    [Arguments("a,b\n\"x\" ,1\n2,3\n")]   // whitespace after a closing quote
    public async Task StrictWhitespaceAroundQuotes_IsSkipped(string input)
    {
        var behaviour = CsvBehaviour.Strict() with { TrimmingOptions = ValueTrimmingOptions.All, InvalidRowAction = InvalidRowAction.Skip };
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, input, report, behaviour: behaviour));

        await Assert.That(Show(rows)).IsEqualTo("2,3");
        await Assert.That((await Assert.That(report.Rejections).HasSingleItem()).Reason).IsEqualTo(CsvRejectionReason.MalformedQuote);
    }

    [Test]
    [Arguments("a,b\n1,2\n\"x\"y,3")]   // malformed, no line break at the end
    [Arguments("a,b\n1,2\n3")]          // missing field, no line break at the end
    public async Task BadLastLine_WithoutLineBreak_IsSkipped(string input)
    {
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, input, report, behaviour: SkipStrictQuotes));

        await Assert.That(Show(rows)).IsEqualTo("1,2");
        await Assert.That(report.RowsRejected).IsEqualTo(1);
        await Assert.That((await Assert.That(report.Rejections).HasSingleItem()).Lines).IsEquivalentTo([3L], CollectionOrdering.Matching);
        await Assert.That(report.Completed).IsTrue();
    }

    [Test]
    public async Task MalformedQuote_RecoversAtTheNextLineBreak_EvenInsideAQuotedField()
    {
        // As with AdvanceToNextLine, the parser resumes after the next line break, also one inside a quoted field
        // later on the bad line: the rest of that field is read as a line of its own.
        var rows = ReadAll(ReadCsv.FromString(NoHeader, "\"x\"y,\"multi\nline\"\n1,2\n", new CsvReadReport(), behaviour: SkipStrictQuotes));
        await Assert.That(Show(rows)).IsEqualTo("line\"|1");
    }

    [Test]
    public void BadHeader_StillThrows()
    {
        Assert.ThrowsExactly<MalformedCsvException>(() =>
            ReadAll(ReadCsv.FromString(WithHeader, "\"a\"x,b\n1,2\n", new CsvReadReport(), behaviour: SkipStrictQuotes)));
    }

    [Test]
    public async Task WithoutHeader_BadFirstLine_IsSkipped()
    {
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(NoHeader, "\"x\"y,1\n2,3\n4,5\n", report, behaviour: SkipStrictQuotes));

        await Assert.That(Show(rows)).IsEqualTo("2,3|4,5");
        var rejection = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(rejection.ColumnName).IsEqualTo("Column0");
        await Assert.That(rejection.Lines).IsEquivalentTo([1L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task WithoutReport_SkipsSilently()
    {
        var rows = ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n", behaviour: Skip));
        await Assert.That(Show(rows)).IsEqualTo("1,2|4,5");

        var typed = ReadCsv.FromString<Row>(WithHeader, OneBadValue, Skip).ToList();
        await Assert.That(typed.Select(r => r.Id)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
    }

    [Test]
    public async Task SkippedLine_IsNotReturnedAsAnEmptyLine_WhenEmptyLinesAreKept()
    {
        var behaviour = Skip with { EmptyLineAction = EmptyLineAction.None, MissingFieldAction = MissingFieldAction.ParseError };
        var report = new CsvReadReport();
        var rows = ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5", report, behaviour: behaviour));

        await Assert.That(Show(rows)).IsEqualTo("1,2|4,5");
        await Assert.That(report.RowsRejected).IsEqualTo(1);
    }

    [Test]
    public async Task SkippedLine_DoesNotStartAResultSet()
    {
        var behaviour = Skip with { EmptyLineAction = EmptyLineAction.NextResult };
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n\nc,d\n6\n7,8\n", report, behaviour: behaviour);

        var first = new List<string>();
        while (reader.Read()) first.Add(reader.GetString(0));
        await Assert.That(reader.NextResult()).IsTrue();
        var second = new List<string>();
        while (reader.Read()) second.Add(reader.GetString(0));
        await Assert.That(reader.NextResult()).IsFalse();

        await Assert.That(first).IsEquivalentTo(["1", "4"], CollectionOrdering.Matching);
        await Assert.That(second).IsEquivalentTo(["7"], CollectionOrdering.Matching);
        // Line numbers count across result sets.
        await Assert.That(report.Rejections.SelectMany(r => r.Lines)).IsEquivalentTo([3L, 7L], CollectionOrdering.Matching);
        await Assert.That(report.Rejections.Select(r => r.ColumnName)).IsEquivalentTo(["b", "d"], CollectionOrdering.Matching);
        await Assert.That(report.Completed).IsTrue();
    }

    [Test]
    public async Task ParseAndConversionRejections_KeepTheirLineNumbers()
    {
        var schema = new CsvSchemaBuilder().AddInt32("Id").AddInt32("Age").Schema;
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, "Id,Age\n1\n2,abc\n#comment\n3,4\n", report, schema, Skip);

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(3);
        await Assert.That(reader.Read()).IsFalse();
        await Assert.That(report.Rejections.Select(r => (r.Reason, r.Lines.Single()))).IsEquivalentTo([(CsvRejectionReason.MissingField, 2L), (CsvRejectionReason.Conversion, 3L)], CollectionOrdering.Matching);
    }

    // Typed reading

    [Test]
    public async Task OneBadValue_IsSkipped()
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(WithHeader, OneBadValue, report, Skip).ToList();

        await Assert.That(rows).IsEquivalentTo([new Row(1, 42), new Row(3, 7)], CollectionOrdering.Matching);
        await Assert.That(report.RowsRead).IsEqualTo(2);
        await Assert.That(report.RowsRejected).IsEqualTo(1);
        var rejection = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(rejection.Reason).IsEqualTo(CsvRejectionReason.Conversion);
        await Assert.That(rejection.ColumnName).IsEqualTo("Age");
        await Assert.That(rejection.RawValue).IsEqualTo("abc");
        await Assert.That(rejection.Lines).IsEquivalentTo([3L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task OneBadValue_IsSkipped_FromFileAndStream()
    {
        var path = Path.Combine(Path.GetTempPath(), $"netcsv-skip-{Guid.NewGuid():N}.csv");
        File.WriteAllText(path, OneBadValue);
        try
        {
            var fileReport = new CsvReadReport();
            await Assert.That(ReadCsv.FromFile<Row>(WithHeader, path, fileReport, Skip).Select(r => r.Id)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
            await Assert.That((fileReport.RowsRead, fileReport.RowsRejected, fileReport.Completed)).IsEqualTo((2L, 1L, true));

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(OneBadValue));
            var streamReport = new CsvReadReport();
            await Assert.That(ReadCsv.FromStream<Row>(WithHeader, stream, streamReport, Skip).Select(r => r.Id)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
            await Assert.That((streamReport.RowsRead, streamReport.RowsRejected, streamReport.Completed)).IsEqualTo((2L, 1L, true));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task DefaultStillThrows()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>(WithHeader, OneBadValue).ToList());
        await Assert.That(e.LineNumber).IsEqualTo(3);

        var report = new CsvReadReport();
        e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>(WithHeader, OneBadValue, report).ToList());
        await Assert.That(e.LineNumber).IsEqualTo(3);
        await Assert.That(report.RowsRead).IsEqualTo(1);
        await Assert.That(report.RowsRejected).IsEqualTo(0);
        await Assert.That(report.Completed).IsFalse();
    }

    [Test]
    public async Task DefaultStillThrows_ParseErrors()
    {
        var e = Assert.ThrowsExactly<MissingFieldCsvException>(() => ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n")));
        await Assert.That(e.LineNumber).IsEqualTo(3);

        var report = new CsvReadReport();
        Assert.ThrowsExactly<MissingFieldCsvException>(() => ReadAll(ReadCsv.FromString(WithHeader, "a,b\n1,2\n3\n4,5\n", report)));
        await Assert.That(report.RowsRead).IsEqualTo(1);
        await Assert.That(report.Completed).IsFalse();
    }

    // A value out of range for its type (OverflowException) is a conversion error like any other

    private const string OutOfRange = "A;B\n1;x\n99999999999;y\n3;z\n";
    private static readonly CsvDialect Semicolon = new(Delimiter: ';', HasHeaders: true);

    private record OverflowRow(int A, string B);

    private static async Task AssertOverflowRejected(CsvReadReport report)
    {
        await Assert.That(report.RowsRead).IsEqualTo(2);
        await Assert.That(report.RowsRejected).IsEqualTo(1);
        await Assert.That(report.Completed).IsTrue();
        var rejection = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(rejection.Reason).IsEqualTo(CsvRejectionReason.Conversion);
        await Assert.That(rejection.ColumnName).IsEqualTo("A");
        await Assert.That(rejection.Lines).IsEquivalentTo([3L], CollectionOrdering.Matching);
        await Assert.That(rejection.RawValue).IsEqualTo("99999999999");
    }

    [Test]
    public async Task Overflow_IsSkipped_TypedReading()
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<OverflowRow>(Semicolon, OutOfRange, report, Skip).ToList();

        await Assert.That(rows).IsEquivalentTo([new OverflowRow(1, "x"), new OverflowRow(3, "z")], CollectionOrdering.Matching);
        await AssertOverflowRejected(report);
    }

    [Test]
    public async Task Overflow_StillThrowsByDefault_WithLineAndColumn()
    {
        var rows = ReadCsv.FromString<OverflowRow>(Semicolon, OutOfRange);
        using var enumerator = rows.GetEnumerator();
        await Assert.That(enumerator.MoveNext()).IsTrue();

        var e = Assert.ThrowsExactly<CsvConversionException>(() => enumerator.MoveNext());
        await Assert.That(e.InnerException).IsTypeOf<OverflowException>();
        await Assert.That(e.LineNumber).IsEqualTo(3);
        await Assert.That(e.ColumnName).IsEqualTo("A");
        await Assert.That(e.RawValue).IsEqualTo("99999999999");
        await Assert.That(e.TargetType).IsEqualTo(typeof(int));
    }

    [Test]
    public async Task Overflow_IsSkipped_DataReaderWithSchema()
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

        await Assert.That(rows).IsEquivalentTo([(1, "x"), (3, "z")], CollectionOrdering.Matching);
        await AssertOverflowRejected(report);
    }

    [Test]
    public async Task Overflow_IsSkipped_DataReaderWithoutSchema_AsEnumerable()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(Semicolon, OutOfRange, report, behaviour: Skip);

        await Assert.That(reader.AsEnumerable<OverflowRow>().Select(r => r.A)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
        await Assert.That(report.RowsRejected).IsEqualTo(1);
        var rejection = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That((rejection.Reason, rejection.ColumnName, rejection.RawValue)).IsEqualTo((CsvRejectionReason.Conversion, "A", "99999999999"));
        await Assert.That(rejection.Lines).IsEquivalentTo([3L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Overflow_IsSkipped_DataReaderWithSchema_AsEnumerable()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(Semicolon, OutOfRange, report, Schema.From<OverflowRow>(), Skip);

        await Assert.That(reader.AsEnumerable<OverflowRow>().Select(r => r.A)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
        await AssertOverflowRejected(report);
    }

    [Test]
    public async Task Overflow_IsSkipped_DataReaderWithSchema_AsEnumerableOfType()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(Semicolon, OutOfRange, report, Schema.From<OverflowRow>(), Skip);

        await Assert.That(reader.AsEnumerable(typeof(OverflowRow)).Cast<OverflowRow>().Select(r => r.A)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
        await AssertOverflowRejected(report);
    }

    // Data reader

    [Test]
    public async Task DataReaderWithSchema_SkipsRowWithBadValue_InRead()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>(), Skip);

        var ids = new List<int>();
        while (reader.Read())
        {
            ids.Add(reader.GetInt32(0));
            await Assert.That(reader.GetValue(1)).IsTypeOf<int>();
        }

        await Assert.That(ids).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
        await Assert.That((report.RowsRead, report.RowsRejected)).IsEqualTo((2L, 1L));
        await Assert.That((await Assert.That(report.Rejections).HasSingleItem()).RawValue).IsEqualTo("abc");
    }

    [Test]
    public async Task DataReaderWithSchema_DefaultStillThrowsInTheGetter()
    {
        // Without Skip, Read() does not convert: the getter throws, as before, with or without a report.
        foreach (var report in new[] { null, new CsvReadReport() })
        {
            using var reader = report is null
                ? ReadCsv.FromString(WithHeader, OneBadValue, Schema.From<Row>())
                : ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>());
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(reader.GetInt32(0)).IsEqualTo(2);
            Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(reader.Read()).IsFalse();
        }
    }

    [Test]
    public async Task DataReaderWithoutSchema_AsEnumerable_SkipsAndCountsOnce()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, report, behaviour: Skip);

        var rows = reader.AsEnumerable<Row>().ToList();

        await Assert.That(rows.Select(r => r.Id)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
        await Assert.That(report.RowsRead).IsEqualTo(2);
        await Assert.That(report.RowsRejected).IsEqualTo(1);
        await Assert.That(report.RowsRead + report.RowsRejected).IsEqualTo(3);
        // Without a schema the reader keeps text statistics; the rejected row is not counted in them.
        await Assert.That(report.Columns.Single(c => c.Name == "Age").NonEmpty).IsEqualTo(2);
    }

    [Test]
    public async Task DataReaderWithSchema_AsEnumerable_Skips()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>(), Skip);

        await Assert.That(reader.AsEnumerable<Row>().Select(r => r.Id)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
        await Assert.That((report.RowsRead, report.RowsRejected, report.Completed)).IsEqualTo((2L, 1L, true));
    }

    [Test]
    public async Task DataReaderWithSchema_AsEnumerableOfType_Skips()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>(), Skip);

        var rows = reader.AsEnumerable(typeof(Row)).Cast<Row>().ToList();

        await Assert.That(rows.Select(r => r.Id)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
        await Assert.That((report.RowsRead, report.RowsRejected, report.Completed)).IsEqualTo((2L, 1L, true));
    }

    [Test]
    public async Task DataReaderWithoutSchema_Skip_CannotCatchConversionErrors_TheGetterThrows()
    {
        // Without a schema the reader does not know the types, so Read() cannot reject the row.
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, new CsvReadReport(), behaviour: Skip);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetString(1)).IsEqualTo("abc");
        Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
    }

    [Test]
    public void DataReaderWithoutSchema_AsEnumerable_WithoutSkip_Throws()
    {
        using var reader = ReadCsv.FromString(WithHeader, OneBadValue, new CsvReadReport());
        Assert.ThrowsExactly<CsvConversionException>(() => reader.AsEnumerable<Row>().ToList());
    }

    [Test]
    public async Task LegacyOverload_AcceptsSkipBehaviour()
    {
        var rows = ReadCsv.FromString<Row>(OneBadValue, hasHeaders: true, behaviour: Skip).ToList();
        await Assert.That(rows.Select(r => r.Id)).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
    }
}
