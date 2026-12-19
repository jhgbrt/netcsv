using System.Globalization;
using System.Text;
using Net.Code.Csv.Impl;
using Net.Code.Csv.Tool.Commands;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Playground;

/// <summary>
/// The playground's reading of one input: what the library detected, the dialect and schema it is read with (the
/// detected ones with the user's overrides), the raw text of every row, and on demand the typed columns, the problems,
/// sorting, filtering and the exports. Uses the library's public API only, the same way <c>netcsv</c> does, so both
/// agree on what a file holds.
/// </summary>
internal sealed class CsvPlayground
{
    private const int ProgressEvery = 25_000;

    private readonly Dictionary<int, TypedColumn> _typed = [];

    private CsvPlayground(PlaygroundInput input, DialectOverrides overrides, PlaygroundLimits limits)
    {
        Input = input;
        Overrides = overrides;
        Limits = limits;
    }

    /// <summary>The input read.</summary>
    public PlaygroundInput Input { get; }

    /// <summary>The overrides applied: those the user set that differ from the detected values.</summary>
    public DialectOverrides Overrides { get; private set; }

    /// <summary>The limits the input was loaded with.</summary>
    public PlaygroundLimits Limits { get; }

    /// <summary>The inspection without overrides: what the library detected on its own.</summary>
    public CsvInspection? Detected { get; private set; }

    /// <summary>The inspection with the delimiter, header and encoding overrides.</summary>
    public CsvInspection? Inspection { get; private set; }

    /// <summary>The schema contract the input is read with: the inspection's, with the quote and decimal overrides.</summary>
    public SchemaContract? Contract { get; private set; }

    /// <summary>The dialect the input is read with (<see cref="SchemaContractMapping.ToDialect"/> of <see cref="Contract"/>).</summary>
    public CsvDialect? Dialect { get; private set; }

    /// <summary>The columns of the sheet.</summary>
    public IReadOnlyList<PlaygroundColumn> Columns { get; private set; } = [];

    /// <summary>The raw text of the loaded rows.</summary>
    public ColumnStore Store { get; private set; } = new([]);

    /// <summary>Whether the row limit left rows out.</summary>
    public bool RowsTruncated { get; private set; }

    /// <summary>Why the input could not be read, or null.</summary>
    public string? Error { get; private set; }

    /// <summary>The problems, once <see cref="ReadProblemsAsync"/> has run; otherwise null.</summary>
    public PlaygroundProblems? Problems { get; private set; }

    /// <summary>What the page should say about rows that were not loaded; empty when everything was.</summary>
    public IReadOnlyList<string> Notices
    {
        get
        {
            var notices = new List<string>();
            if (Input.Truncated)
            {
                notices.Add($"Only the first {Size(Input.Bytes.Length)} of {Size(Input.TotalBytes)} were read; the rest of the file is not shown.");
            }

            if (RowsTruncated)
            {
                notices.Add($"Only the first {Limits.MaxRows.ToString("N0", CultureInfo.InvariantCulture)} rows are shown; the file has more.");
            }

            return notices;
        }
    }

    /// <summary>
    /// Inspects and loads an input. Never throws for bad input: <see cref="Error"/> says what went wrong.
    /// </summary>
    /// <param name="input">The input.</param>
    /// <param name="overrides">The values to use instead of the detected ones.</param>
    /// <param name="limits">How many rows to load at most.</param>
    /// <param name="progress">Called with the number of rows loaded so far, every 25 000 rows; the browser can draw meanwhile.</param>
    /// <param name="cancellationToken">Stops loading.</param>
    public static async Task<CsvPlayground> LoadAsync(
        PlaygroundInput input,
        DialectOverrides? overrides = null,
        PlaygroundLimits? limits = null,
        Func<int, ValueTask>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        Encodings.EnsureRegistered();
        var playground = new CsvPlayground(input, overrides ?? DialectOverrides.None, limits ?? PlaygroundLimits.Default);
        try
        {
            playground.Inspect();
            await playground.LoadRowsAsync(progress, cancellationToken);
        }
        catch (Exception e) when (e is MalformedCsvException or NetcsvException or ArgumentException or DecoderFallbackException or InvalidOperationException)
        {
            playground.Error = e.Message;
            playground.Store = new ColumnStore([]);
            playground.Columns = [];
        }

        return playground;
    }

