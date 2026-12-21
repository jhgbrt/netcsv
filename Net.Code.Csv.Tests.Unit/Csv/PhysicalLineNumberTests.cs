using System.Text;
using System.Threading.Tasks;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// Every reported line number is the physical line (from 1) where the record starts, counting line breaks inside
/// quoted fields (count-quoted-line-breaks): GetLineNumber, conversion and parse errors, read-report rejections,
/// result sets and the inspector's anomalies.
/// </summary>
public class PhysicalLineNumberTests
{
    private record Row(int Id, string Note, int Age);

    private static List<long> Lines(string input, bool hasHeaders = false, char escape = '"', EmptyLineAction emptyLineAction = EmptyLineAction.Skip)
    {
        using var reader = ReadCsv.FromString(input, hasHeaders: hasHeaders, escape: escape, emptyLineAction: emptyLineAction);
        var lines = new List<long>();
        do
        {
            while (reader.Read()) lines.Add(reader.GetLineNumber());
        }
        while (reader.NextResult());
        return lines;
    }

    // GetLineNumber

    [Test]
    public async Task GetLineNumber_QuotedLineBreak_IsCounted()
        => await Assert.That(Lines("1,x\n2,\"two\nlines\"\n3,y\n")).IsEquivalentTo([1L, 2L, 4L], CollectionOrdering.Matching);

    [Test]
    public async Task GetLineNumber_QuotedCrLf_IsCountedOnce()
        => await Assert.That(Lines("1,\"a\r\nb\"\r\n2,c\r\n3,d\r\n")).IsEquivalentTo([1L, 3L, 4L], CollectionOrdering.Matching);

    [Test]
    public async Task GetLineNumber_SeveralLineBreaksInSeveralFields_AreCounted()
        => await Assert.That(Lines("\"a\n\nb\",\"c\nd\",\"e\nf\"\n2,x,y\n")).IsEquivalentTo([1L, 6L], CollectionOrdering.Matching);

    [Test]
    public async Task GetLineNumber_EscapedLineBreak_IsCounted()
        => await Assert.That(Lines("1,\"a\\\nb\"\n2,c\n", escape: '\\')).IsEquivalentTo([1L, 3L], CollectionOrdering.Matching);

    [Test]
    public async Task GetLineNumber_QuotedLineBreakInHeader_IsCounted()
        => await Assert.That(Lines("\"a\nb\",c\n1,2\n3,4\n", hasHeaders: true)).IsEquivalentTo([3L, 4L], CollectionOrdering.Matching);

    [Test]
    public async Task GetLineNumber_WithCommentsAndEmptyLines_CountsEveryPhysicalLine()
        // Lines: 1 a,b  2-3 record  4 (empty)  5 comment  6-7 record  8 record
        => await Assert.That(Lines("a,b\n1,\"x\ny\"\n\n# note\n2,\"p\nq\"\n3,z\n", hasHeaders: true)).IsEquivalentTo([2L, 6L, 8L], CollectionOrdering.Matching);

    [Test]
    public async Task GetLineNumber_SecondResultSet_CountsQuotedLineBreaksOfTheFirst()
        // Lines: 1 a,b  2-3 "1\n1",2  4 (empty)  5 c  6 "3\n3"  8 4
        => await Assert.That(Lines("a,b\n\"1\n1\",2\n\nc\n\"3\n3\"\n4\n", hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult)).IsEquivalentTo([2L, 6L, 8L], CollectionOrdering.Matching);

    // Errors

