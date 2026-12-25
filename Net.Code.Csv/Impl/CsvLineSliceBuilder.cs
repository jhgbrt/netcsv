namespace Net.Code.Csv.Impl;

internal sealed class CsvLineSliceBuilder(CsvLayout layout, CsvBehaviour behaviour, BufferedCharReader reader)
{
#if NET
    private readonly char _delimiter = layout.Delimiter;
    // A line break is never a comment marker here: such lines are handled before it is tested.
    private readonly char _comment = layout.Comment ?? '\n';
#endif
    private char _currentChar;
    private char? _next;
    private bool _quoted;
    private bool _fieldStarted;
    private int _fieldStart;
    private Location _location = Location.Origin().NextLine();
    // Line breaks inside quoted fields of the record being built. Location.Line stays at the line where the record
    // starts; PrepareNextLine moves it past them.
    private int _quotedLineBreaks;

    private char[] _lineBuffer = new char[256];
    private int _lineLength;
    private char[] _tentativeBuffer = new char[64];
    private int _tentativeLength;

    // Fields of the line being built. The array is reused for every line: a line is only valid
    // until the next MoveNext, and lines that must outlive it are copied via CsvLineSlice.ToOwned.
    // Fields point into the line buffer, the reader buffer (direct slices) or a private copy.
    private CsvField[] _fields = new CsvField[16];
    private int _fieldCount;
    private int _directFieldCount;
    private readonly bool _trimAll = behaviour.TrimmingOptions == ValueTrimmingOptions.All;
    private readonly bool _trimQuoted = behaviour.TrimmingOptions == ValueTrimmingOptions.QuotedOnly;
    private readonly bool _trimUnquoted = behaviour.TrimmingOptions == ValueTrimmingOptions.UnquotedOnly;

    // Holds a reference to the reader's current buffer for zero-copy fields.
    // Must be materialized before the reader advances and reuses the array.
    private char[] _directBuffer;
    private int _directStart;
    private int _directLength;
    private bool _usingDirectSlice;

    public CsvChar CurrentChar => new(_currentChar, layout, _next);

    public Location Location => _location;

    /// <summary>
    /// The line (from 1) where the record last returned by <see cref="ToLine"/> starts, counting line breaks inside
    /// quoted fields. Set once per record.
    /// </summary>
    public int RecordLine { get; private set; }

    public int? FieldCount { get; set; }

    public int FieldsCount => _fieldCount;

    internal bool HasTentative => _tentativeLength > 0;

    /// <summary>
    /// Null unless invalid rows are skipped (<see cref="InvalidRowAction.Skip"/>); then called with each line that is
    /// dropped instead of thrown. Read only on error branches.
    /// </summary>
    internal Action<MalformedCsvException> OnRejected { get; set; }

    /// <summary>
    /// Set by <see cref="ToLine"/> when it dropped the line (a missing field under <see cref="InvalidRowAction.Skip"/>)
    /// and returned an empty line in its place. The caller must not emit that line, and clears the flag.
    /// </summary>
    internal bool LineRejected { get; set; }

    /// <summary>Throws <paramref name="error"/>, or, when invalid rows are skipped, reports it and returns.</summary>
    internal void RejectOrThrow(MalformedCsvException error)
    {
        if (OnRejected is null)
        {
            throw error;
        }
        OnRejected(error);
    }

    internal CsvLineSliceBuilder PrepareNextLine()
    {
        _fieldCount = 0;
        _lineLength = 0;
        _tentativeLength = 0;
        _quoted = false;
        _fieldStarted = false;
        _fieldStart = 0;
        _directFieldCount = 0;
        // A line abandoned mid-field (parse error recovery) may leave a pending direct slice.
        _usingDirectSlice = false;
        _directBuffer = null;
        _location = new Location(_location.Line + 1 + _quotedLineBreaks, 0);
        _quotedLineBreaks = 0;
        return this;
    }

    /// <summary>Counts the line breaks in a run of a quoted field, which the state machine passes over whole.</summary>
    internal void CountLineBreaks(ReadOnlySpan<char> run)
    {
        var i = run.IndexOf('\n');
        while (i >= 0)
        {
            _quotedLineBreaks++;
            run = run.Slice(i + 1);
            i = run.IndexOf('\n');
        }
    }

