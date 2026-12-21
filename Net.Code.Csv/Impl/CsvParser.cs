namespace Net.Code.Csv.Impl;

internal sealed class CsvParser : ICsvParser, IEnumerable<CsvLineSlice>, IDisposable
{
    private readonly CsvStateMachine _csvStateMachine;
    private readonly IDisposable _textReader;
    private bool _disposed;
    private CsvLineSlice? _cachedLine;
    private readonly IEnumerator<CsvLineSlice> _enumerator;
    private readonly CsvStateMachine.LineEnumerator _lineEnumerator;
    private readonly Action<MalformedCsvException, string> _onRejected;

    /// <param name="textReader">The text to parse.</param>
    /// <param name="bufferedReader">The buffer over <paramref name="textReader"/>.</param>
    /// <param name="layOut">The layout of the file.</param>
    /// <param name="behaviour">How to parse.</param>
    /// <param name="onRejected">
    /// With <see cref="InvalidRowAction.Skip"/>, called for each line dropped, with the name of the column where the
    /// problem is. May be null. Not called for the header line: a bad header always throws.
    /// </param>
    public CsvParser(TextReader textReader, BufferedCharReader bufferedReader, CsvLayout layOut, CsvBehaviour behaviour,
        Action<MalformedCsvException, string> onRejected = null)
    {
        // Checked before the first line is read: at the end of the input the state machine still yields one final,
        // empty line when empty lines are not skipped.
        IsAtEnd = !bufferedReader.TryGetSpan(out _);
        _csvStateMachine = new CsvStateMachine(bufferedReader, layOut, behaviour);
        _lineEnumerator = (CsvStateMachine.LineEnumerator)_csvStateMachine.Lines().GetEnumerator();
        _enumerator = _lineEnumerator;
        _textReader = textReader;

        // No lambda captures a parameter here: that would allocate a closure on every parser, also without Skip.
        Action<MalformedCsvException> reject = null;
        if (behaviour.InvalidRowAction == InvalidRowAction.Skip)
        {
            _onRejected = onRejected;
            reject = onRejected is null ? static _ => { } : RejectLine;
            if (!layOut.HasHeaders)
            {
                // The first line is data: it may be skipped too.
                _lineEnumerator.OnRejected = reject;
            }
        }

        CsvLineSlice? firstLine = ReadFirstLine();

        Header = (layOut, firstLine) switch
        {
            ({ HasHeaders: true }, firstLine: not null)
                => CsvHeader.Create(firstLine.Value),

            ({ HasHeaders: false }, firstLine: not null)
                => CsvHeader.Default(firstLine.Value.Length),

            (_, firstLine: null)
                => CsvHeader.None
        };

        if (!layOut.HasHeaders)
            _cachedLine = firstLine;

        _lineEnumerator.OnRejected = reject;
    }

    private void RejectLine(MalformedCsvException error) => _onRejected(error, ColumnName(error.FieldNumber));

    // Header is not set yet while the first line is read; then the names are the defaults.
    private string ColumnName(int field)
        => Header.Fields is { } names && field < names.Length ? names[field] : $"Column{field}";

    public CsvHeader Header { get; }

    /// <summary>Whether the input had nothing left when the parser was created.</summary>
    public bool IsAtEnd { get; }

    public int FieldCount => _csvStateMachine.FieldCount ?? -1;

    /// <summary>
    /// The line number (from 1) where the record last returned starts, counted like <see cref="MalformedCsvException.LineNumber"/>.
    /// Also right for the first line when it is cached because there is no header: nothing is read after it.
    /// </summary>
    public int LineNumber => _lineEnumerator.LineNumber;

    private IEnumerable<CsvLineSlice> Lines()
    {
        if (_cachedLine != null)
        {
            yield return _cachedLine.Value;
            _cachedLine = null;
        }

        while (_enumerator.MoveNext())
        {
            var readLine = _enumerator.Current;

            yield return readLine;
        }
    }

    public IEnumerator<CsvLineSlice> GetEnumerator() => Lines().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _textReader.Dispose();
        _disposed = true;
    }

    private CsvLineSlice? ReadFirstLine()
    {
        using var enumerator = Lines().GetEnumerator();
        if (enumerator.MoveNext())
        {
            // The header line may outlive the enumerator; make it owned to avoid pooled buffers being returned.
            return enumerator.Current.ToOwned();
        }
        return null;
    }
}