    private void Inspect()
    {
        Detected = CsvInspector.InspectStream(new MemoryStream(Input.Bytes, writable: false), InspectOptions.Default);
        Overrides = Normalize(Overrides, Detected);
        var options = InspectOptions.Default with
        {
            Delimiter = Overrides.Delimiter,
            HasHeaders = Overrides.HasHeaders,
            Encoding = Overrides.Encoding is { } name ? Encodings.Resolve(name) : null,
        };
        Inspection = options == InspectOptions.Default
            ? Detected
            : CsvInspector.InspectStream(new MemoryStream(Input.Bytes, writable: false), options);

        var contract = SchemaContractMapping.FromInspection(Inspection);
        var dialect = contract.Dialect!;
        if (Overrides.Quote is { } quote)
        {
            dialect.Quote = quote.Length == 0 ? null : quote;
            dialect.Escape = quote.Length == 0 ? dialect.Escape : quote;
        }

        if (Overrides.DecimalSeparator is { } separator)
        {
            dialect.DecimalSeparator = separator.ToString();
            dialect.GroupSeparator = separator == ',' ? "." : ",";
        }

        Contract = contract;
        Dialect = SchemaContractMapping.ToDialect(contract);
        var schema = SchemaContractMapping.ToSchema(contract);
        Columns = [.. contract.Columns!.Select((c, i) => new PlaygroundColumn(i, c.Name!, c.Type!, c.Format, schema[i]))];
    }

    /// <summary>Drops the overrides that equal what the library detected, so that links hold only real changes.</summary>
    private static DialectOverrides Normalize(DialectOverrides overrides, CsvInspection detected)
    {
        var dialect = detected.Dialect;
        var encoding = overrides.Encoding;
        if (encoding is not null)
        {
            try
            {
                var resolved = Encodings.Resolve(encoding);
                encoding = string.Equals(resolved.WebName, dialect.Encoding?.WebName, StringComparison.OrdinalIgnoreCase) ? null : resolved.WebName;
            }
            catch (NetcsvException)
            {
                encoding = null;
            }
        }

        var quote = overrides.Quote switch
        {
            null => null,
            "" => dialect.Quote is null ? null : "",
            { Length: 1 } q => q[0] == dialect.Quote ? null : q,
            _ => null,
        };

        return new DialectOverrides(
            overrides.Delimiter == dialect.Delimiter ? null : overrides.Delimiter,
            quote,
            overrides.HasHeaders == dialect.HasHeaders ? null : overrides.HasHeaders,
            encoding,
            overrides.DecimalSeparator is { } d && d.ToString() != detected.DecimalSeparator && d is '.' or ',' ? d : null);
    }

    private async Task LoadRowsAsync(Func<int, ValueTask>? progress, CancellationToken cancellationToken)
    {
        // Without a schema every field is text, so rows whose values do not fit their type are loaded too; a short row
        // is filled up with empty fields. Lines that do not parse at all are left out (they are in the problems).
        var behaviour = new CsvBehaviour(MissingFieldAction: MissingFieldAction.ReplaceByEmpty) { InvalidRowAction = InvalidRowAction.Skip };
        using var reader = ReadCsv.FromStream(Dialect!, new MemoryStream(Input.Bytes, writable: false), schema: default, behaviour: behaviour);
        var count = reader.FieldCount;
        var headers = Enumerable.Range(0, count)
            .Select(i => Dialect!.HasHeaders ? reader.GetName(i) : i < Columns.Count ? Columns[i].Name : $"Column{i}")
            .ToList();
        var store = new ColumnStore(headers);
        var fields = new string?[count];
        while (reader.Read())
        {
            if (store.RowCount == Limits.MaxRows)
            {
                RowsTruncated = true;
                break;
            }

            for (var i = 0; i < count; i++)
            {
                fields[i] = reader.GetValue(i) as string;
            }

            store.Add(fields, reader.GetLineNumber());
            if (progress is not null && store.RowCount % ProgressEvery == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await progress(store.RowCount);
            }
        }

        store.TrimExcess();
        Store = store;
        if (Columns.Count != count)
        {
            // The inspection found a different number of columns than the first line has: show the first line's,
            // read as text where the inspection has no column.
            Columns = [.. headers.Select((name, i) => i < Columns.Count
                ? Columns[i] with { Name = name }
                : new PlaygroundColumn(i, name, "String", null, new CsvSchemaBuilder().AddString(name, true).Schema[0]))];
        }
    }

