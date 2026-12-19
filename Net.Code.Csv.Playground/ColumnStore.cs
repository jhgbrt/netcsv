namespace Net.Code.Csv.Playground;

/// <summary>
/// The raw text of every loaded row, column by column, with the line number the library reported for each row. One
/// character buffer per column instead of one string per cell keeps a large file within the browser's memory; cells
/// become strings only when they are shown.
/// </summary>
internal sealed class ColumnStore
{
    private readonly ColumnText[] _columns;
    private long[] _lines = new long[1024];

    /// <summary>Creates an empty store.</summary>
    /// <param name="headers">The column names, in file order.</param>
    public ColumnStore(IReadOnlyList<string> headers)
    {
        Headers = headers;
        _columns = [.. headers.Select(_ => new ColumnText())];
    }

    /// <summary>The column names, in file order.</summary>
    public IReadOnlyList<string> Headers { get; }

    /// <summary>The number of columns.</summary>
    public int ColumnCount => _columns.Length;

    /// <summary>The number of rows.</summary>
    public int RowCount { get; private set; }

    /// <summary>Adds a row. Missing fields are stored as empty text, extra fields are left out.</summary>
    /// <param name="fields">The raw fields; null counts as empty.</param>
    /// <param name="lineNumber">The line number the library reported for the row.</param>
    public void Add(IReadOnlyList<string?> fields, long lineNumber)
    {
        for (var c = 0; c < _columns.Length; c++)
        {
            _columns[c].Add(c < fields.Count ? fields[c] : null);
        }

        if (RowCount == _lines.Length)
        {
            Array.Resize(ref _lines, _lines.Length * 2);
        }

        _lines[RowCount++] = lineNumber;
    }

    /// <summary>Gives back the room reserved for more rows, once all rows are added.</summary>
    public void TrimExcess()
    {
        Array.Resize(ref _lines, Math.Max(RowCount, 1));
        foreach (var column in _columns)
        {
            column.TrimExcess();
        }
    }

    /// <summary>The raw text of a cell, without copying it.</summary>
    public ReadOnlySpan<char> Cell(int row, int column) => _columns[column].Get(row);

    /// <summary>The raw text of a cell as a string.</summary>
    public string Text(int row, int column) => Cell(row, column).ToString();

    /// <summary>The line number, counting from 1, that the library reported for a row.</summary>
    public long LineNumber(int row) => _lines[row];

    /// <summary>
    /// The row on a line: the row that starts on it, or else the first row after it (a line the library rejected has
    /// no row of its own); -1 when no row starts on or after it.
    /// </summary>
    public int FindRow(long lineNumber)
    {
        var index = Array.BinarySearch(_lines, 0, RowCount, lineNumber);
        if (index >= 0)
        {
            return index;
        }

        index = ~index;
        return index < RowCount ? index : -1;
    }

    /// <summary>One column's text: the characters of all its cells in one buffer, and where each cell ends.</summary>
    private sealed class ColumnText
    {
        private char[] _chars = new char[4096];
        private int[] _ends = new int[1024];
        private int _length;
        private int _count;

        public void Add(string? value)
        {
            value ??= string.Empty;
            if (_length + value.Length > _chars.Length)
            {
                Array.Resize(ref _chars, Math.Max(_chars.Length * 2, _length + value.Length));
            }

            value.CopyTo(0, _chars, _length, value.Length);
            _length += value.Length;
            if (_count == _ends.Length)
            {
                Array.Resize(ref _ends, _ends.Length * 2);
            }

            _ends[_count++] = _length;
        }

        public void TrimExcess()
        {
            Array.Resize(ref _chars, Math.Max(_length, 1));
            Array.Resize(ref _ends, Math.Max(_count, 1));
        }

        public ReadOnlySpan<char> Get(int row)
        {
            var start = row == 0 ? 0 : _ends[row - 1];
            return _chars.AsSpan(start, _ends[row] - start);
        }
    }
}
