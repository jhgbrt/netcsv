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

    [Fact]
    public async Task PastedText_ShowsItsColumnsAndRows()
    {
        var playground = await Load("a,b\n1,2\n");

        Assert.Null(playground.Error);
        Assert.Equal(["a", "b"], playground.Store.Headers);
        Assert.Equal(["a", "b"], playground.Columns.Select(c => c.Name));
        Assert.Equal(1, playground.Store.RowCount);
        Assert.Equal("1", playground.Store.Text(0, 0));
        Assert.Equal("2", playground.Store.Text(0, 1));
    }

    [Fact]
    public async Task DroppedSemicolonFileWithHeader_ShowsHeaderNamesAndRows()
    {
        var playground = await LoadFile("people.csv", "Name;City\nJan;Gent\nPiet;Brugge\n");

        Assert.Equal(';', playground.Dialect!.Delimiter);
        Assert.True(playground.Dialect.HasHeaders);
        Assert.Equal(["Name", "City"], playground.Store.Headers);
        Assert.Equal(2, playground.Store.RowCount);
        Assert.Equal("Piet", playground.Store.Text(1, 0));
        Assert.Equal("Brugge", playground.Store.Text(1, 1));
    }

    [Fact]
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

        Assert.Equal(3, playground.Store.RowCount);
        Assert.Equal("two\nlines", playground.Store.Text(0, 1));
        Assert.Equal(expected, Enumerable.Range(0, playground.Store.RowCount).Select(playground.Store.LineNumber));
        // The physical lines where the rows start: the quoted line break counts.
        Assert.Equal([2L, 4L, 5L], expected);
    }

    [Fact]
    public async Task FileLargerThanTheSizeLimit_LoadsWholeLinesUpToTheLimitAndSaysSo()
    {
        var text = "Id,Name\n" + string.Concat(Enumerable.Range(1, 100).Select(i => $"{i},name{i}\n"));
        var limits = new PlaygroundLimits(MaxBytes: 200, MaxRows: 1_000_000);
        var input = PlaygroundInput.FromFile("big.csv", Encoding.UTF8.GetBytes(text), limits: limits);

        var playground = await CsvPlayground.LoadAsync(input, limits: limits);

        Assert.True(input.Truncated);
        Assert.True(input.Bytes.Length <= 200);
        Assert.Equal((byte)'\n', input.Bytes[^1]);
        Assert.InRange(playground.Store.RowCount, 10, 30);
        var last = playground.Store.RowCount - 1;
        Assert.Equal($"name{last + 1}", playground.Store.Text(last, 1));
        Assert.Contains(playground.Notices, n => n.Contains("the rest of the file is not shown", StringComparison.Ordinal));
    }

    [Fact]
    public async Task FileCutOffByTheBrowser_DropsTheLineItCutThrough()
    {
        var bytes = Encoding.UTF8.GetBytes("Id,Name\n1,one\n2,two\n3,thr");

        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromFile("part.csv", bytes, totalBytes: 10_000));

        Assert.Equal(2, playground.Store.RowCount);
        Assert.Single(playground.Notices);
    }

    [Fact]
    public async Task MoreRowsThanTheRowLimit_LoadsTheLimitAndSaysSo()
    {
        var text = "Id\n" + string.Concat(Enumerable.Range(1, 50).Select(i => $"{i}\n"));

        var playground = await Load(text, limits: new PlaygroundLimits(MaxBytes: 1_000_000, MaxRows: 20));

        Assert.Equal(20, playground.Store.RowCount);
        Assert.True(playground.RowsTruncated);
        Assert.Contains(playground.Notices, n => n.Contains("first 20 rows", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UnderTheLimits_NoNotice()
    {
        var playground = await Load("a,b\n1,2\n");

        Assert.Empty(playground.Notices);
    }

    [Fact]
    public async Task DelimiterChosenByATieBreak_HasMediumConfidence()
    {
        // Every line splits into two fields on ';' and on ','; the numbers decide.
        var playground = await Load("a;1,5\nb;2,5\nc;3,5\n");

        Assert.Equal(';', playground.Dialect!.Delimiter);
        Assert.Equal(Confidence.Medium, playground.Detected!.DelimiterConfidence);
        Assert.Equal("medium", PlaygroundText.Confidence(playground.Detected.DelimiterConfidence));
    }

    [Fact]
    public async Task ChangingTheDelimiter_RebuildsTheSheetAndTheColumnProfiles()
    {
        const string text = "Name,Amount;Code\nJan,12;A\nPiet,15;B\n";
        var detected = await Load(text);
        Assert.Equal(',', detected.Dialect!.Delimiter);

        var changed = await Load(text, new DialectOverrides(Delimiter: ';'));

        Assert.Equal(';', changed.Dialect!.Delimiter);
        Assert.Equal(new DialectOverrides(Delimiter: ';'), changed.Overrides);
        Assert.Equal(["Name,Amount", "Code"], changed.Store.Headers);
        Assert.Equal(["Name,Amount", "Code"], changed.Columns.Select(c => c.Name));
        Assert.Equal(Confidence.Given, changed.Inspection!.DelimiterConfidence);
        Assert.Equal("Jan,12", changed.Store.Text(0, 0));
    }

    [Fact]
    public async Task OverridesThatEqualTheDetectedValues_AreDropped()
    {
        var playground = await Load("a;b\n1;2\n", new DialectOverrides(Delimiter: ';', Quote: "\"", DecimalSeparator: '.'));

        Assert.True(playground.Overrides.IsEmpty);
    }

    [Fact]
    public async Task SortByDecimalWithDecimalComma_OrdersByValue()
    {
        var playground = await Load("Name;Value\na;9\nb;10\nc;2,5\n");
        var value = playground.Columns.Single(c => c.Name == "Value");
        Assert.Equal("Decimal", value.TypeName);

        var ascending = playground.Query(NoFilters, new SortOrder(value.Index));
        var descending = playground.Query(NoFilters, new SortOrder(value.Index, Descending: true));

        Assert.Equal(["2,5", "9", "10"], Column(playground, ascending, value.Index));
        Assert.Equal(["10", "9", "2,5"], Column(playground, descending, value.Index));
    }

    [Fact]
    public async Task Sort_PutsValuesThenValuesThatDoNotFitThenEmptyCells()
    {
        var text = "Id;Value\n" + string.Concat(Enumerable.Range(1, 30).Select(i => $"{i};{i * 3}\n")) + "31;\n32;n/a\n";
        var playground = await Load(text);
        var value = playground.Columns.Single(c => c.Name == "Value");
        Assert.Equal("Int32", value.TypeName);

        var rows = playground.Query(NoFilters, new SortOrder(value.Index, Descending: true));

        Assert.Equal(["90", "87"], Column(playground, rows.Take(2), value.Index));
        Assert.Equal(["n/a", ""], Column(playground, rows.TakeLast(2), value.Index));
    }

    [Fact]
    public async Task SortText_IgnoresCaseAndKeepsTheFileOrderOfEqualValues()
    {
        var playground = await Load("Name,Id\nbob,1\nAlice,2\nBob,3\nalice,4\n");

        var rows = playground.Query(NoFilters, new SortOrder(0));

        Assert.Equal(["Alice", "alice", "Bob", "bob"], Column(playground, rows, 0));
    }

    [Fact]
    public async Task DateRangeFilter_KeepsTheRowsInTheRangeAndCountsThem()
    {
        var text = "Id;Date\n" + string.Join("\n", Enumerable.Range(0, 12).Select(m => $"{m + 1};{new DateTime(2024, m + 1, 15):dd/MM/yyyy}")) + "\n";
        var playground = await Load(text);
        var date = playground.Columns.Single(c => c.Name == "Date");
        Assert.Equal("DateTime", date.TypeName);

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [date.Index] = new(FilterKind.Range, Min: "2024-01-01", Max: "2024-03-31") }, null);

        Assert.Equal(["15/01/2024", "15/02/2024", "15/03/2024"], Column(playground, rows, date.Index));
        Assert.Equal("3 of 12 rows", PlaygroundText.RowCount(rows.Length, playground.Store.RowCount));
    }

    [Fact]
    public async Task DateRangeFilter_TakesInTheWholeLastDay()
    {
        var playground = await Load("Id,At\n1,2024-03-31T18:00:00\n2,2024-04-01T00:00:00\n3,2024-03-30T08:00:00\n");
        Assert.Equal("DateTime", playground.Columns[1].TypeName);

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [1] = new(FilterKind.Range, Max: "2024-03-31") }, null);

        Assert.Equal(["1", "3"], Column(playground, rows, 0));
    }

    [Fact]
    public async Task NumberRangeFilter_AcceptsBoundsAsInTheFile()
    {
        var playground = await Load("Name;Value\na;9\nb;10\nc;2,5\nd;7,5\n");

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [1] = new(FilterKind.Range, Min: "2,5", Max: "9") }, new SortOrder(1));

        Assert.Equal(["2,5", "7,5", "9"], Column(playground, rows, 1));
    }

    [Fact]
    public async Task DoesNotFitFilter_KeepsOnlyValuesThatDoNotConvert()
    {
        var text = "Id,Count\n" + string.Concat(Enumerable.Range(1, 40).Select(i => $"{i},{i}\n")) + "41,many\n42,\n43,1x\n";
        var playground = await Load(text);
        var count = playground.Columns.Single(c => c.Name == "Count");
        Assert.Equal("Int32", count.TypeName);

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [count.Index] = new(FilterKind.DoesNotFit) }, null);

        Assert.Equal(["many", "1x"], Column(playground, rows, count.Index));
    }

    [Fact]
    public async Task FiltersOnSeveralColumns_CombineWithAnd()
    {
        var playground = await Load("Name,Active,Note\nJan,true,x\nJanine,false,\nPiet,true,\nJanneke,true,\n");

        var rows = playground.Query(new Dictionary<int, ColumnFilter>
        {
            [0] = new(FilterKind.Contains, Text: "jan"),
            [1] = new(FilterKind.True),
            [2] = new(FilterKind.Empty),
        }, null);

        Assert.Equal(["Janneke"], Column(playground, rows, 0));
        Assert.Equal(["Jan"], Column(playground, playground.Query(new Dictionary<int, ColumnFilter> { [0] = new(FilterKind.Equals, Text: "JAN") }, null), 0));
        Assert.Equal(["Janine"], Column(playground, playground.Query(new Dictionary<int, ColumnFilter> { [1] = new(FilterKind.False) }, null), 0));
    }

    [Fact]
    public async Task Problems_ListAnomaliesAndRejectedRowsWithTheirLines()
    {
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("orders"));
        Assert.Null(playground.Error);

        var problems = await playground.ReadProblemsAsync();

        var amount = problems.Items.First(p => p.Source == ProblemSource.Read && p.ColumnName == "Amount");
        Assert.Equal("Conversion", amount.Reason);
        Assert.Equal("n/a", amount.Value);
        Assert.Equal(playground.Columns.Single(c => c.Name == "Amount").Index, amount.ColumnIndex);
        Assert.Equal("n/a", playground.Store.Text(playground.Store.FindRow(amount.LineNumber), amount.ColumnIndex!.Value));

        var missing = problems.Items.Single(p => p.Reason == "MissingField");
        Assert.Equal("1026", playground.Store.Text(playground.Store.FindRow(missing.LineNumber), 0));
        Assert.Contains(problems.Items, p => p.Source == ProblemSource.Inspection && p.Reason == "FieldCount");
        Assert.True(problems.RowsRejected >= 3);
        Assert.Equal(problems.Items.OrderBy(p => p.LineNumber).Select(p => p.LineNumber), problems.Items.Select(p => p.LineNumber));
    }

    [Fact]
    public async Task JumpToARejectedRow_FindsItsRowAndColumn()
    {
        var text = "Id;Amount\n" + string.Concat(Enumerable.Range(1, 1300).Select(i => i == 1203 ? $"{i};oops\n" : $"{i};{i},5\n"));
        var playground = await Load(text);

        var problem = (await playground.ReadProblemsAsync()).Items.Single(p => p.Source == ProblemSource.Read);

        Assert.Equal(1204, problem.LineNumber);
        var row = playground.Store.FindRow(problem.LineNumber);
        Assert.Equal(1204, playground.Store.LineNumber(row));
        Assert.Equal(1, problem.ColumnIndex);
        Assert.Equal("oops", playground.Store.Text(row, problem.ColumnIndex!.Value));
    }

    [Fact]
    public async Task CellThatDoesNotConvert_ShowsRawTextNoValueAndTheDecimalCommaHint()
    {
        var text = "Id;Amount\n" + string.Concat(Enumerable.Range(1, 30).Select(i => $"{i};{i}.25\n")) + "31;12,5\n";
        var playground = await Load(text);
        var amount = playground.Columns.Single(c => c.Name == "Amount");
        Assert.Equal("Decimal", amount.TypeName);
        Assert.Equal(".", playground.Contract!.Dialect!.DecimalSeparator);

        var details = playground.Details(30, amount.Index);

        Assert.Equal("12,5", details.Raw);
        Assert.Equal(CellState.DoesNotFit, details.State);
        Assert.Null(details.Value);
        Assert.NotNull(details.Error);
        Assert.Contains("decimal separator", details.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CellThatConverts_ShowsTheValue()
    {
        var playground = await Load("Name;Value\na;9\nb;10\nc;2,5\n");

        var details = playground.Details(2, 1);

        Assert.Equal(CellState.Value, details.State);
        Assert.Equal("2.5", details.Value);
        Assert.Null(details.Error);
        Assert.Equal(4, details.LineNumber);
    }

    [Fact]
    public async Task DecimalOverride_ReadsTheNumbersWithTheOtherSeparator()
    {
        var detected = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("semicolon"));
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("semicolon"), new DialectOverrides(DecimalSeparator: ','));
        var price = playground.Columns.Single(c => c.Name == "Price");

        Assert.Equal(CellState.Value, detected.Details(0, price.Index).State);
        Assert.Equal(new DialectOverrides(DecimalSeparator: ','), playground.Overrides);
        Assert.Equal(",", playground.Contract!.Dialect!.DecimalSeparator);
        Assert.Equal(".", playground.Contract.Dialect.GroupSeparator);
        Assert.Equal("5.89", playground.Details(0, price.Index).Raw);
        Assert.Equal(CellState.DoesNotFit, playground.Details(0, price.Index).State);
    }

    [Theory]
    [InlineData("orders")]
    [InlineData("semicolon")]
    [InlineData("windows-1252")]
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

            Assert.Equal(0, exitCode);
            Assert.Equal(Encoding.UTF8.GetBytes(stdout.ToString()), Encoding.UTF8.GetBytes(playground.ContractJson()));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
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

            Assert.Equal("Orders", playground.TypeName);
            Assert.Equal(stdout.ToString(), playground.CSharp());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ExportFilteredRows_WritesTheHeaderAndTheRowsInSortOrderWithTheDialect()
    {
        var text = "Id;Name;Group\n" + string.Concat(Enumerable.Range(1, 100).Select(i => $"{i};name {i};{(i % 8 == 0 ? "x;y" : "other")}\n"))
            .Replace("x;y", "\"x;y\"", StringComparison.Ordinal);
        var playground = await Load(text);
        Assert.Equal(100, playground.Store.RowCount);

        var rows = playground.Query(new Dictionary<int, ColumnFilter> { [2] = new(FilterKind.Equals, Text: "x;y") }, new SortOrder(0, Descending: true));
        var csv = playground.ExportCsv(rows);

        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(13, lines.Length);
        Assert.Equal("Id;Name;Group", lines[0]);
        Assert.Equal("96;name 96;\"x;y\"", lines[1]);
        Assert.Equal("8;name 8;\"x;y\"", lines[^1]);
        using var reader = ReadCsv.FromString(playground.Dialect!, csv);
        var ids = new List<string>();
        while (reader.Read())
        {
            ids.Add(reader.GetString(0));
        }

        Assert.Equal(Enumerable.Range(1, 12).Reverse().Select(i => (i * 8).ToString(CultureInfo.InvariantCulture)), ids);
    }

    [Fact]
    public async Task ExportWithoutHeader_WritesOnlyTheRows()
    {
        var playground = await Load("1,2\n3,4\n");
        Assert.False(playground.Dialect!.HasHeaders);

        Assert.Equal("3,4\r\n", playground.ExportCsv([1]));
    }

    [Fact]
    public async Task EmptyInput_GivesAnEmptySheet()
    {
        var playground = await Load(string.Empty);

        Assert.Equal(0, playground.Store.RowCount);
        Assert.DoesNotContain((await playground.ReadProblemsAsync()).Items, p => p.Source == ProblemSource.Read);
    }

    [Fact]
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

        Assert.Equal(500_000, playground.Store.RowCount);
        Assert.Equal(500_001, playground.Store.LineNumber(playground.Store.RowCount - 1));
        Assert.Equal("999.25", playground.Store.Text(sorted[0], 2));
        Assert.True(loaded < TimeSpan.FromSeconds(30), $"Loading took {loaded}.");
        Assert.True(after - before < 200L * 1024 * 1024, $"The playground holds {(after - before) / (1024 * 1024)} MB.");
        Console.WriteLine($"500 000 rows ({bytes.Length / (1024 * 1024)} MB): loaded in {loaded.TotalSeconds:0.00} s, sorted by Amount after {total.TotalSeconds:0.00} s, {(after - before) / (1024 * 1024)} MB held.");
    }
}
