using System.Data;
using System.IO;
using System.Text;
using System.Threading.Tasks;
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

    [Test]
    public async Task CleanFile_IsCountedAndCompleted()
    {
        var report = new CsvReadReport();
        Drain(ReadCsv.FromString(WithHeader, Clean, report));

        await Assert.That(report.RowsRead).IsEqualTo(2);
        await Assert.That(report.RowsRejected).IsEqualTo(0);
        await Assert.That(report.Completed).IsTrue();
        await Assert.That(report.Rejections).IsEmpty();
    }

    [Test]
    public async Task ReaderDisposedEarly_IsNotCompleted()
    {
        var report = new CsvReadReport();
        using (var reader = ReadCsv.FromString(WithHeader, Clean, report))
        {
            await Assert.That(reader.Read()).IsTrue();
        }

        await Assert.That(report.RowsRead).IsEqualTo(1);
        await Assert.That(report.Completed).IsFalse();
    }

    [Test]
    public async Task TypedEnumerationStoppedEarly_IsNotCompleted()
    {
        var report = new CsvReadReport();
        var first = ReadCsv.FromString<Payment>(WithHeader, Clean, report).First();

        await Assert.That(first.Id).IsEqualTo(1);
        await Assert.That(report.RowsRead).IsEqualTo(1);
        await Assert.That(report.Completed).IsFalse();
    }

    [Test]
    public async Task TypedReading_StopsAtTheFirstResultSet_AndIsCompleted()
    {
        var report = new CsvReadReport();
        var behaviour = CsvBehaviour.Default with { EmptyLineAction = EmptyLineAction.NextResult };
        var rows = ReadCsv.FromString<Payment>(WithHeader, "Id,Amount\n1,2\n\nX\ny\n", report, behaviour).ToList();

        await Assert.That(rows).HasSingleItem();
        await Assert.That(report.RowsRead).IsEqualTo(1);
        await Assert.That(report.Completed).IsTrue();
    }

    // Overloads

    [Test]
    public async Task Overloads_FileStreamAndString_FillTheReport()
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

            foreach (var r in reports)
            {
                await Assert.That((r.RowsRead, r.RowsRejected, r.Completed)).IsEqualTo((2L, 0L, true));
                await Assert.That(r.Columns.Select(c => c.Name)).IsEquivalentTo(["Id", "Amount"], CollectionOrdering.Matching);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void Overloads_RejectNullArguments()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ReadCsv.FromString(WithHeader, Clean, (CsvReadReport)null));
        Assert.ThrowsExactly<ArgumentNullException>(() => ReadCsv.FromString<Payment>(WithHeader, Clean, (CsvReadReport)null));
        Assert.ThrowsExactly<ArgumentNullException>(() => ReadCsv.FromString(null, Clean, new CsvReadReport()));
        Assert.ThrowsExactly<ArgumentNullException>(() => ReadCsv.FromStream(WithHeader, null, new CsvReadReport()));
    }

    [Test]
    public async Task Dialect_IsUsed()
    {
        var report = new CsvReadReport();
        var dialect = new CsvDialect(Delimiter: ';', HasHeaders: true, Culture: new System.Globalization.CultureInfo("nl-BE"));
        var rows = ReadCsv.FromString<Payment>(dialect, "Id;Amount\n1;1,5\n", report).ToList();

        await Assert.That(rows.Single().Amount).IsEqualTo(1.5m);
        await Assert.That(report.Columns[1].Max).IsEqualTo(1.5m);
    }

    // Group rejections

    [Test]
    public async Task RepeatedConversionFailures_AreGrouped()
    {
        var input = new StringBuilder("Id,Age\n");
        for (var line = 2; line <= 13; line++)
        {
            input.Append(line).Append(',').Append(line is 3 or 8 or 12 ? "n/a" : "1").Append('\n');
        }

        var report = new CsvReadReport();
        var rows = ReadCsv.FromString<Row>(WithHeader, input.ToString(), report, Skip).ToList();

        await Assert.That(rows.Count).IsEqualTo(9);
        var group = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(group.Reason).IsEqualTo(CsvRejectionReason.Conversion);
        await Assert.That(group.ColumnName).IsEqualTo("Age");
        await Assert.That(group.Count).IsEqualTo(3);
        await Assert.That(group.Lines).IsEquivalentTo([3L, 8L, 12L], CollectionOrdering.Matching);
        await Assert.That(group.RawValue).IsEqualTo("n/a");
    }

    [Test]
    public async Task Group_KeepsTheFirstFiveLines()
    {
        var input = "Id,Age\n" + string.Concat(Enumerable.Range(1, 7).Select(i => $"{i},x{i}\n"));
        var report = new CsvReadReport();
        await Assert.That(ReadCsv.FromString<Row>(WithHeader, input, report, Skip)).IsEmpty();

        var group = await Assert.That(report.Rejections).HasSingleItem();
        await Assert.That(group.Count).IsEqualTo(7);
        await Assert.That(group.Lines).IsEquivalentTo([2L, 3L, 4L, 5L, 6L], CollectionOrdering.Matching);
        await Assert.That(group.RawValue).IsEqualTo("x1");
        await Assert.That(report.RowsRejected).IsEqualTo(7);
    }

    [Test]
    public async Task Groups_AreByReasonAndColumn_InOrderOfFirstSight()
    {
        var input = "Id,Age\nx,1\n1\n2,y\n3,z\nw,2\n";
        var report = new CsvReadReport();
        await Assert.That(ReadCsv.FromString<Row>(WithHeader, input, report, Skip)).IsEmpty();

        await Assert.That(report.Rejections.Select(r => $"{r.Reason} {r.ColumnName} {string.Join(",", r.Lines)}")).IsEquivalentTo(["Conversion Id 2,6", "MissingField Age 3", "Conversion Age 4,5"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Rejection_KeepsTheHint()
    {
        var report = new CsvReadReport();
        await Assert.That(ReadCsv.FromString<Payment>(WithHeader, "Id,Amount\n1,\"1.234,56\"\n", report, Skip)).IsEmpty();
        await Assert.That((await Assert.That(report.Rejections).HasSingleItem()).Hint).Contains("culture");
    }

    // Column statistics

    [Test]
    public async Task DecimalColumn_WithSchema()
    {
        var schema = new CsvSchemaBuilder().AddInt32("Id").AddDecimal("Amount", allowNull: true).Schema;
        var report = new CsvReadReport();
        Drain(ReadCsv.FromString(WithHeader, "Id,Amount\n1,-12.50\n2,\n3,8431.00\n", report, schema));

        var amount = report.Columns[1];
        await Assert.That(amount.Name).IsEqualTo("Amount");
        await Assert.That(amount.Type).IsEqualTo(typeof(decimal));
        await Assert.That(amount.NonEmpty).IsEqualTo(2);
        await Assert.That(amount.Empty).IsEqualTo(1);
        await Assert.That(amount.Min).IsEqualTo(-12.50m);
        await Assert.That(amount.Max).IsEqualTo(8431.00m);
        await Assert.That(amount.MaxLength).IsNull();
    }

    [Test]
    public async Task DecimalColumn_Typed()
    {
        var report = new CsvReadReport();
        _ = ReadCsv.FromString<Payment>(WithHeader, "Id,Amount\n1,-12.50\n2,\n3,8431.00\n", report).ToList();

        var amount = report.Columns[1];
        await Assert.That((amount.NonEmpty, amount.Empty)).IsEqualTo((2L, 1L));
        await Assert.That(amount.Min).IsEqualTo(-12.50m);
        await Assert.That(amount.Max).IsEqualTo(8431.00m);
        await Assert.That(((int)report.Columns[0].Min, (int)report.Columns[0].Max)).IsEqualTo((1, 3));
    }

    [Test]
    public async Task DateAndTextColumns_Typed()
    {
        var report = new CsvReadReport();
        var input = "Name,Born,Score\nAnn,1990-05-01,\nBartholomew,1975-03-14,7\n,2001-12-31,3\n";
        _ = ReadCsv.FromString<Person>(WithHeader, input, report).ToList();

        var (name, born, score) = (report.Columns[0], report.Columns[1], report.Columns[2]);
        await Assert.That((name.NonEmpty, name.Empty, name.MaxLength.Value)).IsEqualTo((2L, 1L, 11));
        await Assert.That(name.Min).IsNull();
        await Assert.That(born.Min).IsEqualTo(new DateTime(1975, 3, 14));
        await Assert.That(born.Max).IsEqualTo(new DateTime(2001, 12, 31));
        await Assert.That((score.NonEmpty, score.Empty, (int)score.Min, (int)score.Max)).IsEqualTo((2L, 1L, 3, 7));
    }

    [Test]
    public async Task WithoutSchema_ColumnsAreText()
    {
        var report = new CsvReadReport();
        Drain(ReadCsv.FromString(WithHeader, "Id,Amount\n1,-12.50\n2,\n3,8431.00\n", report));

        var amount = report.Columns[1];
        await Assert.That(amount.Type).IsEqualTo(typeof(string));
        await Assert.That((amount.NonEmpty, amount.Empty, amount.MaxLength.Value)).IsEqualTo((2L, 1L, 7));
        await Assert.That(amount.Min).IsNull();
    }

    [Test]
    public async Task RejectedRows_AreNotCounted()
    {
        var report = new CsvReadReport();
        using var reader = ReadCsv.FromString(WithHeader, "Id,Age\n1,42\n2,abc\n3,999\n", report, Schema.From<Row>(), Skip);
        Drain(reader);

        var age = report.Columns[1];
        await Assert.That((age.NonEmpty, age.Empty)).IsEqualTo((2L, 0L));
        await Assert.That(((int)age.Min, (int)age.Max)).IsEqualTo((42, 999));
        await Assert.That(report.Columns[0].NonEmpty).IsEqualTo(2);
    }

    [Test]
    public async Task WithReportButThrow_BadValue_IsCountedButHasNoRange()
    {
        var report = new CsvReadReport();
        Drain(ReadCsv.FromString(WithHeader, OneBadValue, report, Schema.From<Row>()));

        var age = report.Columns[1];
        await Assert.That(report.RowsRead).IsEqualTo(3);
        await Assert.That(age.NonEmpty).IsEqualTo(3);
        await Assert.That(((int)age.Min, (int)age.Max)).IsEqualTo((7, 42));
    }

    [Test]
    public async Task MultipleResultSets_HaveTheirOwnColumns()
    {
        var report = new CsvReadReport();
        var behaviour = CsvBehaviour.Default with { EmptyLineAction = EmptyLineAction.NextResult };
        Drain(ReadCsv.FromString(WithHeader, "a,b\n1,2\n\nc\nxyz\n", report, behaviour: behaviour));

        await Assert.That(report.Columns.Select(c => $"{c.ResultSet} {c.Name}")).IsEquivalentTo(["0 a", "0 b", "1 c"], CollectionOrdering.Matching);
        await Assert.That(report.Columns[2].MaxLength).IsEqualTo(3);
        await Assert.That(report.RowsRead).IsEqualTo(2);
        await Assert.That(report.Completed).IsTrue();
        await Assert.That(report.ToString()).Contains("result set 2");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SeveralEmptyLinesBetweenResultSets_AddNoColumns(bool withSchemas)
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

        await Assert.That(report.Columns.Select(c => $"{c.ResultSet} {c.Name}")).IsEquivalentTo(["0 a", "0 b", "1 c", "1 d"], CollectionOrdering.Matching);
        await Assert.That(report.RowsRead).IsEqualTo(2);
    }

    // Text report

    [Test]
    public async Task TextReport_ForOneBadValue()
    {
        var report = new CsvReadReport();
        _ = ReadCsv.FromString<Row>(WithHeader, OneBadValue, report, Skip).ToList();

        var text = report.ToString();
        await Assert.That(text).Contains("rows read 2");
        await Assert.That(text).Contains("rejected 1");
        await Assert.That(text).IsEqualTo("rows read 2, rejected 1, end of input reached\n" +
            "rejections\n" +
            "  conversion error, column 'Age': 1 row, line 3, value 'abc'\n" +
            "columns\n" +
            "  Id   Int32, 2 non-empty, 0 empty, min 1, max 3\n" +
            "  Age  Int32, 2 non-empty, 0 empty, min 7, max 42\n");
    }

    [Test]
    public async Task TextReport_IsDeterministic()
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
            await Assert.That(Run()).IsEqualTo(first);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
        await Assert.That(Run()).IsEqualTo(first);
        await Assert.That(first).Contains("Born   DateTime, 2 non-empty, 0 empty, min 1990-05-01, max 2001-12-31");
        await Assert.That(first).Contains("conversion error, column 'Score': 1 row, line 3, value 'x'");
        await Assert.That(first).Contains("missing field, column 'Born': 1 row, line 5, value 'Eve'");
    }

    [Test]
    public async Task TextReport_ForAnUnfinishedRead_SaysSo()
    {
        var report = new CsvReadReport();
        _ = ReadCsv.FromString<Row>(WithHeader, OneBadValue, report).Take(1).ToList();
        await Assert.That(report.ToString()).StartsWith("rows read 1, rejected 0, stopped before the end of input\n");
    }
}