    /// <summary>
    /// Reads the whole input again, as far as the rows loaded, with the schema, <see cref="InvalidRowAction.Skip"/> and
    /// a <see cref="CsvReadReport"/>, and puts the rejected rows together with the inspection's anomalies.
    /// </summary>
    public async Task<PlaygroundProblems> ReadProblemsAsync(Func<int, ValueTask>? progress = null, CancellationToken cancellationToken = default)
    {
        if (Problems is not null)
        {
            return Problems;
        }

        if (Error is not null || Inspection is null)
        {
            return Problems = PlaygroundProblems.None;
        }

        var items = Inspection.Anomalies
            .Select(a => new PlaygroundProblem(
                ProblemSource.Inspection,
                a.Kind.ToString(),
                a.LineNumber,
                a.ColumnIndex,
                a.ColumnIndex is int c && c < Columns.Count ? Columns[c].Name : null,
                a.Value,
                a.Message,
                null))
            .ToList();

        var report = new CsvReadReport();
        var lastLine = Store.RowCount == 0 ? long.MaxValue : Store.LineNumber(Store.RowCount - 1);
        var schema = new CsvSchema([.. Columns.Select(c => c.Schema)]);
        var behaviour = new CsvBehaviour { InvalidRowAction = InvalidRowAction.Skip };
        try
        {
            using var reader = ReadCsv.FromStream(Dialect!, new MemoryStream(Input.Bytes, writable: false), report, schema, behaviour);
            var rows = 0;
            while (reader.Read())
            {
                if (reader.GetLineNumber() >= lastLine && RowsTruncated)
                {
                    break;
                }

                if (progress is not null && ++rows % ProgressEvery == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await progress(rows);
                }
            }
        }
        catch (Exception e) when (e is MalformedCsvException or ArgumentException or InvalidOperationException)
        {
            items.Add(new PlaygroundProblem(ProblemSource.Read, "Stopped", 0, null, null, null, e.Message, null));
        }

        foreach (var rejection in report.Rejections)
        {
            var column = Columns.FirstOrDefault(c => c.Name == rejection.ColumnName);
            var first = true;
            foreach (var line in rejection.Lines)
            {
                var more = first && rejection.Count > rejection.Lines.Count ? $" ({PlaygroundText.N(rejection.Count - rejection.Lines.Count)} more not listed)" : string.Empty;
                items.Add(new PlaygroundProblem(
                    ProblemSource.Read,
                    rejection.Reason.ToString(),
                    line,
                    column?.Index,
                    rejection.ColumnName,
                    first ? rejection.RawValue : null,
                    Describe(rejection) + more,
                    first ? rejection.Hint : null));
                first = false;
            }
        }

        return Problems = new PlaygroundProblems(
            [.. items.OrderBy(p => p.LineNumber).ThenBy(p => p.ColumnIndex ?? -1).ThenBy(p => p.Source)],
            report.RowsRejected,
            Inspection.AnomalyCount,
            report.ToString());
    }

    private static string Describe(CsvRejection rejection)
    {
        var rows = rejection.Count == 1 ? "1 row" : $"{PlaygroundText.N(rejection.Count)} rows";
        return rejection.Reason switch
        {
            CsvRejectionReason.Conversion => $"Does not convert to the column's type ({rows})",
            CsvRejectionReason.MissingField => $"Too few fields ({rows})",
            CsvRejectionReason.MalformedQuote => $"A quote in the wrong place ({rows})",
            _ => rejection.Reason.ToString(),
        };
    }

    /// <summary>The typed values of a column, converted the first time they are asked for; null for a text column.</summary>
    public TypedColumn? Typed(int column)
    {
        if (Columns[column].IsText)
        {
            return null;
        }

        if (!_typed.TryGetValue(column, out var typed))
        {
            typed = TypedColumn.Create(Store, column, Columns[column].Schema);
            _typed.Add(column, typed);
        }

        return typed;
    }