    [Test]
    public async Task ConversionException_AfterQuotedLineBreak_HasThePhysicalLine()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() =>
            ReadCsv.FromString<Row>("Id,Note,Age\n1,\"x\ny\",42\n2,z,abc\n", hasHeaders: true).ToList());
        await Assert.That(e.LineNumber).IsEqualTo(4);
    }

    [Test]
    public async Task ConversionException_InARecordWithAQuotedLineBreak_HasTheLineWhereTheRecordStarts()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() =>
            ReadCsv.FromString<Row>("Id,Note,Age\n1,\"x\ny\",abc\n", hasHeaders: true).ToList());
        await Assert.That(e.LineNumber).IsEqualTo(2);
    }

    [Test]
    public async Task ConversionException_DataReaderGetter_HasThePhysicalLine()
    {
        using var reader = ReadCsv.FromString("Id,Note,Age\n1,\"x\ny\",42\n2,z,abc\n", hasHeaders: true);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.Read()).IsTrue();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(2));
        await Assert.That(e.LineNumber).IsEqualTo(4);
    }

    [Test]
    public async Task MalformedCsvException_AfterQuotedLineBreak_HasThePhysicalLine()
    {
        var e = Assert.ThrowsExactly<MalformedCsvException>(() => ReadAll(
            "a,b\n\"x\ny\",1\n\"bad\"q,2\n", QuotesInsideQuotedFieldAction.ThrowException));
        await Assert.That(e.LineNumber).IsEqualTo(4);
    }

    [Test]
    public async Task MalformedCsvException_InARecordWithAQuotedLineBreak_HasTheLineWhereTheRecordStarts()
    {
        var e = Assert.ThrowsExactly<MalformedCsvException>(() => ReadAll(
            "a,b\n1,\"x\ny\"q\n", QuotesInsideQuotedFieldAction.ThrowException));
        await Assert.That(e.LineNumber).IsEqualTo(2);
    }

    [Test]
    public async Task MissingFieldCsvException_AfterQuotedLineBreak_HasThePhysicalLine()
    {
        var e = Assert.ThrowsExactly<MissingFieldCsvException>(() => ReadAll("a,b\n\"x\ny\",1\n3\n", QuotesInsideQuotedFieldAction.Ignore));
        await Assert.That(e.LineNumber).IsEqualTo(4);
    }

    private static void ReadAll(string input, QuotesInsideQuotedFieldAction action)
    {
        using var reader = ReadCsv.FromString(input, hasHeaders: true, quotesInsideQuotedFieldAction: action);
        while (reader.Read())
        {
            for (var i = 0; i < reader.FieldCount; i++) _ = reader.GetValue(i);
        }
    }

    // Read report

    [Test]
    public async Task ReadReport_Rejections_HaveThePhysicalLines()
    {
        // Lines: 1 header, 2-3 Id 1, 4 missing field, 5-6 Id 3 (bad Age), 7 Id 4.
        const string input = "Id,Note,Age\n1,\"x\ny\",42\n2\n3,\"p\nq\",abc\n4,z,7\n";
        var report = new CsvReadReport();
        using (var reader = ReadCsv.FromString(new CsvDialect(HasHeaders: true), input, report,
            Schema.From<Row>(), CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip, MissingFieldAction = MissingFieldAction.ParseError }))
        {
            while (reader.Read()) { }
        }

        await Assert.That(report.Rejections.Single(r => r.Reason == CsvRejectionReason.MissingField).Lines).IsEquivalentTo([4L], CollectionOrdering.Matching);
        await Assert.That(report.Rejections.Single(r => r.Reason == CsvRejectionReason.Conversion).Lines).IsEquivalentTo([5L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ReadReport_TypedReading_RejectionHasThePhysicalLine()
    {
        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(new CsvDialect(HasHeaders: true), "Id,Note,Age\n1,\"x\ny\",42\n2,z,abc\n3,w,7\n", report,
            CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip }).ToList();

        await Assert.That(rows.Count).IsEqualTo(2);
        await Assert.That((await Assert.That(report.Rejections).HasSingleItem()).Lines).IsEquivalentTo([4L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ReadReport_SecondResultSet_RejectionHasThePhysicalLine()
    {
        // Lines: 1 a,b  2-3 "1\n1",2  4 (empty)  5 c,d  6 missing field.
        var report = new CsvReadReport();
        using (var reader = ReadCsv.FromString(new CsvDialect(HasHeaders: true), "a,b\n\"1\n1\",2\n\nc,d\n3\n", report,
            behaviour: CsvBehaviour.Default with
            {
                InvalidRowAction = InvalidRowAction.Skip,
                MissingFieldAction = MissingFieldAction.ParseError,
                EmptyLineAction = EmptyLineAction.NextResult,
            }))
        {
            do { while (reader.Read()) { } } while (reader.NextResult());
        }

        await Assert.That((await Assert.That(report.Rejections).HasSingleItem()).Lines).IsEquivalentTo([6L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ReadReport_AfterASkippedMalformedLine_CountsItsQuotedLineBreaks()
    {
        // Lines: 1 a,b  2-3 1,"x\ny"q (malformed: skipped up to the line break after q)  4-5 2,"p\nq"  6 3 (missing
        // field)  7 4,5.
        var report = new CsvReadReport();
        var lines = new List<long>();
        using (var reader = ReadCsv.FromString(new CsvDialect(HasHeaders: true), "a,b\n1,\"x\ny\"q\n2,\"p\nq\"\n3\n4,5\n", report,
            behaviour: CsvBehaviour.Default with
            {
                InvalidRowAction = InvalidRowAction.Skip,
                MissingFieldAction = MissingFieldAction.ParseError,
                QuotesInsideQuotedFieldAction = QuotesInsideQuotedFieldAction.ThrowException,
            }))
        {
            while (reader.Read()) lines.Add(reader.GetLineNumber());
        }

        await Assert.That(lines).IsEquivalentTo([4L, 7L], CollectionOrdering.Matching);
        await Assert.That(report.Rejections.Single(r => r.Reason == CsvRejectionReason.MalformedQuote).Lines).IsEquivalentTo([2L], CollectionOrdering.Matching);
        await Assert.That(report.Rejections.Single(r => r.Reason == CsvRejectionReason.MissingField).Lines).IsEquivalentTo([6L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetLineNumber_AfterALineSkippedWithAdvanceToNextLine_CountsItsQuotedLineBreaks()
    {
        // Lines: 1 a,b  2-3 1,"x\ny"q (skipped up to the line break after q)  4-5 2,"p\nq"  6 4,5.
        using var reader = ReadCsv.FromString("a,b\n1,\"x\ny\"q\n2,\"p\nq\"\n4,5\n", hasHeaders: true,
            quotesInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.AdvanceToNextLine);
        var lines = new List<long>();
        while (reader.Read()) lines.Add(reader.GetLineNumber());

        await Assert.That(lines).IsEquivalentTo([4L, 6L], CollectionOrdering.Matching);
    }

    // Inspector

    [Test]
    public async Task Inspector_Anomalies_HaveThePhysicalLines()
    {
        // Lines: 1 header, 2-3 a quoted line break, 4 a short line, 5 a type mismatch.
        var text = "Id,Note,Age\n1,\"x\ny\",42\n2,z\n3,w,abc\n" + string.Concat(Enumerable.Range(4, 40).Select(i => $"{i},n,{i}\n"));
        var inspection = CsvInspector.InspectString(text, new InspectOptions { HasHeaders = true });

        await Assert.That(inspection.Anomalies.Single(a => a.Kind == CsvAnomalyKind.FieldCount).LineNumber).IsEqualTo(4);
        await Assert.That(inspection.Anomalies.Single(a => a.Kind == CsvAnomalyKind.TypeMismatch).LineNumber).IsEqualTo(5);
    }

    [Test]
    public async Task Inspector_MalformedQuote_HasThePhysicalLine()
    {
        var text = "Id,Note\n1,\"x\ny\"\n2,\"bad\"q\n3,z\n";
        var inspection = CsvInspector.InspectString(text, new InspectOptions { HasHeaders = true });

        await Assert.That(inspection.Anomalies.Single(a => a.Kind == CsvAnomalyKind.MalformedQuote).LineNumber).IsEqualTo(4);
    }

    // An oracle independent of the parser: records whose start lines are known by construction, placed so that
    // quoted line breaks fall around the reader's buffer refills (16384 characters).

    public static IEnumerable<(int, bool)> Oracle()
    {
        var data = new List<(int, bool)>();
        foreach (var prefix in new[] { 0, 16384 - 40, 16384 - 7, 16384 - 3, 16384 - 1, 16384, 16384 + 5, 2 * 16384 - 20 })
        {
            data.Add((prefix, false));
            data.Add((prefix, true));
        }
        return data;
    }

    [Test]
    [MethodDataSource(nameof(Oracle))]
    public async Task GetLineNumber_MatchesTheLinesTheInputWasBuiltWith(int prefixLength, bool crlf)
    {
        var random = new Random(prefixLength * 2 + (crlf ? 1 : 0));
        var newline = crlf ? "\r\n" : "\n";
        var sb = new StringBuilder();
        var expected = new List<long>();
        var line = 1L;

        // A comment of about prefixLength characters moves the records across the refill.
        if (prefixLength > 0)
        {
            sb.Append('#').Append('c', Math.Max(0, prefixLength - 1 - newline.Length)).Append(newline);
            line++;
        }

        for (var r = 0; r < 400; r++)
        {
            switch (random.Next(6))
            {
                case 0:
                    sb.Append(newline); // an empty line, skipped
                    line++;
                    continue;
                case 1:
                    sb.Append("# comment").Append(newline);
                    line++;
                    continue;
            }

            expected.Add(line);
            var fields = new List<string>();
            for (var f = 0; f < 3; f++)
            {
                var breaks = random.Next(4) == 0 ? random.Next(1, 4) : 0;
                if (breaks == 0 && random.Next(2) == 0)
                {
                    fields.Add(new string('v', random.Next(0, 30)));
                    continue;
                }
                var value = new StringBuilder("\"");
                for (var b = 0; b < breaks; b++)
                {
                    value.Append('q', random.Next(0, 12)).Append(random.Next(3) == 0 ? "\"\"" : "").Append(newline);
                }
                value.Append('q', random.Next(0, 12)).Append('"');
                fields.Add(value.ToString());
                line += breaks;
            }
            sb.Append(string.Join(",", fields)).Append(newline);
            line++;
        }

        await Assert.That(Lines(sb.ToString())).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }
}