    /// <summary>Counts one line break inside a quoted field (an escaped one).</summary>
    internal void CountLineBreak() => _quotedLineBreaks++;

    internal CsvLineSliceBuilder AddToField()
    {
        EnsureLineBufferForField();
        EnsureFieldStart();
        AppendLine(_currentChar);
        return this;
    }

    internal CsvLineSliceBuilder AddToField(ReadOnlySpan<char> span)
    {
        if (span.IsEmpty)
        {
            return this;
        }

        EnsureLineBufferForField();
        EnsureFieldStart();
        EnsureLineCapacity(_lineLength + span.Length);
        span.CopyTo(_lineBuffer.AsSpan(_lineLength));
        _lineLength += span.Length;
        return this;
    }

    internal CsvLineSliceBuilder AcceptTentative()
    {
        if (_tentativeLength == 0)
        {
            return this;
        }

        // A pending direct slice (e.g. quoted content before `"  x`) must precede the tentative chars.
        EnsureLineBufferForField();
        EnsureFieldStart();
        EnsureLineCapacity(_lineLength + _tentativeLength);
        Array.Copy(_tentativeBuffer, 0, _lineBuffer, _lineLength, _tentativeLength);
        _lineLength += _tentativeLength;
        _tentativeLength = 0;
        return this;
    }

    internal CsvLineSliceBuilder AddToTentative()
    {
        EnsureTentativeCapacity(_tentativeLength + 1);
        _tentativeBuffer[_tentativeLength++] = _currentChar;
        return this;
    }

    internal CsvLineSliceBuilder AddToTentative(ReadOnlySpan<char> span)
    {
        if (span.IsEmpty)
        {
            return this;
        }

        EnsureTentativeCapacity(_tentativeLength + span.Length);
        span.CopyTo(_tentativeBuffer.AsSpan(_tentativeLength));
        _tentativeLength += span.Length;
        return this;
    }

    internal CsvLineSliceBuilder DiscardTentative()
    {
        _tentativeLength = 0;
        return this;
    }

    internal CsvLineSliceBuilder NextField()
    {
        if (_usingDirectSlice)
        {
            var start = _directStart;
            var length = _directLength;
            var shouldTrimDirect = _trimAll || (_trimQuoted && _quoted) || (_trimUnquoted && !_quoted);

            if (shouldTrimDirect)
            {
                Trim(_directBuffer, ref start, ref length);
            }

            AddField(CsvField.FromArray(_directBuffer, start, length));
            _directFieldCount++;
            _quoted = false;
            _fieldStarted = false;
            _usingDirectSlice = false;
            _directBuffer = null;
            _fieldStart = _lineLength;
            return this;
        }

        var fieldStart = _fieldStarted ? _fieldStart : _lineLength;
        var fieldLength = _lineLength - fieldStart;

        var shouldTrim = _trimAll || (_trimQuoted && _quoted) || (_trimUnquoted && !_quoted);

        if (shouldTrim)
        {
            Trim(_lineBuffer, ref fieldStart, ref fieldLength);
        }

        AddField(CsvField.FromArray(_lineBuffer, fieldStart, fieldLength));
        _quoted = false;
        _fieldStarted = false;
        _fieldStart = _lineLength;
        return this;
    }

#if NET
    /// <summary>
    /// Reads the record at <paramref name="start"/> when all of it is in the buffer and nothing in it needs the state
    /// machine: every field is unquoted without a quote, or quoted with only doubled quotes inside. Returns the
    /// position after its line feed, or -1 with nothing changed: then the state machine reads the record from its start.
    /// </summary>
    internal int TryReadSimpleLine(StructuralIndex index, char[] buffer, int start, int end, int version)
    {
        var first = buffer[start];
        if (first is '\n' or '\r' || first == _comment)
        {
            return -1;
        }

        var next = index.Seek(buffer, start, end, version);
        var count = index.Count;
        var positions = index.Positions;
        var delimiter = _delimiter;
        var fieldStart = start;
        var lineBreaks = 0;

        while (next < count)
        {
            var position = positions[next];
            var c = buffer[position];
            int contentStart, contentLength;
            var source = buffer;
            var quoted = false;

            if (c != delimiter && c != '\n' && c != '\r')
            {
                // A quote: only at the start of a field.
                if (position != fieldStart)
                {
                    break;
                }
                quoted = true;
                contentStart = position + 1;
                var segment = contentStart;
                var copied = -1;
                while (true)
                {
                    if (++next >= count)
                    {
                        goto Fail;
                    }
                    position = positions[next];
                    c = buffer[position];
                    if (c == '\n')
                    {
                        lineBreaks++;
                        continue;
                    }
                    if (c == delimiter || c == '\r')
                    {
                        continue;
                    }
                    if (position + 1 >= end)
                    {
                        goto Fail;
                    }
                    if (buffer[position + 1] != c)
                    {
                        break;
                    }
                    // A doubled quote: copy up to and including the first one, continue after the second.
                    if (copied < 0)
                    {
                        copied = _lineLength;
                    }
                    AppendLineSpan(buffer.AsSpan(segment, position + 1 - segment));
                    segment = position + 2;
                    next++;
                }
                if (copied < 0)
                {
                    contentLength = position - contentStart;
                }
                else
                {
                    AppendLineSpan(buffer.AsSpan(segment, position - segment));
                    source = _lineBuffer;
                    contentStart = copied;
                    contentLength = _lineLength - copied;
                }
                // The closing quote must be followed by the end of the field.
                if (++next >= count || positions[next] != position + 1)
                {
                    break;
                }
                position++;
                c = buffer[position];
            }
            else
            {
                contentStart = fieldStart;
                contentLength = position - fieldStart;
            }

            if (c == '\r')
            {
                if (++next >= count || positions[next] != position + 1 || buffer[position + 1] != '\n')
                {
                    break;
                }
                position++;
                c = '\n';
            }

            if (_trimAll || (quoted ? _trimQuoted : _trimUnquoted))
            {
                Trim(source, ref contentStart, ref contentLength);
            }
            AddField(CsvField.FromArray(source, contentStart, contentLength));
            next++;

            if (c == '\n')
            {
                // Empty and incomplete lines have their own rules and errors.
                if ((_fieldCount == 1 && contentLength == 0) || _fieldCount < FieldCount.GetValueOrDefault())
                {
                    break;
                }
                index.MoveTo(next);
                _quotedLineBreaks = lineBreaks;
                return position + 1;
            }
            if (c != delimiter)
            {
                break;
            }
            fieldStart = position + 1;
        }

    Fail:
        _fieldCount = 0;
        _lineLength = 0;
        return -1;
    }
#endif

