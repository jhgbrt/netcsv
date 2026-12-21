#nullable enable
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Net.Code.Csv.Playground;
using Net.Code.Csv.Tool.Cli;

namespace Net.Code.Csv.Tests.Unit.Playground;

public class CsvPlaygroundTests
{
    private static readonly IReadOnlyDictionary<int, ColumnFilter> NoFilters = new Dictionary<int, ColumnFilter>();

    private static Task<CsvPlayground> Load(string text, DialectOverrides? overrides = null, PlaygroundLimits? limits = null)
        => CsvPlayground.LoadAsync(PlaygroundInput.FromText(text, limits), overrides, limits);

    private static Task<CsvPlayground> LoadFile(string name, string text, DialectOverrides? overrides = null)
        => CsvPlayground.LoadAsync(PlaygroundInput.FromFile(name, new UTF8Encoding(false).GetBytes(text)), overrides);

    private static string[] Column(CsvPlayground playground, IEnumerable<int> rows, int column)
        => [.. rows.Select(row => playground.Store.Text(row, column))];

    [Test]
    public async Task PastedText_ShowsItsColumnsAndRows()
    {
        var playground = await Load("a,b\n1,2\n");

        await Assert.That(playground.Error).IsNull();
        await Assert.That(playground.Store.Headers).IsEquivalentTo(["a", "b"], CollectionOrdering.Matching);
        await Assert.That(playground.Columns.Select(c => c.Name)).IsEquivalentTo(["a", "b"], CollectionOrdering.Matching);
        await Assert.That(playground.Store.RowCount).IsEqualTo(1);
        await Assert.That(playground.Store.Text(0, 0)).IsEqualTo("1");
        await Assert.That(playground.Store.Text(0, 1)).IsEqualTo("2");
    }

    [Test]
    public async Task DroppedSemicolonFileWithHeader_ShowsHeaderNamesAndRows()
    {
        var playground = await LoadFile("people.csv", "Name;City\nJan;Gent\nPiet;Brugge\n");

        await Assert.That(playground.Dialect!.Delimiter).IsEqualTo(';');
        await Assert.That(playground.Dialect.HasHeaders).IsTrue();
        await Assert.That(playground.Store.Headers).IsEquivalentTo(["Name", "City"], CollectionOrdering.Matching);
        await Assert.That(playground.Store.RowCount).IsEqualTo(2);
        await Assert.That(playground.Store.Text(1, 0)).IsEqualTo("Piet");
        await Assert.That(playground.Store.Text(1, 1)).IsEqualTo("Brugge");
    }

    [Test]
    public async Task LineNumbers_AreTheLinesTheLibraryReports()
    {
        const string text = "Id,Note\n1,\"two\nlines\"\n2,plain\n3,\"x\"\n";
        var playground = await Load(text);

        var expected = new List<long>();
        using (var reader = ReadCsv.FromString(playground.Dialect!, text))
        {
            while (reader.Read())
            {
                expected.Add(reader.GetLineNumber());
            }
        }

        await Assert.That(playground.Store.RowCount).IsEqualTo(3);
        await Assert.That(playground.Store.Text(0, 1)).IsEqualTo("two\nlines");
        await Assert.That(Enumerable.Range(0, playground.Store.RowCount).Select(playground.Store.LineNumber)).IsEquivalentTo(expected, CollectionOrdering.Matching);
        // The physical lines where the rows start: the quoted line break counts.
        await Assert.That(expected).IsEquivalentTo([2L, 4L, 5L], CollectionOrdering.Matching);
    }

