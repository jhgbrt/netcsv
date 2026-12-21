using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class ParserV2RegressionTests
{
    private const string Sample = """
        First;Last;BirthDate;Quantity;Price
        Kevin;Spacey;1960-07-26;789;3.99
        Mary;Smith;1975-03-14;456;8.95
        """;

    private const string BenchmarkHeader = "First;Last;BirthDate;Quantity;Price";
    private const string BenchmarkRowA = "John;Peters;1970-05-23;123;5.89";
    private const string BenchmarkRowB = "Mary;Smith;1975-03-14;456;8.95";
    private const string BenchmarkTemplate = """
        First;Last;BirthDate;Quantity;Price
        John;Peters;1970-05-23;123;5.89
        Mary;Smith;1975-03-14;456;8.95
        Kevin;Spacey;1960-07-26;789;3.99
        Scott;Tiger;1980-09-15;234;9.99
        Peter;Pan;1990-11-11;567;2.99
        John;Doe;1970-05-23;123;5.89
        Jane;Doe;1975-03-14;456;8.95
        Alice;Doe;1960-07-26;789;3.99
        Bob;Doe;1980-09-15;234;9.99
        Charlie;Doe;1990-11-11;567;2.99
        Ursula;Levy;1970-05-23;123;5.89
        Linda;Levy;1975-03-14;456;8.95
        Eve;Levy;1960-07-26;789;3.99
        Adam;Levy;1980-09-15;234;9.99
        Oscar;Levy;1990-11-11;567;2.99
        Poppy;Smith;1970-05-23;123;5.89
        Sandrine;Smith;1975-03-14;456;8.95
        Prokopis;Smith;1960-07-26;789;3.99
        Sofia;Smith;1980-09-15;234;9.99
        Petros;Smith;1990-11-11;567;2.99
        """;

    private record BenchmarkItem(string First, string Last, DateTime BirthDate, int Quantity, decimal Price);

    [Test]
    public async Task ReadCsv_WithSchema_ShouldParseTypedFields()
    {
        var schema = new CsvSchemaBuilder(CultureInfo.InvariantCulture)
            .AddString("First")
            .AddString("Last")
            .AddDateTime("BirthDate")
            .AddInt32("Quantity")
            .AddDecimal("Price")
            .Schema;

        using var reader = ReadCsv.FromString(Sample, delimiter: ';', hasHeaders: true, schema: schema);

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetDateTime(reader.GetOrdinal("BirthDate"))).IsEqualTo(new DateTime(1960, 7, 26));
        await Assert.That(reader.GetDecimal(reader.GetOrdinal("Price"))).IsEqualTo(3.99m);

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetDateTime(reader.GetOrdinal("BirthDate"))).IsEqualTo(new DateTime(1975, 3, 14));
        await Assert.That(reader.GetDecimal(reader.GetOrdinal("Price"))).IsEqualTo(8.95m);
    }

    [Test]
    public async Task ReadCsv_WithLongLine_WhenParserV2_ShouldNotCorruptEarlyFields()
    {
        var longField = new string('x', 5000);
        var input = $"BirthDate;Blob;Price{Environment.NewLine}1960-07-26;{longField};3.99{Environment.NewLine}";

        var schema = new CsvSchemaBuilder(CultureInfo.InvariantCulture)
            .AddDateTime("BirthDate")
            .AddString("Blob")
            .AddDecimal("Price")
            .Schema;

        using var reader = ReadCsv.FromString(input, delimiter: ';', hasHeaders: true, schema: schema);

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetDateTime(reader.GetOrdinal("BirthDate"))).IsEqualTo(new DateTime(1960, 7, 26));
        await Assert.That(reader.GetString(reader.GetOrdinal("Blob")).Length).IsEqualTo(longField.Length);
        await Assert.That(reader.GetDecimal(reader.GetOrdinal("Price"))).IsEqualTo(3.99m);
    }

    [Test]
    public async Task ReadCsv_WithRepeatedBenchmarkRows_WhenParserV2_ShouldParseAllTypedRecords()
    {
        var builder = new StringBuilder(128 * 1024);
        builder.AppendLine(BenchmarkHeader);
        const int repeatCount = 5000;
        for (var i = 0; i < repeatCount; i++)
        {
            builder.AppendLine(i % 2 == 0 ? BenchmarkRowA : BenchmarkRowB);
        }

        var schema = Schema.From<BenchmarkItem>();
        using var reader = ReadCsv.FromString(builder.ToString(), delimiter: ';', hasHeaders: true, schema: schema);

        decimal total = 0;
        foreach (var item in reader.AsEnumerable<BenchmarkItem>())
        {
            total += item.Price;
        }

        await Assert.That(total > 0).IsTrue();
    }

    [Test]
    public async Task ReadCsv_FromFile_WithBenchmarkRows_WhenParserV2_ShouldParseAllTypedRecords()
    {
        var schema = Schema.From<BenchmarkItem>();
        var tempFile = Path.Combine(Path.GetTempPath(), $"netcodecsv-bench-{Guid.NewGuid():N}.csv");

        try
        {
            var templateLines = BenchmarkTemplate
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.TrimEnd('\r'))
                .ToArray();
            var templateRows = templateLines.Skip(1).ToArray();

            using (var writer = new StreamWriter(tempFile, false, Encoding.UTF8, bufferSize: 32 * 1024))
            {
                writer.WriteLine(templateLines[0]);
                const int repeatCount = 100_000;
                for (var i = 0; i < repeatCount; i++)
                {
                    writer.WriteLine(templateRows[i % templateRows.Length]);
                }
            }

            using var reader = ReadCsv.FromFile(
                tempFile,
                encoding: Encoding.UTF8,
                delimiter: ';',
                hasHeaders: true,
                schema: schema);

            decimal total = 0;
            foreach (var item in reader.AsEnumerable<BenchmarkItem>())
            {
                total += item.Price;
            }

            await Assert.That(total > 0).IsTrue();
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    // BufferedCharReader reads the input in chunks of this size; tests below place
    // interesting characters around this boundary.
    private const int ReaderBufferSize = 16384;
    private const int RawWindow = 32;

    private static string Last32(string s) => s.Length <= RawWindow ? s : s.Substring(s.Length - RawWindow);

    // Builds lines of `fields` unquoted fields (1 or 2) with a total length of exactly `length` chars.
    private static string Filler(int length, int fields)
    {
        if (length == 0)
        {
            return string.Empty;
        }
        var sb = new StringBuilder(length);
        var remaining = length;
        while (remaining > 20)
        {
            sb.Append(fields == 1 ? "0123456789abcde\n" : "0123456,89abcde\n");
            remaining -= 16;
        }
        var n = remaining - 1;
        sb.Append(fields == 1 ? new string('b', n) : "a," + new string('b', n - 2));
        sb.Append('\n');
        // A check of the helper itself, not of the library: the inputs must be exactly as long as asked.
        if (sb.Length != length)
        {
            throw new InvalidOperationException($"Filler made {sb.Length} characters instead of {length}.");
        }

        return sb.ToString();
    }

    private static MalformedCsvException ReadAllExpectingError(Func<System.Data.IDataReader> open)
    {
        // Assert.Throws accepts a subclass (MissingFieldCsvException), as xUnit's Assert.ThrowsAny did.
        return Assert.Throws<MalformedCsvException>(() =>
        {
            using var reader = open();
            do
            {
                while (reader.Read())
                {
                    for (var i = 0; i < reader.FieldCount; i++)
                    {
                        _ = reader.GetValue(i);
                    }
                }
            } while (reader.NextResult());
        });
    }

    public static IEnumerable<int> BoundaryOffsets => new List<int>
    {
        0, 10, 100,
        ReaderBufferSize - 40, ReaderBufferSize - 20, ReaderBufferSize - 3, ReaderBufferSize - 1,
        ReaderBufferSize, ReaderBufferSize + 1, ReaderBufferSize + 2, ReaderBufferSize + 40,
        2 * ReaderBufferSize - 10
    };

    [Test]
    [MethodDataSource(nameof(BoundaryOffsets))]
    public async Task MalformedQuote_RawData_IsLastCharsUpToAndIncludingOffendingChar(int prefixLength)
    {
        var input = Filler(prefixLength, 1) + "\"abc\"x\n";
        var ex = ReadAllExpectingError(() => ReadCsv.FromString(
            input, escape: '\\', quotesInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.ThrowException));

        var end = input.LastIndexOf('x') + 1;
        await Assert.That(ex.RawData).IsEqualTo(Last32(input.Substring(0, end)));
    }

    [Test]
    [MethodDataSource(nameof(BoundaryOffsets))]
    public async Task StrictWhitespaceBeforeQuote_RawData_ExcludesOffendingQuote(int prefixLength)
    {
        var input = Filler(prefixLength, 2) + "a, \"b\"\n";
        var behaviour = Net.Code.Csv.Impl.CsvBehaviour.Strict() with { TrimmingOptions = ValueTrimmingOptions.All };
        var ex = ReadAllExpectingError(() => ReadCsv.FromString(input, behaviour: behaviour));

        var end = input.LastIndexOf(", \"") + 2;
        await Assert.That(ex.RawData).IsEqualTo(Last32(input.Substring(0, end)));
    }

    [Test]
    [MethodDataSource(nameof(BoundaryOffsets))]
    public async Task MissingFieldAtNewLine_RawData_IncludesNewLine(int prefixLength)
    {
        if (prefixLength == 0) prefixLength = 4;
        var input = Filler(prefixLength, 2) + "1\n2,2\n";
        var ex = ReadAllExpectingError(() => ReadCsv.FromString(input));

        await Assert.That(ex).IsTypeOf<MissingFieldCsvException>();
        var end = prefixLength + 2;
        await Assert.That(ex.RawData).IsEqualTo(Last32(input.Substring(0, end)));
    }

    [Test]
    [MethodDataSource(nameof(BoundaryOffsets))]
    public async Task MissingFieldAtEndOfInput_RawData_IsTailOfInput(int prefixLength)
    {
        if (prefixLength == 0) prefixLength = 4;
        var input = Filler(prefixLength, 2) + "1";
        var ex = ReadAllExpectingError(() => ReadCsv.FromString(input));

        await Assert.That(ex).IsTypeOf<MissingFieldCsvException>();
        await Assert.That(ex.RawData).IsEqualTo(Last32(input));
    }

    [Test]
    [Arguments(4)]
    [Arguments(100)]
    [Arguments(ReaderBufferSize - 60)]
    [Arguments(ReaderBufferSize - 20)]
    [Arguments(ReaderBufferSize - 5)]
    [Arguments(ReaderBufferSize - 1)]
    [Arguments(ReaderBufferSize)]
    [Arguments(ReaderBufferSize + 3)]
    public async Task MissingFieldAfterComment_RawData_ExcludesCommentBody(int prefixLength)
    {
        var filler = Filler(prefixLength, 2);
        const string Comment = "#this comment body is longer than the raw window\n";
        var input = filler + Comment + "1\n";
        var ex = ReadAllExpectingError(() => ReadCsv.FromString(input));

        await Assert.That(ex).IsTypeOf<MissingFieldCsvException>();
        await Assert.That(ex.RawData).IsEqualTo(Last32(filler + "#" + "1\n"));
    }

    [Test]
    public async Task MissingFieldAfterCrLfComment_RawData_ExcludesCommentBody()
    {
        var input = "a,b\r\n#c\r\n1\r\n";
        var ex = ReadAllExpectingError(() => ReadCsv.FromString(input));

        await Assert.That(ex).IsTypeOf<MissingFieldCsvException>();
        await Assert.That(ex.RawData).IsEqualTo("a,b\r\n#1\r\n");
    }

    [Test]
    public async Task MissingFieldInSecondResultSet_RawData_StartsAtResultSet()
    {
        var input = "a,b\n1,2\n\nc,d\n3\n";
        var ex = ReadAllExpectingError(() => ReadCsv.FromString(input, hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult));

        await Assert.That(ex).IsTypeOf<MissingFieldCsvException>();
        await Assert.That(ex.RawData).IsEqualTo("c,d\n3\n");
    }

    // Golden-output checks for random inputs that mix quotes, escapes, delimiters, whitespace,
    // comments and line endings, long enough to cross BufferedCharReader refills. The expected
    // results were recorded from the original (V1) parser before it was removed (see
    // ParserV2Golden.txt). Each entry holds the line count, the error (if any) and a hash of
    // the parsed fields. The error line numbers of fuzz:3 and fuzz:43 (and of the skip: entries) were regenerated
    // when line breaks inside quoted fields started to count (count-quoted-line-breaks); the parsed fields did not change.
    private static (List<string[]> Lines, string Error) Parse(string input, Net.Code.Csv.Impl.CsvLayout layout, Net.Code.Csv.Impl.CsvBehaviour behaviour,
        Action<MalformedCsvException, string> onRejected = null)
    {
        var lines = new List<string[]>();
        try
        {
            var text = new StringReader(input);
            var buffered = new Net.Code.Csv.Impl.BufferedCharReader(text);
            var parser = new Net.Code.Csv.Impl.CsvParser(text, buffered, layout, behaviour, onRejected);
            lines.Add(parser.Header.Fields);
            var enumerator = parser.GetEnumerator();
            while (enumerator.MoveNext())
            {
                // Materialize before advancing: a line is only valid until the next MoveNext.
                lines.Add(enumerator.Current.GetStrings());
            }
            return (lines, null);
        }
        catch (MalformedCsvException ex)
        {
            return (lines, $"{ex.GetType().Name} {ex.LineNumber},{ex.FieldNumber},{ex.ColumnNumber}");
        }
    }

    private static string Fingerprint((List<string[]> Lines, string Error) result)
    {
        var sb = new StringBuilder();
        foreach (var line in result.Lines)
        {
            sb.Append(line is null ? "<null>" : string.Join("\u001F", line)).Append('\u001E');
        }
        var hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return $"{result.Lines.Count}\t{result.Error}\t{Convert.ToHexString(hash, 0, 8)}";
    }

    private static readonly Lazy<Dictionary<string, string>> Golden = new(() =>
    {
        using var stream = typeof(ParserV2RegressionTests).Assembly
            .GetManifestResourceStream("Net.Code.Csv.Tests.Unit.Csv.ParserV2Golden.txt");
        using var reader = new StreamReader(stream);
        var golden = new Dictionary<string, string>();
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.Length == 0) continue;
            var tab = line.IndexOf('\t');
            golden.Add(line[..tab], line[(tab + 1)..]);
        }
        return golden;
    });

    private static async Task AssertMatchesGolden(string key, (List<string[]> Lines, string Error) actual)
    {
        await Assert.That(Golden.Value.TryGetValue(key, out var expected)).IsTrue().Because($"No golden entry for '{key}'");
        await Assert.That(Fingerprint(actual)).IsEqualTo(expected);
    }

    private static string RandomCsv(Random random, int length, char[] alphabet)
    {
        var sb = new StringBuilder(length);
        while (sb.Length < length)
        {
            // Mostly runs of plain text so fields get long enough to straddle buffer boundaries.
            if (random.Next(4) == 0)
            {
                sb.Append('x', random.Next(1, 200));
            }
            else
            {
                sb.Append(alphabet[random.Next(alphabet.Length)]);
            }
        }
        return sb.ToString();
    }

    public static IEnumerable<int> FuzzSeeds()
    {
        var data = new List<int>();
        for (var i = 0; i < 60; i++) data.Add(i);
        return data;
    }

    private static (string Input, Net.Code.Csv.Impl.CsvLayout Layout, Net.Code.Csv.Impl.CsvBehaviour Behaviour) FuzzCase(int seed)
    {
        var random = new Random(seed);
        var escape = random.Next(2) == 0 ? '"' : '\\';
        var alphabet = new[] { 'a', 'b', ' ', ' ', '\t', '"', '"', '"', ',', ',', ';', '\n', '\n', '\r', '\\', '#' };
        var length = random.Next(3) == 0 ? random.Next(1, 200) : random.Next(ReaderBufferSize - 500, 3 * ReaderBufferSize);
        var input = RandomCsv(random, length, alphabet);

        var trimming = (ValueTrimmingOptions)random.Next(4);
        var quotesAction = (QuotesInsideQuotedFieldAction)random.Next(3);
        var layout = new Net.Code.Csv.Impl.CsvLayout(Quote: '"', Delimiter: ',', Escape: escape, Comment: '#', HasHeaders: random.Next(2) == 0);
        var behaviour = new Net.Code.Csv.Impl.CsvBehaviour(trimming, MissingFieldAction.ReplaceByEmpty, EmptyLineAction.Skip, quotesAction);
        return (input, layout, behaviour);
    }

    [Test]
    [MethodDataSource(nameof(FuzzSeeds))]
    public async Task RandomInput_MatchesGolden(int seed)
    {
        var (input, layout, behaviour) = FuzzCase(seed);
        await AssertMatchesGolden($"fuzz:{seed}", Parse(input, layout, behaviour));
    }

    // The fuzz cases again, with missing fields as errors, read with InvalidRowAction.Skip. The 'skip:' entries were
    // recorded from the Skip implementation itself (there is no older parser to compare with), so the test also checks
    // the property that makes them right: up to the first bad line, skipping returns exactly what throwing returns,
    // and without bad lines it returns the same lines. The error column gives the number of dropped lines and the first ten as line:field.
    [Test]
    [MethodDataSource(nameof(FuzzSeeds))]
    public async Task RandomInput_WithSkip_DropsOnlyBadLines_AndMatchesGolden(int seed)
    {
        var (input, layout, behaviour) = FuzzCase(seed);
        behaviour = behaviour with { MissingFieldAction = MissingFieldAction.ParseError };

        var thrown = Parse(input, layout, behaviour);
        var rejected = new List<string>();
        var skipped = Parse(input, layout, behaviour with { InvalidRowAction = InvalidRowAction.Skip },
            (e, column) => rejected.Add($"{e.LineNumber}:{e.FieldNumber}"));

        await Assert.That(skipped.Lines.Count >= thrown.Lines.Count).IsTrue();
        for (var i = 0; i < thrown.Lines.Count; i++)
        {
            await Assert.That(skipped.Lines[i]).IsEquivalentTo(thrown.Lines[i], CollectionOrdering.Matching);
        }
        if (thrown.Error is null)
        {
            await Assert.That(rejected).IsEmpty();
            await Assert.That(skipped.Lines.Count).IsEqualTo(thrown.Lines.Count);
        }
        else if (skipped.Error is not null)
        {
            // Only a bad header still throws.
            await Assert.That(skipped.Error).IsEqualTo(thrown.Error);
            await Assert.That(thrown.Lines).IsEmpty();
        }

        var result = (skipped.Lines, skipped.Error ?? (rejected.Count == 0 ? null : $"skipped {rejected.Count}: {string.Join(";", rejected.Take(10))}"));
        await AssertMatchesGolden($"skip:{seed}", result);
    }

    private static readonly string[] BoundaryFields =
    [
        "\"  quoted value  \"",
        "\"ab\"\"cd\"",
        "\"\"\"\"",
        "\"\"",
        "\"multi\nline;\r\nvalue\"",
        "  \"padded\"  ",
        "\"x\" trailing\"",
        "\"" + new string('q', 100) + "\"\"" + new string('r', 100) + "\"",
    ];

    private static readonly int[] QuotedFieldOffsets = [-120, -12, -6, -5, -4, -3, -2, -1, 0, 1, 2, 3];

    public static IEnumerable<(int, int, ValueTrimmingOptions)> QuotedFieldsAtBoundary()
    {
        var data = new List<(int, int, ValueTrimmingOptions)>();
        for (var field = 0; field < BoundaryFields.Length; field++)
        {
            foreach (var offset in QuotedFieldOffsets)
            {
                foreach (ValueTrimmingOptions trimming in Enum.GetValues(typeof(ValueTrimmingOptions)))
                {
                    data.Add((offset, field, trimming));
                }
            }
        }
        return data;
    }

    private static (string Input, Net.Code.Csv.Impl.CsvLayout Layout, Net.Code.Csv.Impl.CsvBehaviour Behaviour) BoundaryCase(int offset, int field, ValueTrimmingOptions trimming)
    {
        // Place the field so that it starts `offset` chars from the first buffer refill.
        var prefixLength = ReaderBufferSize + offset - 2;
        var input = Filler(prefixLength, 2).Replace(',', ';') + "a;" + BoundaryFields[field] + "\nb;\"next\"\n";
        var layout = new Net.Code.Csv.Impl.CsvLayout(Quote: '"', Delimiter: ';', Escape: '"', Comment: '#', HasHeaders: false);
        var behaviour = new Net.Code.Csv.Impl.CsvBehaviour(trimming, MissingFieldAction.ReplaceByEmpty, EmptyLineAction.Skip, QuotesInsideQuotedFieldAction.Ignore);
        return (input, layout, behaviour);
    }

    [Test]
    [MethodDataSource(nameof(QuotedFieldsAtBoundary))]
    public async Task QuotedFieldNearBufferBoundary_MatchesGolden(int offset, int field, ValueTrimmingOptions trimming)
    {
        var (input, layout, behaviour) = BoundaryCase(offset, field, trimming);
        var actual = Parse(input, layout, behaviour);

        await Assert.That(actual.Error).IsNull();
        await AssertMatchesGolden($"boundary:{offset}:{field}:{trimming}", actual);
    }

    [Test]
    [Arguments(ValueTrimmingOptions.None, "  a  ")]
    [Arguments(ValueTrimmingOptions.UnquotedOnly, "  a  ")]
    [Arguments(ValueTrimmingOptions.QuotedOnly, "a")]
    [Arguments(ValueTrimmingOptions.All, "a")]
    public async Task QuotedField_IsTrimmedAccordingToOptions(ValueTrimmingOptions trimming, string expected)
    {
        using var reader = ReadCsv.FromString("x,\"  a  \",y\n", trimmingOptions: trimming);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetString(1)).IsEqualTo(expected);
        await Assert.That(reader.GetString(2)).IsEqualTo("y");
    }

    [Test]
    public async Task QuotedField_WithWhitespaceAndTextAfterClosingQuote_KeepsContentOrder()
    {
        using var reader = ReadCsv.FromString("\"abc\"  x\",d\n", quotesInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.Ignore);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetString(0)).IsEqualTo("abc\"  x");
        await Assert.That(reader.GetString(1)).IsEqualTo("d");
    }

    [Test]
    public async Task QuotedField_AdvanceToNextLine_DoesNotLeakIntoNextLine()
    {
        const string Data = "\"abc\"x,1\n\"def\",2\n";
        using var reader = ReadCsv.FromString(Data, quotesInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.AdvanceToNextLine);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetString(0)).IsEqualTo("def");
        await Assert.That(reader.GetString(1)).IsEqualTo("2");
        await Assert.That(reader.Read()).IsFalse();
    }

    [Test]
    public async Task QuotedFirstLine_WithoutHeaders_IsValidWhenYielded()
    {
        var input = "\"first\";\"line\"\n" + string.Concat(Enumerable.Repeat("\"" + new string('z', 50) + "\";\"v\"\n", 2000));
        using var reader = ReadCsv.FromString(input, delimiter: ';', hasHeaders: false);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetString(0)).IsEqualTo("first");
        await Assert.That(reader.GetString(1)).IsEqualTo("line");
        var count = 1;
        while (reader.Read())
        {
            await Assert.That(reader.GetString(0)).IsEqualTo(new string('z', 50));
            count++;
        }
        await Assert.That(count).IsEqualTo(2001);
    }

    [Test]
    public async Task QuotedHeader_IsReadCorrectly_AndFirstRowIsValid()
    {
        var input = "\"h1\";\"h 2\"\n\"v1\";\"v2\"\n";
        using var reader = ReadCsv.FromString(input, delimiter: ';', hasHeaders: true);
        await Assert.That(reader.GetName(1)).IsEqualTo("h 2");
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetString(0)).IsEqualTo("v1");
        await Assert.That(reader["h 2"]).IsEqualTo("v2");
    }

    [Test]
    public async Task WideLines_WithoutHeaders_EachLineHasItsOwnValues()
    {
        const int FieldCount = 40;
        var lines = Enumerable.Range(0, 3)
            .Select(l => string.Join(",", Enumerable.Range(0, FieldCount).Select(f => $"\"{l}-{f}\"")))
            .ToArray();
        using var reader = ReadCsv.FromString(string.Join("\n", lines) + "\n", hasHeaders: false);

        for (var l = 0; l < lines.Length; l++)
        {
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(reader.FieldCount).IsEqualTo(FieldCount);
            for (var f = 0; f < FieldCount; f++)
            {
                await Assert.That(reader.GetString(f)).IsEqualTo($"{l}-{f}");
            }
        }
        await Assert.That(reader.Read()).IsFalse();
    }

    [Test]
    [Arguments(0)]
    [Arguments(ReaderBufferSize - 700)]
    public async Task WideLines_WithEscapedQuotes_GrowLineBufferWithoutCorruptingEarlierFields(int prefixLength)
    {
        // Escaped quotes force every field into the line buffer; 30 fields of ~60 chars make it
        // grow several times mid-line, and the prefix moves the line across a reader refill.
        const int FieldCount = 30;
        string Value(int l, int f) => $"{l}-{f} \"q\" " + new string((char)('a' + f % 26), 50);
        string Quoted(string v) => "\"" + v.Replace("\"", "\"\"") + "\"";
        var lines = Enumerable.Range(0, 3)
            .Select(l => string.Join(",", Enumerable.Range(0, FieldCount).Select(f => Quoted(Value(l, f)))))
            .ToArray();
        var prefix = prefixLength == 0 ? "" : "#" + new string('x', prefixLength - 2) + "\n";
        var input = prefix + string.Join("\n", lines) + "\n";
        using var reader = ReadCsv.FromString(input, hasHeaders: false);

        for (var l = 0; l < lines.Length; l++)
        {
            await Assert.That(reader.Read()).IsTrue();
            for (var f = 0; f < FieldCount; f++)
            {
                await Assert.That(reader.GetString(f)).IsEqualTo(Value(l, f));
            }
        }
        await Assert.That(reader.Read()).IsFalse();
    }
}