    /// <summary>
    /// The rows that pass every filter (combined with AND), in the sort order: by typed value, then the values that do
    /// not fit (by text), then the empty cells; rows that compare equal keep the file order.
    /// </summary>
    /// <param name="filters">The filter per column index.</param>
    /// <param name="sort">The sort order, or null for the file order.</param>
    /// <returns>Row indexes into <see cref="Store"/>.</returns>
    public int[] Query(IReadOnlyDictionary<int, ColumnFilter> filters, SortOrder? sort)
    {
        var predicates = filters
            .Where(f => f.Value.IsActive && f.Key < Columns.Count)
            .Select(f => Predicate(f.Key, f.Value))
            .ToList();
        var rows = new List<int>(Store.RowCount);
        for (var row = 0; row < Store.RowCount; row++)
        {
            var keep = true;
            foreach (var predicate in predicates)
            {
                if (!predicate(row))
                {
                    keep = false;
                    break;
                }
            }

            if (keep)
            {
                rows.Add(row);
            }
        }

        var result = rows.ToArray();
        if (sort is not null && sort.Column < Columns.Count)
        {
            Array.Sort(result, Comparer(sort));
        }

        return result;
    }

    private Func<int, bool> Predicate(int column, ColumnFilter filter)
    {
        var store = Store;
        var typed = Typed(column);
        switch (filter.Kind)
        {
            case FilterKind.Contains:
                var part = filter.Text ?? string.Empty;
                return row => store.Cell(row, column).Contains(part, StringComparison.OrdinalIgnoreCase);
            case FilterKind.Equals:
                var text = filter.Text ?? string.Empty;
                return row => store.Cell(row, column).Equals(text, StringComparison.OrdinalIgnoreCase);
            case FilterKind.Empty:
                return row => store.Cell(row, column).IsEmpty;
            case FilterKind.DoesNotFit:
                return typed is null ? _ => false : row => typed.State(row) == CellState.DoesNotFit;
            case FilterKind.True or FilterKind.False:
                var wanted = filter.Kind == FilterKind.True;
                return typed is null ? _ => false : row => typed.Value(row) is bool value && value == wanted;
            case FilterKind.Range:
                if (typed is null)
                {
                    return _ => true;
                }

                var min = typed.ParseBound(filter.Min);
                var max = typed.ParseBound(filter.Max);
                return row => typed.InRange(row, min, max);
            default:
                return _ => true;
        }
    }

    private Comparison<int> Comparer(SortOrder sort)
    {
        var column = sort.Column;
        var store = Store;
        var sign = sort.Descending ? -1 : 1;
        var typed = Typed(column);
        if (typed is null)
        {
            return (x, y) =>
            {
                var a = store.Cell(x, column);
                var b = store.Cell(y, column);
                if (a.IsEmpty != b.IsEmpty)
                {
                    return a.IsEmpty ? 1 : -1;
                }

                var order = a.CompareTo(b, StringComparison.OrdinalIgnoreCase);
                if (order == 0)
                {
                    order = a.CompareTo(b, StringComparison.Ordinal);
                }

                return order != 0 ? sign * order : x.CompareTo(y);
            };
        }

        return (x, y) =>
        {
            var sx = typed.State(x);
            var sy = typed.State(y);
            if (sx != sy)
            {
                return Rank(sx).CompareTo(Rank(sy));
            }

            var order = sx switch
            {
                CellState.Value => sign * typed.CompareValues(x, y),
                CellState.DoesNotFit => sign * store.Cell(x, column).CompareTo(store.Cell(y, column), StringComparison.Ordinal),
                _ => 0,
            };
            return order != 0 ? order : x.CompareTo(y);
        };

        static int Rank(CellState state) => state switch
        {
            CellState.Value => 0,
            CellState.DoesNotFit => 1,
            _ => 2,
        };
    }

    /// <summary>
    /// The details of one cell. For a value that does not convert, the error and hint come from reading the value
    /// alone with the column's schema, so they are the library's own words.
    /// </summary>
    public CellDetails Details(int row, int column)
    {
        var raw = Store.Text(row, column);
        var info = Columns[column];
        var line = Store.LineNumber(row);
        if (raw.Length == 0)
        {
            return new CellDetails(info.Name, info.TypeName, line, raw, CellState.Empty, null, null, null);
        }

        if (TypedColumn.TryConvert(info.Schema, raw, out var value))
        {
            return new CellDetails(info.Name, info.TypeName, line, raw, CellState.Value, Invariant(value), null, null);
        }

        var (error, hint) = ConversionError(raw, info);
        return new CellDetails(info.Name, info.TypeName, line, raw, CellState.DoesNotFit, null, error, hint);
    }