    [Test]
    public async Task FileLargerThanTheSizeLimit_LoadsWholeLinesUpToTheLimitAndSaysSo()
    {
        var text = "Id,Name\n" + string.Concat(Enumerable.Range(1, 100).Select(i => $"{i},name{i}\n"));
        var limits = new PlaygroundLimits(MaxBytes: 200, MaxRows: 1_000_000);
        var input = PlaygroundInput.FromFile("big.csv", Encoding.UTF8.GetBytes(text), limits: limits);

        var playground = await CsvPlayground.LoadAsync(input, limits: limits);

        await Assert.That(input.Truncated).IsTrue();
        await Assert.That(input.Bytes.Length <= 200).IsTrue();
        await Assert.That(input.Bytes[^1]).IsEqualTo((byte)'\n');
        await Assert.That(playground.Store.RowCount).IsBetween(10, 30);
        var last = playground.Store.RowCount - 1;
        await Assert.That(playground.Store.Text(last, 1)).IsEqualTo($"name{last + 1}");
        await Assert.That(playground.Notices).Contains(n => n.Contains("the rest of the file is not shown", StringComparison.Ordinal));
    }

    [Test]
    public async Task FileCutOffByTheBrowser_DropsTheLineItCutThrough()
    {
        var bytes = Encoding.UTF8.GetBytes("Id,Name\n1,one\n2,two\n3,thr");

        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromFile("part.csv", bytes, totalBytes: 10_000));