    internal CsvLineSliceBuilder MarkQuoted()
    {
        _quoted = true;
        return this;
    }

    internal CsvLineSlice ToLine(int rawEnd)
    {
        RecordLine = _location.Line;
        var count = _fieldCount;
        var lineIsEmpty = count == 0 || (count == 1 && _fields[0].Length == 0 && !_fields[0].IsNull);

        if (!FieldCount.HasValue)
        {
            if (!(lineIsEmpty && behaviour.EmptyLineAction == EmptyLineAction.Skip))
            {
                FieldCount = count;
            }
        }

        bool fieldsAreMissing = count < FieldCount;
        if (fieldsAreMissing)
        {
            var missingCount = FieldCount.Value - count;
            if (behaviour.MissingFieldAction == MissingFieldAction.ParseError && !lineIsEmpty)
            {
                RejectOrThrow(new MissingFieldCsvException(reader.GetRawData(rawEnd), Location, count));
                // Skipped: drop the line. The empty line returned in its place is never emitted (LineRejected).
                LineRejected = true;
                PrepareNextLine();
                return CsvLineSlice.Empty;
            }

            var filler = CsvField.FromString(behaviour.MissingFieldAction == MissingFieldAction.ReplaceByNull ? null : string.Empty);
            for (var i = 0; i < missingCount; i++)
            {
                AddField(filler);
            }
        }

        var totalCount = _fieldCount;
        if (totalCount == 0)
        {
            var emptyLine = new CsvLineSlice([], 0, lineIsEmpty, false);
            PrepareNextLine();
            return emptyLine;
        }

        var line = new CsvLineSlice(_fields, totalCount, lineIsEmpty, false);

        PrepareNextLine();

        return line;
    }

    private void AddField(CsvField field)
    {
        if (_fieldCount == _fields.Length)
        {
            Array.Resize(ref _fields, _fields.Length * 2);
        }
        _fields[_fieldCount++] = field;
    }

    internal CsvLineSliceBuilder SetCurrent(char currentChar, char? next)
    {
        _next = next;
        _location = _location.NextColumn();
        _currentChar = currentChar;
        return this;
    }

