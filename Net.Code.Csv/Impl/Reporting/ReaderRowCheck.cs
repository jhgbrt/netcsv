namespace Net.Code.Csv.Impl;

/// <summary>
/// The per-row work of a <see cref="CsvDataReader"/> that has a report or skips invalid rows. The reader holds one
/// only then, so a reader without either pays one null check per row.
/// </summary>
/// <remarks>
/// With a schema, every column of the row is converted in <see cref="Accept"/>: with <see cref="InvalidRowAction.Skip"/>
/// to leave out a row with a field that does not convert (the reader cannot take back a row it handed out), and with
/// a report to take minimum and maximum from the converted values. The getters still convert when they are called.
/// Without a schema, every column is text and only counts and lengths are kept.
/// </remarks>
internal sealed class ReaderRowCheck(CsvDataReader reader, CsvReadReport report, bool skip)
{
    private enum FieldState : byte { Empty, Value, Unconverted }

    private CsvColumnStatistics[] _columns;
    private bool _convert;
    private object[] _values = [];
    private FieldState[] _states = [];

    /// <summary>
    /// Called by the reader when a result set starts, once its header and schema are known. With
    /// <paramref name="addColumns"/> false (a parser at the end of the input) no columns are added to the report.
    /// </summary>
    public void BeginResultSet(bool addColumns)
    {
        var schema = reader.Schema;
        _convert = schema is not null;
        _columns = null;

        int count;
        if (schema is not null)
        {
            count = schema.Columns.Count;
            if (report is not null && addColumns)
            {
                _columns = report.BeginResultSet(
                    schema.Columns.Select((c, i) => (c.Name ?? $"Column{i}", c.Type)).ToArray());
            }
        }
        else
        {
            var names = reader.Header.Fields ?? [];
            count = names.Length;
            if (report is not null && addColumns && count > 0)
            {
                _columns = report.BeginResultSet(names.Select(n => (n, typeof(string))).ToArray());
            }
        }

        if (_convert && _values.Length < count)
        {
            _values = new object[count];
            _states = new FieldState[count];
        }
    }

    /// <summary>
    /// Checks the current row. Returns false when it is rejected (only with <see cref="InvalidRowAction.Skip"/>);
    /// otherwise records it in the report when <paramref name="record"/> is true.
    /// </summary>
    public bool Accept(bool record)
    {
        if (_convert && !Convert())
        {
            return false;
        }
        if (record)
        {
            Record();
        }
        return true;
    }

    /// <summary>Records a row the caller accepted after <see cref="Accept"/> with record false.</summary>
    public void Record()
    {
        if (report is null)
        {
            return;
        }

        report.AddRow();
        var columns = _columns;
        if (columns is null)
        {
            return;
        }

        if (_convert)
        {
            for (var i = 0; i < columns.Length; i++)
            {
                switch (_states[i])
                {
                    case FieldState.Empty: columns[i].AddEmpty(); break;
                    case FieldState.Unconverted: columns[i].AddUnconverted(); break;
                    default: columns[i].AddValue(_values[i]); break;
                }
            }
            return;
        }

        for (var i = 0; i < columns.Length; i++)
        {
            if (reader.TryGetRawSpan(i, out var span) && span.Length > 0)
            {
                columns[i].AddText(span.Length);
            }
            else
            {
                columns[i].AddEmpty();
            }
        }
    }

    public void Reject(CsvConversionException error) => report?.Reject(error);

    // Converts every schema column of the current row. False when a field does not convert and the row is skipped.
    private bool Convert()
    {
        var count = reader.Schema.Columns.Count;
        for (var i = 0; i < count; i++)
        {
            _values[i] = null;
            if (!reader.TryGetRawSpan(i, out var span) || span.Length == 0)
            {
                _states[i] = FieldState.Empty;
                continue;
            }

            try
            {
                _values[i] = reader.GetValue(i);
                _states[i] = FieldState.Value;
            }
            catch (CsvConversionException e) when (skip)
            {
                report?.Reject(e);
                return false;
            }
            catch (Exception) when (!skip)
            {
                // Throw: the getter throws when the caller asks for this field, as without a report.
                _states[i] = FieldState.Unconverted;
            }
        }
        return true;
    }
}