    private (string Error, string? Hint) ConversionError(string raw, PlaygroundColumn column)
    {
        var dialect = Dialect! with { HasHeaders = false, Comment = null };
        var input = dialect.Quote is char quote
            ? quote + raw.Replace(quote.ToString(), dialect.Escape.ToString() + quote, StringComparison.Ordinal) + quote
            : raw;
        try
        {
            using var reader = ReadCsv.FromString(dialect, input, new CsvSchema([column.Schema]));
            if (reader.Read())
            {
                _ = reader.GetValue(0);
            }
        }
        catch (CsvConversionException e)
        {
            // The library's message without the line and field of the one-value read, which are not the cell's. The
            // inner exception's message is left out: published WebAssembly apps carry resource keys, not the texts.
            // The contract's culture is the invariant one with its separators, so name the separator, not the culture.
            var numeric = column.Type == typeof(decimal) || column.Type == typeof(double) || column.Type == typeof(float);
            var how = (e.Format is null ? string.Empty : $", format '{e.Format}'")
                + (numeric ? $", decimal separator '{Contract!.Dialect!.DecimalSeparator}'" : string.Empty);
            return ($"Cannot convert '{raw}' to {e.TargetType?.Name ?? column.TypeName}{how}.", e.Hint);
        }
        catch (Exception e) when (e is FormatException or MalformedCsvException or ArgumentException)
        {
            return (e.Message, null);
        }

        return ($"'{raw}' is not a {column.TypeName}.", null);
    }

    private static string? Invariant(object? value) => value switch
    {
        null => null,
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    /// <summary>The schema contract as <c>netcsv schema</c> writes it: indented JSON ending with a line break.</summary>
    public string ContractJson() => Contract is null ? string.Empty : SchemaContractMapping.ToJson(Contract) + "\n";

    /// <summary>A C# record for the input, as <see cref="CsvInspection.ToCSharp"/> writes it.</summary>
    public string CSharp() => Inspection?.ToCSharp(TypeName) ?? string.Empty;

    /// <summary>The C# record name: the file name in PascalCase, or <c>Row</c>.</summary>
    public string TypeName
    {
        get
        {
            var words = new string([.. Path.GetFileNameWithoutExtension(Input.Name).Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ')])
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(w => char.ToUpperInvariant(w[0]) + w[1..]);
            var name = string.Concat(words);
            return name.Length == 0 || char.IsAsciiDigit(name[0]) || Input.Source == InputSource.Text ? "Row" : name;
        }
    }

    /// <summary>
    /// The rows as CSV with the dialect they were read with: the header when the input has one, then the rows in the
    /// order given, each field quoted when it holds the delimiter, the quote or a line break (as <see cref="WriteCsv"/>
    /// does), lines ending with CR LF.
    /// </summary>
    public string ExportCsv(IReadOnlyList<int> rows)
    {
        var dialect = Dialect ?? CsvDialect.Default;
        var csv = new StringBuilder();
        if (dialect.HasHeaders)
        {
            AppendLine(Store.Headers);
        }

        var fields = new string[Store.ColumnCount];
        foreach (var row in rows)
        {
            for (var c = 0; c < fields.Length; c++)
            {
                fields[c] = Store.Text(row, c);
            }

            AppendLine(fields);
        }

        return csv.ToString();

        void AppendLine(IReadOnlyList<string> values)
        {
            for (var i = 0; i < values.Count; i++)
            {
                if (i > 0)
                {
                    csv.Append(dialect.Delimiter);
                }

                var value = values[i];
                if (dialect.Quote is char quote && value.AsSpan().IndexOfAny([quote, dialect.Delimiter, '\r', '\n']) >= 0)
                {
                    csv.Append(quote).Append(value.Replace(quote.ToString(), dialect.Escape.ToString() + quote, StringComparison.Ordinal)).Append(quote);
                }
                else
                {
                    csv.Append(value);
                }
            }

            csv.Append("\r\n");
        }
    }

    /// <summary>The file name for the filtered rows, such as <c>orders.filtered.csv</c>.</summary>
    public string ExportFileName => Path.GetFileNameWithoutExtension(Input.Name) + ".filtered.csv";

    private static string Size(long bytes) => bytes >= 1024 * 1024
        ? (bytes / (1024.0 * 1024.0)).ToString("0.#", CultureInfo.InvariantCulture) + " MB"
        : (bytes / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " kB";
}
