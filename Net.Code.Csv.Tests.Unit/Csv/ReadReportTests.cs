using System.Data;
using System.IO;
using System.Text;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// A <see cref="CsvReadReport"/> counts the rows read and rejected, groups rejections by reason and column, and keeps
/// statistics per column; <see cref="CsvReadReport.ToString"/> writes it as text.
/// </summary>
public class ReadReportTests
{
    private const string Clean = "Id,Amount\n1,10.5\n2,11.0\n";
    private const string OneBadValue = "Id,Age\n1,42\n2,abc\n3,7\n";

    private record Row(int Id, int Age);
    private record Payment(int Id, decimal? Amount);
    private record Person(string Name, DateTime Born, int? Score);

    private static readonly CsvDialect WithHeader = new(HasHeaders: true);
    private static readonly CsvBehaviour Skip = CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip };

    private static void Drain(IDataReader reader)
    {
        using (reader)
        {
            do
            {
                while (reader.Read()) { }
            }
            while (reader.NextResult());
        }
    }

    // Count rows

    [Fact]
    public void CleanFile_IsCountedAndCompleted()
    {
        var report = new CsvReadReport();
        Drain(ReadCsv.FromString(WithHeader, Clean, report));

        Assert.Equal(2, report.RowsRead);
        Assert.Equal(0, report.RowsRejected);
        Assert.True(report.Completed);
        Assert.Empty(report.Rejections);
    }

    [Fact]
    public void ReaderDisposedEarly_IsNotCompleted()
    {
        var report = new CsvReadReport();
        using (var reader = ReadCsv.FromString(WithHeader, Clean, report))
        {
            Assert.True(reader.Read());
        }

        Assert.Equal(1, report.RowsRead);
        Assert.False(report.Completed);
    }

    [Fact]
    public void TypedEnumerationStoppedEarly_IsNotCompleted()
    {
        var report = new CsvReadReport();
        var first = ReadCsv.FromString<Payment>(WithHeader, Clean, report).First();

        Assert.Equal(1, first.Id);
        Assert.Equal(1, report.RowsRead);
        Assert.False(report.Completed);
    }

    [Fact]
    public void TypedReading_StopsAtTheFirstResultSet_AndIsCompleted()
    {
        var report = new CsvReadReport();
        var behaviour = CsvBehaviour.Default with { EmptyLineAction = EmptyLineAction.NextResult };
        var rows = ReadCsv.FromString<Payment>(WithHeader, "Id,Amount\n1,2\n\nX\ny\n", report, behaviour).ToList();

        Assert.Single(rows);
        Assert.Equal(1, report.RowsRead);
        Assert.True(report.Completed);
    }

    // Overloads

    [Fact]
    public void Overloads_FileStreamAndString_FillTheReport()
    {
        var path = Path.Combine(Path.GetTempPath(), $"netcsv-report-{Guid.NewGuid():N}.csv");
        File.WriteAllText(path, Clean);
        try
        {
            var reports = new List<CsvReadReport>();
            CsvReadReport New() { var r = new CsvReadReport(); reports.Add(r); return r; }
            Stream Stream() => new MemoryStream(Encoding.UTF8.GetBytes(Clean));

            Drain(ReadCsv.FromFile(WithHeader, path, New()));
            using (var s = Stream()) Drain(ReadCsv.FromStream(WithHeader, s, New()));
            Drain(ReadCsv.FromString(WithHeader, Clean, New()));
            _ = ReadCsv.FromFile<Payment>(WithHeader, path, New()).ToList();
            using (var s = Stream()) _ = ReadCsv.FromStream<Payment>(WithHeader, s, New()).ToList();
            _ = ReadCsv.FromString<Payment>(WithHeader, Clean, New()).ToList();

            Assert.All(reports, r => Assert.Equal((2L, 0L, true), (r.RowsRead, r.RowsRejected, r.Completed)));
            Assert.All(reports, r => Assert.Equal(["Id", "Amount"], r.Columns.Select(c => c.Name)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Overloads_RejectNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => ReadCsv.FromString(WithHeader, Clean, (CsvReadReport)null));
        Assert.Throws<ArgumentNullException>(() => ReadCsv.FromString<Payment>(WithHeader, Clean, (CsvReadReport)null));
        Assert.Throws<ArgumentNullException>(() => ReadCsv.FromString(null, Clean, new CsvReadReport()));
        Assert.Throws<ArgumentNullException>(() => ReadCsv.FromStream(WithHeader, null, new CsvReadReport()));
    }

    [Fact]
    public void Dialect_IsUsed()
    {
        var report = new CsvReadReport();
        var dialect = new CsvDialect(Delimiter: ';', HasHeaders: true, Culture: new System.Globalization.CultureInfo("nl-BE"));
        var rows = ReadCsv.FromString<Payment>(dialect, "Id;Amount\n1;1,5\n", report).ToList();

        Assert.Equal(1.5m, rows.Single().Amount);
        Assert.Equal(1.5m, report.Columns[1].Max);
    }

    // Group rejections

    [Fact]
    public void RepeatedConversionFailures_AreGrouped()
    {
        var input = new StringBuilder("Id,Age\n");
        for (var line = 2; line <= 13; line++)
        {
            input.Append(line).Append(',').Append(line is 3 or 8 or 12 ? "n/a" : "1").Append('\n');
        }

        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(WithHeader, input.ToString(), report, Skip).ToList();

        Assert.Equal(9, rows.Count);
        var group = Assert.Single(report.Rejections);
        Assert.Equal(CsvRejectionReason.Conversion, group.Reason);
        Assert.Equal("Age", group.ColumnName);
        Assert.Equal(3, group.Count);
        Assert.Equal([3L, 8L, 12L], group.Lines);
        Assert.Equal("n/a", group.RawValue);
    }

    [Fact]
    public void Group_KeepsTheFirstFiveLines()
    {
        var input = "Id,Age\n" + string.Concat(Enumerable.Range(1, 7).Select(i => $"{i},x{i}\n"));
        var report = new CsvReadReport();
        Assert.Empty(ReadCsv.FromString<Row>(WithHeader, input, report, Skip));

        var group = Assert.Single(report.Rejections);
        Assert.Equal(7, group.Count);
        Assert.Equal([2L, 3L, 4L, 5L, 6L], group.Lines);
        Assert.Equal("x1", group.RawValue);
        Assert.Equal(7, report.RowsRejected);
    }

    [Fact]
    public void Groups_AreByReasonAndColumn_InOrderOfFirstSight()
    {
        var input = "Id,Age\nx,1\n1\n2,y\n3,z\nw,2\n";
        var report = new CsvReadReport();
        Assert.Empty(ReadCsv.FromString<Row>(WithHeader, input, report, Skip));

        Assert.Equal(
            ["Conversion Id 2,6", "MissingField Age 3", "Conversion Age 4,5"],
            report.Rejections.Select(r => $"{r.Reason} {r.ColumnName} {string.Join(",", r.Lines)}"));
    }

    [Fact]
    public void Rejection_KeepsTheHint()
    {
        var report = new CsvReadReport();
        Assert.Empty(ReadCsv.FromString<Payment>(WithHeader, "Id,Amount\n1,\"1.234,56\"\n", report, Skip));
        Assert.Contains("culture", Assert.Single(report.Rejections).Hint);
    }

    // Column statistics

    [Fact]
    public void DecimalColumn_WithSchema()
    {
        var schema = new CsvSchemaBuilder().AddInt32("Id").AddDecimal("Amount", allowNull: true).Schema;
        var report = new CsvReadReport();
        Drain(ReadCsv.FromString(WithHeader, "Id,Amount\n1,-12.50\n2,\n3,8431.00\n", report, schema));

        var amount = report.Columns[1];
        Assert.Equal("Amount", amount.Name);
        Assert.Equal(typeof(decimal), amount.Type);
        Assert.Equal(2, amount.NonEmpty);
        Assert.Equal(1, amount.Empty);
        Assert.Equal(-12.50m, amount.Min);
        Assert.Equal(8431.00m, amount.Max);
        Assert.Null(amount.MaxLength);
    }

    [Fact]
    public void DecimalColumn_Typed()
    {
        var report = new CsvReadReport();
        _ = ReadCsv.FromString<Payment>(WithHeader, "Id,Amount\n1,-12.50\n2,\n3,8431.00\n", report).ToList();

        var amount = report.Columns[1];
        Assert.Equal((2L, 1L), (amount.NonEmpty, amount.Empty));
        Assert.Equal(-12.50m, amount.Min);
        Assert.Equal(8431.00m, amount.Max);
        Assert.Equal((1, 3), ((int)report.Columns[0].Min, (int)report.Columns[0].Max));
    }

    [Fact]
    public void DateAndTextColumns_Typed()
    {
        var report = new CsvReadReport();
        var input = "Name,Born,Score\nAnn,1990-05-01,\nBartholomew,1975-03-14,7\n,2001-12-31,3\n";
        _ = ReadCsv.FromString<Person>(WithHeader, input, report).ToList();

        var (name, born, score) = (report.Columns[0], report.Columns[1], report.Columns[2]);
        Assert.Equal((2L, 1L, 11), (name.NonEmpty, name.Empty, name.MaxLength.Value));
        Assert.Null(name.Min);
        Assert.Equal(new DateTime(1975, 3, 14), born.Min);
        Assert.Equal(new DateTime(2001, 12, 31), born.Max);
        Assert.Equal((2L, 1L, 3, 7), (score.NonEmpty, score.Empty, (int)score.Min, (int)score.Max));
    }

    [Fact]
    public void WithoutSchema_ColumnsAreText()
    {
        var report = new CsvReadReport();
        Drain(ReadCsv.FromString(WithHeader, "Id,Amount\n1,-12.50\n2,\n3,8431.00\n", report));

        var amount = report.Columns[1];
        Assert.Equal(typeof(string), amount.Type);
        Assert.Equal((2L, 1L, 7), (amount.NonEmpty, amount.Empty, amount.MaxLength.Value));
        Assert.Null(amount.Min);
    }

    [Fact]
    public void RejectedRows_AreNotCounted()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, "Id,Age\n1,42\n2,abc\n3,999\n", report, Schema.From<Row>(), Skip);
        Drain(reader);

        var age = report.Columns[1];
        Assert.Equal((2L, 0L), (age.NonEmpty, age.Empty));
        Assert.Equal((42, 999), ((int)age.Min, (int)age.Max));
        Assert.Equal(2, report.Columns[0].NonEmpty);
    }

    [Fact]
    public void WithReportButThrow_BadValue_IsCountedButHasNoRange()
    {
        var report = new CsvReadReport();
        Drain(ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>()));

        var age = report.Columns[1];
        Assert.Equal(3, report.RowsRead);
        Assert.Equal(3, age.NonEmpty);
        Assert.Equal((7, 42), ((int)age.Min, (int)age.Max));
    }

    [Fact]
    public void MultipleResultSets_HaveTheirOwnColumns()
    {
        var report = new CsvReadReport();
        var behaviour = CsvBehaviour.Default with { EmptyLineAction = EmptyLineAction.NextResult };
        Drain(ReadCsv.FromString(WithHeader, "a,b\n1,2\n\nc\nxyz\n", report, behaviour: behaviour));

        Assert.Equal(["0 a", "0 b", "1 c"], report.Columns.Select(c => $"{c.ResultSet} {c.Name}"));
        Assert.Equal(3, report.Columns[2].MaxLength);
        Assert.Equal(2, report.RowsRead);
        Assert.True(report.Completed);
        Assert.Contains("result set 2", report.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeveralEmptyLinesBetweenResultSets_AddNoColumns(bool withSchemas)
    {
        var report = new CsvReadReport();
        var behaviour = CsvBehaviour.Default with { EmptyLineAction = EmptyLineAction.NextResult };
        var schemas = new[]
        {
            new CsvSchemaBuilder().AddInt32("a").AddInt32("b").Schema,
            new CsvSchemaBuilder().AddInt32("c").AddInt32("d").Schema,
        };
        Drain(withSchemas
            ? ReadCsv.FromString(WithHeader, "a,b\n1,2\n\n\nc,d\n3,4\n", report, schemas, behaviour)
            : ReadCsv.FromString(WithHeader, "a,b\n1,2\n\n\nc,d\n3,4\n", report, behaviour: behaviour));

        Assert.Equal(["0 a", "0 b", "1 c", "1 d"], report.Columns.Select(c => $"{c.ResultSet} {c.Name}"));
        Assert.Equal(2, report.RowsRead);
    }

    // Text report

    [Fact]
    public void TextReport_ForOneBadValue()
    {
        var report = new CsvReadReport();
        _ = ReadCsv.FromString<Row>(WithHeader, OneBadValue, report, Skip).ToList();

        var text = report.ToString();
        Assert.Contains("rows read 2", text);
        Assert.Contains("rejected 1", text);
        Assert.Equal(
            "rows read 2, rejected 1, end of input reached\n" +
            "rejections\n" +
            "  conversion error, column 'Age': 1 row, line 3, value 'abc'\n" +
            "columns\n" +
            "  Id   Int32, 2 non-empty, 0 empty, min 1, max 3\n" +
            "  Age  Int32, 2 non-empty, 0 empty, min 7, max 42\n",
            text);
    }

    [Fact]
    public void TextReport_IsDeterministic()
    {
        const string Input = "Name,Born,Score\nAnn,1990-05-01,\nBob,1975-03-14,x\n,2001-12-31,3\nEve\n";
        string Run()
        {
            var report = new CsvReadReport();
            _ = ReadCsv.FromString<Person>(WithHeader, Input, report, Skip).ToList();
            return report.ToString();
        }

        var first = Run();
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            Assert.Equal(first, Run());
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
        Assert.Equal(first, Run());
        Assert.Contains("Born   DateTime, 2 non-empty, 0 empty, min 1990-05-01, max 2001-12-31", first);
        Assert.Contains("conversion error, column 'Score': 1 row, line 3, value 'x'", first);
        Assert.Contains("missing field, column 'Born': 1 row, line 5, value 'Eve'", first);
    }

    [Fact]
    public void TextReport_ForAnUnfinishedRead_SaysSo()
    {
        var report = new CsvReadReport();
        _ = ReadCsv.FromString<Row>(WithHeader, OneBadValue, report).Take(1).ToList();
        Assert.StartsWith("rows read 1, rejected 0, stopped before the end of input\n", report.ToString());
    }
}