        await Assert.That(playground.Store.RowCount).IsEqualTo(2);
        await Assert.That(playground.Notices).HasSingleItem();
    }

    [Test]
    public async Task MoreRowsThanTheRowLimit_LoadsTheLimitAndSaysSo()
    {
        var text = "Id\n" + string.Concat(Enumerable.Range(1, 50).Select(i => $"{i}\n"));

        var playground = await Load(text, limits: new PlaygroundLimits(MaxBytes: 1_000_000, MaxRows: 20));

        await Assert.That(playground.Store.RowCount).IsEqualTo(20);
        await Assert.That(playground.RowsTruncated).IsTrue();
        await Assert.That(playground.Notices).Contains(n => n.Contains("first 20 rows", StringComparison.Ordinal));
    }

    [Test]
    public async Task UnderTheLimits_NoNotice()
    {
        var playground = await Load("a,b\n1,2\n");

        await Assert.That(playground.Notices).IsEmpty();
    }

    [Test]
    public async Task DelimiterChosenByATieBreak_HasMediumConfidence()
    {
        // Every line splits into two fields on ';' and on ','; the numbers decide.
        var playground = await Load("a;1,5\nb;2,5\nc;3,5\n");

        await Assert.That(playground.Dialect!.Delimiter).IsEqualTo(';');
        await Assert.That(playground.Detected!.DelimiterConfidence).IsEqualTo(Confidence.Medium);
        await Assert.That(PlaygroundText.Confidence(playground.Detected.DelimiterConfidence)).IsEqualTo("medium");
    }

    [Test]
    public async Task ChangingTheDelimiter_RebuildsTheSheetAndTheColumnProfiles()
    {
        const string text = "Name,Amount;Code\nJan,12;A\nPiet,15;B\n";
        var detected = await Load(text);
        await Assert.That(detected.Dialect!.Delimiter).IsEqualTo(',');

        var changed = await Load(text, new DialectOverrides(Delimiter: ';'));

        await Assert.That(changed.Dialect!.Delimiter).IsEqualTo(';');
        await Assert.That(changed.Overrides).IsEqualTo(new DialectOverrides(Delimiter: ';'));
        await Assert.That(changed.Store.Headers).IsEquivalentTo(["Name,Amount", "Code"], CollectionOrdering.Matching);
        await Assert.That(changed.Columns.Select(c => c.Name)).IsEquivalentTo(["Name,Amount", "Code"], CollectionOrdering.Matching);
        await Assert.That(changed.Inspection!.DelimiterConfidence).IsEqualTo(Confidence.Given);
        await Assert.That(changed.Store.Text(0, 0)).IsEqualTo("Jan,12");
    }

    [Test]
    public async Task OverridesThatEqualTheDetectedValues_AreDropped()
    {
        var playground = await Load("a;b\n1;2\n", new DialectOverrides(Delimiter: ';', Quote: "\"", DecimalSeparator: '.'));

        await Assert.That(playground.Overrides.IsEmpty).IsTrue();
    }

    [Test]
    public async Task SortByDecimalWithDecimalComma_OrdersByValue()
    {
        var playground = await Load("Name;Value\na;9\nb;10\nc;2,5\n");
        var value = playground.Columns.Single(c => c.Name == "Value");
        await Assert.That(value.TypeName).IsEqualTo("Decimal");

        var ascending = playground.Query(NoFilters, new SortOrder(value.Index));
        var descending = playground.Query(NoFilters, new SortOrder(value.Index, Descending: true));

        await Assert.That(Column(playground, ascending, value.Index)).IsEquivalentTo(["2,5", "9", "10"], CollectionOrdering.Matching);
        await Assert.That(Column(playground, descending, value.Index)).IsEquivalentTo(["10", "9", "2,5"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Sort_PutsValuesThenValuesThatDoNotFitThenEmptyCells()
    {
        var text = "Id;Value\n" + string.Concat(Enumerable.Range(1, 30).Select(i => $"{i};{i * 3}\n")) + "31;\n32;n/a\n";
        var playground = await Load(text);
        var value = playground.Columns.Single(c => c.Name == "Value");
        await Assert.That(value.TypeName).IsEqualTo("Int32");

        var rows = playground.Query(NoFilters, new SortOrder(value.Index, Descending: true));

        await Assert.That(Column(playground, rows.Take(2), value.Index)).IsEquivalentTo(["90", "87"], CollectionOrdering.Matching);
        await Assert.That(Column(playground, rows.TakeLast(2), value.Index)).IsEquivalentTo(["n/a", ""], CollectionOrdering.Matching);
    }

    [Test]
    public async Task SortText_IgnoresCaseAndKeepsTheFileOrderOfEqualValues()
    {
        var playground = await Load("Name,Id\nbob,1\nAlice,2\nBob,3\nalice,4\n");

        var rows = playground.Query(NoFilters, new SortOrder(0));

        await Assert.That(Column(playground, rows, 0)).IsEquivalentTo(["Alice", "alice", "Bob", "bob"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task DateRangeFilter_KeepsTheRowsInTheRangeAndCountsThem()
    {
        var text = "Id;Date\n" + string.Join("\n", Enumerable.Range(0, 12).Select(m => $"{m + 1};{new DateTime(2024, m + 1, 15):dd/MM/yyyy}")) + "\n";
        var playground = await Load(text);
        var date = playground.Columns.Single(c => c.Name == "Date");
        await Assert.That(date.TypeName).IsEqualTo("DateTime");

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [date.Index] = new(FilterKind.Range, Min: "2024-01-01", Max: "2024-03-31") }, null);

        await Assert.That(Column(playground, rows, date.Index)).IsEquivalentTo(["15/01/2024", "15/02/2024", "15/03/2024"], CollectionOrdering.Matching);
        await Assert.That(PlaygroundText.RowCount(rows.Length, playground.Store.RowCount)).IsEqualTo("3 of 12 rows");
    }

    [Test]
    public async Task DateRangeFilter_TakesInTheWholeLastDay()
    {
        var playground = await Load("Id,At\n1,2024-03-31T18:00:00\n2,2024-04-01T00:00:00\n3,2024-03-30T08:00:00\n");
        await Assert.That(playground.Columns[1].TypeName).IsEqualTo("DateTime");

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [1] = new(FilterKind.Range, Max: "2024-03-31") }, null);

        await Assert.That(Column(playground, rows, 0)).IsEquivalentTo(["1", "3"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task NumberRangeFilter_AcceptsBoundsAsInTheFile()
    {
        var playground = await Load("Name;Value\na;9\nb;10\nc;2,5\nd;7,5\n");

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [1] = new(FilterKind.Range, Min: "2,5", Max: "9") }, new SortOrder(1));

        await Assert.That(Column(playground, rows, 1)).IsEquivalentTo(["2,5", "7,5", "9"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task DoesNotFitFilter_KeepsOnlyValuesThatDoNotConvert()
    {
        var text = "Id,Count\n" + string.Concat(Enumerable.Range(1, 40).Select(i => $"{i},{i}\n")) + "41,many\n42,\n43,1x\n";
        var playground = await Load(text);
        var count = playground.Columns.Single(c => c.Name == "Count");
        await Assert.That(count.TypeName).IsEqualTo("Int32");

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [count.Index] = new(FilterKind.DoesNotFit) }, null);

        await Assert.That(Column(playground, rows, count.Index)).IsEquivalentTo(["many", "1x"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task FiltersOnSeveralColumns_CombineWithAnd()
    {
        var playground = await Load("Name,Active,Note\nJan,true,x\nJanine,false,\nPiet,true,\nJanneke,true,\n");

        var rows = playground.Query(new Dictionary<int, ColumnFilter>
        {
            [0] = new(FilterKind.Contains, Text: "jan"),
            [1] = new(FilterKind.True),
            [2] = new(FilterKind.Empty),
        }, null);

        await Assert.That(Column(playground, rows, 0)).IsEquivalentTo(["Janneke"], CollectionOrdering.Matching);
        await Assert.That(Column(playground, playground.Query(new Dictionary<int, ColumnFilter> { [0] = new(FilterKind.Equals, Text: "JAN") }, null), 0)).IsEquivalentTo(["Jan"], CollectionOrdering.Matching);
        await Assert.That(Column(playground, playground.Query(new Dictionary<int, ColumnFilter> { [1] = new(FilterKind.False) }, null), 0)).IsEquivalentTo(["Janine"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Problems_ListAnomaliesAndRejectedRowsWithTheirLines()
    {
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("orders"));
        await Assert.That(playground.Error).IsNull();

        var problems = await playground.ReadProblemsAsync();

        var amount = problems.Items.First(p => p.Source == ProblemSource.Read && p.ColumnName == "Amount");
        await Assert.That(amount.Reason).IsEqualTo("Conversion");
        await Assert.That(amount.Value).IsEqualTo("n/a");
        await Assert.That(amount.ColumnIndex).IsEqualTo(playground.Columns.Single(c => c.Name == "Amount").Index);
        await Assert.That(playground.Store.Text(playground.Store.FindRow(amount.LineNumber), amount.ColumnIndex!.Value)).IsEqualTo("n/a");

        var missing = problems.Items.Single(p => p.Reason == "MissingField");
        await Assert.That(playground.Store.Text(playground.Store.FindRow(missing.LineNumber), 0)).IsEqualTo("1026");
        await Assert.That(problems.Items).Contains(p => p.Source == ProblemSource.Inspection && p.Reason == "FieldCount");
        await Assert.That(problems.RowsRejected >= 3).IsTrue();
        await Assert.That(problems.Items.Select(p => p.LineNumber)).IsEquivalentTo(problems.Items.OrderBy(p => p.LineNumber).Select(p => p.LineNumber), CollectionOrdering.Matching);
    }

    [Test]
    public async Task JumpToARejectedRow_FindsItsRowAndColumn()
    {
        var text = "Id;Amount\n" + string.Concat(Enumerable.Range(1, 1300).Select(i => i == 1203 ? $"{i};oops\n" : $"{i};{i},5\n"));
        var playground = await Load(text);

        var problem = (await playground.ReadProblemsAsync()).Items.Single(p => p.Source == ProblemSource.Read);

        await Assert.That(problem.LineNumber).IsEqualTo(1204);
        var row = playground.Store.FindRow(problem.LineNumber);
        await Assert.That(playground.Store.LineNumber(row)).IsEqualTo(1204);
        await Assert.That(problem.ColumnIndex).IsEqualTo(1);
        await Assert.That(playground.Store.Text(row, problem.ColumnIndex!.Value)).IsEqualTo("oops");
    }

    [Test]
    public async Task CellThatDoesNotConvert_ShowsRawTextNoValueAndTheDecimalCommaHint()
    {
        var text = "Id;Amount\n" + string.Concat(Enumerable.Range(1, 30).Select(i => $"{i};{i}.25\n")) + "31;12,5\n";
        var playground = await Load(text);
        var amount = playground.Columns.Single(c => c.Name == "Amount");
        await Assert.That(amount.TypeName).IsEqualTo("Decimal");
        await Assert.That(playground.Contract!.Dialect!.DecimalSeparator).IsEqualTo(".");

        var details = playground.Details(30, amount.Index);

        await Assert.That(details.Raw).IsEqualTo("12,5");
        await Assert.That(details.State).IsEqualTo(CellState.DoesNotFit);
        await Assert.That(details.Value).IsNull();
        await Assert.That(details.Error).IsNotNull();
        await Assert.That(details.Hint).Contains("decimal separator", StringComparison.Ordinal);
    }

    [Test]
    public async Task CellThatConverts_ShowsTheValue()
    {
        var playground = await Load("Name;Value\na;9\nb;10\nc;2,5\n");

        var details = playground.Details(2, 1);

        await Assert.That(details.State).IsEqualTo(CellState.Value);
        await Assert.That(details.Value).IsEqualTo("2.5");
        await Assert.That(details.Error).IsNull();
        await Assert.That(details.LineNumber).IsEqualTo(4);
    }

    [Test]
    public async Task DecimalOverride_ReadsTheNumbersWithTheOtherSeparator()
    {
        var detected = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("semicolon"));
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("semicolon"), new DialectOverrides(DecimalSeparator: ','));
        var price = playground.Columns.Single(c => c.Name == "Price");

        await Assert.That(detected.Details(0, price.Index).State).IsEqualTo(CellState.Value);
        await Assert.That(playground.Overrides).IsEqualTo(new DialectOverrides(DecimalSeparator: ','));
        await Assert.That(playground.Contract!.Dialect!.DecimalSeparator).IsEqualTo(",");
        await Assert.That(playground.Contract.Dialect.GroupSeparator).IsEqualTo(".");
        await Assert.That(playground.Details(0, price.Index).Raw).IsEqualTo("5.89");
        await Assert.That(playground.Details(0, price.Index).State).IsEqualTo(CellState.DoesNotFit);
    }

    [Test]
    [Arguments("orders")]
    [Arguments("semicolon")]
    [Arguments("windows-1252")]
    public async Task ContractExport_IsByteForByteTheOutputOfNetcsvSchema(string sample)
    {
        var bytes = Samples.Read(sample);
        var path = Path.Combine(Path.GetTempPath(), $"netcsv-playground-{Guid.NewGuid():N}.csv");
        File.WriteAllBytes(path, bytes);
        try
        {
            var stdout = new StringWriter();
            var exitCode = NetcsvCommandLine.Run(["schema", path], stdout, new StringWriter());
            var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromFile(Path.GetFileName(path), bytes));

            await Assert.That(exitCode).IsEqualTo(0);
            await Assert.That(Encoding.UTF8.GetBytes(playground.ContractJson())).IsEquivalentTo(Encoding.UTF8.GetBytes(stdout.ToString()), CollectionOrdering.Matching);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task CSharpExport_IsTheRecordNetcsvSchemaWrites()
    {
        var bytes = Samples.Read("orders");
        var path = Path.Combine(Path.GetTempPath(), $"netcsv-playground-{Guid.NewGuid():N}.csv");
        File.WriteAllBytes(path, bytes);
        try
        {
            var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("orders"));
            var stdout = new StringWriter();
            NetcsvCommandLine.Run(["schema", path, "--csharp", playground.TypeName], stdout, new StringWriter());

            await Assert.That(playground.TypeName).IsEqualTo("Orders");
            await Assert.That(playground.CSharp()).IsEqualTo(stdout.ToString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task ExportFilteredRows_WritesTheHeaderAndTheRowsInSortOrderWithTheDialect()
    {
        var text = "Id;Name;Group\n" + string.Concat(Enumerable.Range(1, 100).Select(i => $"{i};name {i};{(i % 8 == 0 ? "x;y" : "other")}\n"))
            .Replace("x;y", "\"x;y\"", StringComparison.Ordinal);
        var playground = await Load(text);
        await Assert.That(playground.Store.RowCount).IsEqualTo(100);

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [2] = new(FilterKind.Equals, Text: "x;y") }, new SortOrder(0, Descending: true));
        var csv = playground.ExportCsv(rows);

        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        await Assert.That(lines.Length).IsEqualTo(13);
        await Assert.That(lines[0]).IsEqualTo("Id;Name;Group");
        await Assert.That(lines[1]).IsEqualTo("96;name 96;\"x;y\"");
        await Assert.That(lines[^1]).IsEqualTo("8;name 8;\"x;y\"");
        using var reader = ReadCsv.FromString(playground.Dialect!, csv);
        var ids = new List<string>();
        while (reader.Read())
        {
            ids.Add(reader.GetString(0));
        }

        await Assert.That(ids).IsEquivalentTo(Enumerable.Range(1, 12).Reverse().Select(i => (i * 8).ToString(CultureInfo.InvariantCulture)), CollectionOrdering.Matching);
    }

    [Test]
    public async Task ExportWithoutHeader_WritesOnlyTheRows()
    {
        var playground = await Load("1,2\n3,4\n");
        await Assert.That(playground.Dialect!.HasHeaders).IsFalse();

        await Assert.That(playground.ExportCsv([1])).IsEqualTo("3,4\r\n");
    }

    [Test]
    public async Task EmptyInput_GivesAnEmptySheet()
    {
        var playground = await Load(string.Empty);

        await Assert.That(playground.Store.RowCount).IsEqualTo(0);
        await Assert.That((await playground.ReadProblemsAsync()).Items).DoesNotContain(p => p.Source == ProblemSource.Read);
    }

    [Test]
    public async Task FiveHundredThousandRows_LoadIntoTheColumnStoreInReasonableTimeAndMemory()
    {
        var builder = new StringBuilder("Id,Name,Amount,Date\n");
        for (var i = 1; i <= 500_000; i++)
        {
            builder.Append(i).Append(",name ").Append(i).Append(',').Append(i % 1000).Append(".25,2024-01-").Append((i % 28) + 1).Append('\n');
        }

        var bytes = Encoding.UTF8.GetBytes(builder.ToString());
        builder = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var watch = Stopwatch.StartNew();

        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromFile("big.csv", bytes));
        var loaded = watch.Elapsed;
        var sorted = playground.Query(NoFilters, new SortOrder(2, Descending: true));
        var total = watch.Elapsed;
        var after = GC.GetTotalMemory(forceFullCollection: true);
        GC.KeepAlive(playground);

        await Assert.That(playground.Store.RowCount).IsEqualTo(500_000);
        await Assert.That(playground.Store.LineNumber(playground.Store.RowCount - 1)).IsEqualTo(500_001);
        await Assert.That(playground.Store.Text(sorted[0], 2)).IsEqualTo("999.25");
        await Assert.That(loaded < TimeSpan.FromSeconds(30)).IsTrue().Because($"Loading took {loaded}.");
        await Assert.That(after - before < 200L * 1024 * 1024).IsTrue().Because($"The playground holds {(after - before) / (1024 * 1024)} MB.");
        Console.WriteLine($"500 000 rows ({bytes.Length / (1024 * 1024)} MB): loaded in {loaded.TotalSeconds:0.00} s, sorted by Amount after {total.TotalSeconds:0.00} s, {(after - before) / (1024 * 1024)} MB held.");
    }
}