    internal CsvLineSliceBuilder SetCurrent(char currentChar)
    {
        _next = null;
        _location = _location.NextColumn();
        _currentChar = currentChar;
        return this;
    }

    internal CsvLineSliceBuilder Ignore() => this;

    internal bool TrySetDirectSlice(char[] buffer, int start, int length)
    {
        if (_fieldStarted || _tentativeLength != 0 || _usingDirectSlice)
        {
            return false;
        }

        // Track the buffer identity so we can later materialize if it is reused.
        _directBuffer = buffer;
        _directStart = start;
        _directLength = length;
        _usingDirectSlice = true;
        _fieldStarted = true;
        return true;
    }

    internal CsvLineSliceBuilder AdvanceSpan(ReadOnlySpan<char> span)
    {
        if (span.IsEmpty)
        {
            return this;
        }

        _location = _location with { Column = _location.Column + span.Length };
        return this;
    }

    internal CsvLineSliceBuilder MaterializeDirectSlices(char[] buffer)
    {
        if (_usingDirectSlice && ReferenceEquals(_directBuffer, buffer))
        {
            EnsureLineBufferForField();
        }

        if (_directFieldCount == 0)
        {
            return this;
        }

        for (var i = 0; i < _fieldCount; i++)
        {
            var field = _fields[i];
            if (!ReferenceEquals(field.Array, buffer))
            {
                continue;
            }

            var canUseLineBuffer = !_fieldStarted;
            var fieldSpan = field.Span;
            var length = fieldSpan.Length;

            if (canUseLineBuffer)
            {
                EnsureLineCapacity(_lineLength + length);
                var copyStart = _lineLength;
                fieldSpan.CopyTo(_lineBuffer.AsSpan(copyStart));
                _lineLength += length;
                _fields[i] = field.WithArray(_lineBuffer, copyStart);
            }
            else
            {
                var copy = new char[length];
                fieldSpan.CopyTo(copy);
                _fields[i] = field.WithArray(copy, 0);
            }

            _directFieldCount--;
        }

        return this;
    }

    private void EnsureFieldStart()
    {
        if (_fieldStarted)
        {
            return;
        }

        _fieldStart = _lineLength;
        _fieldStarted = true;
    }

    private void EnsureLineBufferForField()
    {
        if (!_usingDirectSlice)
        {
            return;
        }

        // A direct slice always holds the whole field so far; earlier fields may have been
        // copied into the line buffer since it was set, so the field starts here.
        _fieldStart = _lineLength;
        _fieldStarted = true;

        AppendLineSpan(new ReadOnlySpan<char>(_directBuffer, _directStart, _directLength));
        _usingDirectSlice = false;
        _directBuffer = null;
    }

    private void AppendLine(char c)
    {
        EnsureLineCapacity(_lineLength + 1);
        _lineBuffer[_lineLength++] = c;
    }

    private void AppendLineSpan(ReadOnlySpan<char> span)
    {
        if (span.IsEmpty)
        {
            return;
        }

        EnsureLineCapacity(_lineLength + span.Length);
        span.CopyTo(_lineBuffer.AsSpan(_lineLength));
        _lineLength += span.Length;
    }

    private void EnsureLineCapacity(int needed)
    {
        if (_lineBuffer.Length >= needed)
        {
            return;
        }

        var newSize = _lineBuffer.Length * 2;
        if (newSize < needed)
        {
            newSize = needed;
        }
        // Fields already recorded for this line keep pointing at the old array. That is safe:
        // Array.Resize copies into a new array and the old one is never written again.
        Array.Resize(ref _lineBuffer, newSize);
    }

    private void EnsureTentativeCapacity(int needed)
    {
        if (_tentativeBuffer.Length >= needed)
        {
            return;
        }

        var newSize = _tentativeBuffer.Length * 2;
        if (newSize < needed)
        {
            newSize = needed;
        }
        Array.Resize(ref _tentativeBuffer, newSize);
    }

    private static void Trim(char[] buffer, ref int start, ref int length)
    {
        var end = start + length - 1;
        while (start <= end && char.IsWhiteSpace(buffer[start])) start++;
        while (end >= start && char.IsWhiteSpace(buffer[end])) end--;
        length = end < start ? 0 : end - start + 1;
    }
}
