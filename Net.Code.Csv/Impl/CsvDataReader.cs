using Net.Code.Csv;
using static System.Data.Common.SchemaTableColumn;
using static System.Data.Common.SchemaTableOptionalColumn;

namespace Net.Code.Csv.Impl;
interface ICsvParser
{
    CsvHeader Header { get; }
    bool IsAtEnd { get; }
    int FieldCount { get; }
    int LineNumber { get; }
    IEnumerator<CsvLineSlice> GetEnumerator();
    void Dispose();
}

internal class CsvDataReader : IDataReader
{
    private readonly TextReader _reader;
    private readonly Converter _converter;
    private readonly CsvLayout _layout;
    private readonly CsvBehaviour _behaviour;
    private readonly BufferedCharReader _charReader;
    private readonly CsvSpanConverter<bool> _booleanConverter;
    private readonly CsvSpanConverter<byte> _byteConverter;
    private readonly CsvSpanConverter<char> _charConverter;
    private readonly CsvSpanConverter<Guid> _guidConverter;
    private readonly CsvSpanConverter<short> _int16Converter;
    private readonly CsvSpanConverter<int> _int32Converter;
    private readonly CsvSpanConverter<long> _int64Converter;
    private readonly CsvSpanConverter<float> _singleConverter;
    private readonly CsvSpanConverter<double> _doubleConverter;
    private readonly CsvSpanConverter<decimal> _decimalConverter;
    private readonly CsvSpanConverter<DateTime> _dateTimeConverter;
    private CsvHeader _header => _parser.Header;
    private CsvLineSlice _line;
    private ICsvParser _parser;
    private bool _isDisposed;
    private IEnumerator<CsvLineSlice> _enumerator;
    private IEnumerator<CsvSchema> _schemas;
    private CsvSchema _schema;
    private int[] _sourceOrdinals;
    private bool _eof;
    // Null unless the read has a report or skips invalid rows: on the default path, Read() only tests it for null.
    private readonly ReaderRowCheck _rows;
    private readonly CsvReadReport _report;
    private readonly Action<MalformedCsvException, string> _onRejected;
    // Lines read by the parsers of earlier result sets: each result set starts a new parser, which counts from 1.
    private long _lineOffset;
    // The values of the current row, by schema ordinal, converted by the row check in Read(). Null unless there is a
    // schema and a report or Skip: on the default path a getter with a schema tests it for null, nothing more. An
    // entry that is NotConverted (an empty field, or one that did not convert) is converted by the getter, as without
    // a report.
    private object[] _rowValues;
    internal static readonly object NotConverted = new();
    internal CsvSchema Schema => _schema;
    internal CsvHeader Header => _header;
    internal Converter Converter => _converter;
    internal CsvLineSlice CurrentLine => _line;
    /// <summary>The line number (from 1) in the input of the current record, across result sets.</summary>
    internal long LineNumber => _lineOffset + _parser.LineNumber;
    internal char Delimiter => _layout.Delimiter;
    public CsvDataReader(TextReader reader, CsvLayout csvLayout, CsvBehaviour csvBehaviour, CultureInfo cultureInfo, CsvReadReport report = null)
    {
        _report = report;
        if (report is not null || csvBehaviour.InvalidRowAction == InvalidRowAction.Skip)
        {
            _rows = new ReaderRowCheck(this, report, csvBehaviour.InvalidRowAction == InvalidRowAction.Skip);
        }
        if (report is not null)
        {
            // A method group, not a lambda: a lambda capturing the parameter would allocate on every read.
            _onRejected = RejectLine;
        }
        _reader = reader;
        _layout = csvLayout;
        _behaviour = csvBehaviour;
        _charReader = new BufferedCharReader(reader);
        _converter = new Converter(cultureInfo ?? CultureInfo.InvariantCulture);
        _booleanConverter = _converter.ToBoolean;
        _byteConverter = _converter.ToByte;
        _charConverter = _converter.ToChar;
        _guidConverter = _converter.ToGuid;
        _int16Converter = _converter.ToInt16;
        _int32Converter = _converter.ToInt32;
        _int64Converter = _converter.ToInt64;
        _singleConverter = _converter.ToSingle;
        _doubleConverter = _converter.ToDouble;
        _decimalConverter = _converter.ToDecimal;
        _dateTimeConverter = _converter.ToDateTime;
        _schemas = _layout.Schemas.GetEnumerator();
        InitializeResultSet();
    }

    private void InitializeResultSet()
    {
        _parser = CsvParserFactory.Create(_reader, _charReader, _layout, _behaviour, _onRejected);
        _line = CsvLineSlice.Empty;
        _enumerator = _parser.GetEnumerator();
        if (_schemas?.MoveNext() ?? false)
            _schema = _schemas.Current;
        _sourceOrdinals = BuildSourceOrdinals(_schema, _header);
        // A parser created at the end of the input, or between two empty lines, starts no result set (see Read), so
        // it gets no columns.
        _rows?.BeginResultSet(addColumns: !_parser.IsAtEnd && _header.Length > 0);
    }

    // Maps schema column ordinal -> ordinal in the current header (or the column ordinal itself
    // when the name is not in the header). Rebuilt per result set, since header and schema may change.
    // Entries of -1 mark columns that must be resolved through the slow path.
    private static int[] BuildSourceOrdinals(CsvSchema schema, CsvHeader header)
    {
        if (schema is null)
        {
            return null;
        }

        var columns = schema.Columns;
        var map = new int[columns.Count];
        for (var i = 0; i < map.Length; i++)
        {
            var name = columns[i].Name;
            map[i] = name is null ? -1 : header.TryGetIndex(name, out var j) ? j : i;
        }
        return map;
    }

    private int GetIndex(int i)
    {
        if (_schema is null)
        {
            return i;
        }

        var map = _sourceOrdinals;
        if ((uint)i < (uint)map.Length)
        {
            var j = map[i];
            if (j >= 0)
            {
                return j;
            }
        }

        return _header.TryGetIndex(GetName(i), out var k) ? k : i;
    }
    private CsvField GetField(int i) => _line.GetField(GetIndex(i));
    private string GetRawValue(int i) => GetField(i).GetString();
    private ReadOnlySpan<char> GetRawValueSpan(int i, out bool isNull)
    {
        var field = GetField(i);
        isNull = field.IsNull;
        return field.Span;
    }

    private bool TryGetSpan(int i, out ReadOnlySpan<char> span)
    {
        span = GetRawValueSpan(i, out var isNull);
        return !isNull && span.Length > 0;
    }

    internal string GetStringRaw(int i)
    {
        return TryGetSpan(i, out var span) ? span.ToString() : null;
    }

    internal T GetSchemaRaw<T>(int i)
    {
        var field = GetField(i);
        var span = field.Span;
        if (field.IsNull || span.Length == 0)
        {
            return default;
        }

        if (TryGetConverted<T>(i, out var converted))
        {
            return converted;
        }

        var fromSpan = _schema[i].FromSpan;
        var typed = TypedSpanConverter<T>.TryGet(fromSpan);
        return typed is not null ? typed(span) : (T)fromSpan(span);
    }

    internal T? GetSchemaNullableRaw<T>(int i) where T : struct
    {
        if (!TryGetSpan(i, out var span))
        {
            return null;
        }

        if (TryGetConverted<T>(i, out var converted))
        {
            return converted;
        }

        var fromSpan = _schema[i].FromSpan;
        var typed = TypedSpanConverter<T>.TryGet(fromSpan);
        return typed is not null ? typed(span) : (T)fromSpan(span);
    }

    public string GetName(int i) => _schema?.GetName(i) ?? _header[i];

    public string GetDataTypeName(int i) => GetFieldType(i).FullName;

    public Type GetFieldType(int i) => _schema?[i].Type ?? typeof(string);

    /// <summary>
    /// Sets the array in which the row check of <see cref="Read"/> keeps the converted values of the current row, or
    /// null when it converts nothing. Its entries are <see cref="NotConverted"/> until the check fills them.
    /// </summary>
    internal void KeepConvertedValues(object[] values) => _rowValues = values;

    // The value of schema column i of the current row, as the row check in Read() converted it. False when the check
    // did not run or did not convert it, or when the value is not a T (a text column read with GetInt32 converts the
    // text, as without a report).
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private bool TryGetConverted<T>(int i, out T value)
    {
        if (_rowValues is { } values && (uint)i < (uint)values.Length && values[i] is T converted)
        {
            value = converted;
            return true;
        }
        value = default;
        return false;
    }

    public object GetValue(int i)
    {
        if (_schema is null)
        {
            return GetRawValue(i);
        }

        if (_rowValues is { } values && (uint)i < (uint)values.Length && values[i] is var value && value != NotConverted)
        {
            return value;
        }

        var span = GetRawValueSpan(i, out var isNull);
        if (isNull)
        {
            return null;
        }
        if (span.Length == 0)
        {
            return null;
        }

        var column = _schema[i];
        try
        {
            return column.FromSpan(span);
        }
        catch (Exception e) when (ConversionError.IsConversionFailure(e))
        {
            throw CreateConversionException(i, column.Type, e);
        }
    }

    /// <summary>
    /// Describes a field of the current record that failed to convert to <paramref name="targetType"/>, using the
    /// schema column's conversion (or, without a schema or for a text column, <paramref name="convert"/>).
    /// </summary>
    internal CsvConversionException CreateConversionException(int i, Type targetType, Exception inner, Func<string, object> convert = null)
    {
        var index = GetIndex(i);
        var raw = _line.GetField(index).GetString();
        string format = null;
        CultureInfo culture = _converter.Culture;
        Func<string, bool> converts = convert is null ? null : s => convert(s) is not null;
        if (_schema is not null)
        {
            var column = _schema[i];
            if (column.Type != typeof(string) || convert is null)
            {
                format = column.Format;
                culture = TypedSpanConverter.CultureOf(column.FromSpan);
                converts = s => column.FromSpan(s.AsSpan()) is not null;
            }
        }

        return ConversionError.Create(LineNumber, index, GetName(i), raw, targetType, format, culture, Delimiter, converts, inner);
    }

    public int GetValues(object[] values)
    {
        if (values == null)
        {
            throw new ArgumentNullException(nameof(values));
        }

        if (values.Length < _line.Length)
        {
            throw new ArgumentException(string.Format(CultureInfo.InvariantCulture, "input array is too small. Expected at least {0}", _line.Length), nameof(values));
        }

        var n = _schema is not null ? _schema.Columns.Count : _line.Length;

        for (var i = 0; i < n; i++)
        {
            values[i] = GetValue(i);
        }

        return _line.Length;
    }

    public int GetOrdinal(string name)
    {
        var index = -1;
        if (_schema != null ? (index = _schema.GetOrdinal(name)) < 0 : !_header.TryGetIndex(name, out index))
        {
            throw new ArgumentException($"'{name}' field header not found", nameof(name));
        }

        return index;
    }

    public bool GetBoolean(int i) => GetValue(i, _booleanConverter);
    public byte GetByte(int i) => GetValue(i, _byteConverter);

    public long GetBytes(int i, long fieldOffset, byte[] buffer, int bufferOffset, int length)
    {
        var value = Convert.FromBase64String(GetRawValue(i));

        int copied = 0;
        for (var j = 0; j < length; j++)
        {
            if (j + fieldOffset >= value.Length) break;
            if (j + bufferOffset >= buffer.Length) break;
            buffer[j + bufferOffset] = value[j + (int)fieldOffset];
            copied++;
        }

        return copied;
    }

    public char GetChar(int i) => GetValue(i, _charConverter);

    public long GetChars(int i, long fieldOffset, char[] buffer, int bufferOffset, int length)
    {
        var value = GetString(i);
        int copied = 0;
        for (var j = 0; j < length; j++)
        {
            if (j + fieldOffset >= value.Length) break;
            if (j + bufferOffset >= buffer.Length) break;
            buffer[j + bufferOffset] = value[j + (int)fieldOffset];
            copied++;
        }

        return copied;
    }

    public Guid GetGuid(int i) => GetValue(i, _guidConverter);

    public short GetInt16(int i) => GetValue(i, _int16Converter);

    public int GetInt32(int i) => GetValue(i, _int32Converter);

    public long GetInt64(int i) => GetValue(i, _int64Converter);

    public float GetFloat(int i) => GetValue(i, _singleConverter);

    public double GetDouble(int i) => GetValue(i, _doubleConverter);

    public string GetString(int i) => GetValue(i, s => s.ToString());

    public decimal GetDecimal(int i) => GetValue(i, _decimalConverter);

    public DateTime GetDateTime(int i) => GetValue(i, _dateTimeConverter);

    IDataReader IDataRecord.GetData(int i) => i == 0 ? this : null;

    public bool IsDBNull(int i) => GetValue(i) is null;

    public int FieldCount => _parser.FieldCount;

    object IDataRecord.this[int i] => GetValue(i);

    object IDataRecord.this[string name] => GetValue(GetOrdinal(name));

    private T GetValue<T>(int i, CsvSpanConverter<T> convert)
    {
        try
        {
            return GetValueCore(i, convert);
        }
        catch (Exception e) when (ConversionError.IsConversionFailure(e))
        {
            throw CreateConversionException(i, e, convert);
        }
    }

    // Separate from GetValue<T>: a lambda there would capture its parameter, and C# allocates the closure for a captured
    // parameter on every call, including the ones that succeed.
    private CsvConversionException CreateConversionException<T>(int i, Exception inner, CsvSpanConverter<T> convert)
        => CreateConversionException(i, typeof(T), inner, s => convert(s.AsSpan()));

    private T GetValueCore<T>(int i, CsvSpanConverter<T> convert)
    {
        var span = GetRawValueSpan(i, out var isnull);

        if (_schema is not null)
        {
            if (isnull || span.Length == 0)
            {
                return default;
            }

            if (TryGetConverted<T>(i, out var converted))
            {
                return converted;
            }

            var column = _schema[i];
            if (column.Type == typeof(string) && typeof(T) != typeof(string))
            {
                return convert(span);
            }

            var typed = TypedSpanConverter<T>.TryGet(column.FromSpan);
            if (typed is not null)
            {
                // Mirrors the object path below: a null result falls through to convert(empty span).
                var typedValue = typed(span);
                return typedValue is not null ? typedValue : convert(default);
            }

            var schemaValue = column.FromSpan(span);
            if (schemaValue is T schemaValueTyped2) return schemaValueTyped2;
            return convert(((string)schemaValue).AsSpan());
        }
        else if (isnull)
        {
            var value = GetValue(i);
            if (value is T rawValueTyped) return rawValueTyped;
            return convert(((string)value).AsSpan());
        }

        return convert(span);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _parser.Dispose();
        _parser = null;
        _eof = true;
        _isDisposed = true;
    }

    public void Close() => Dispose();

    public DataTable GetSchemaTable()
    {
        var schema = new DataTable("SchemaTable");
        try
        {
            schema.Locale = CultureInfo.InvariantCulture;
            if (FieldCount > 0)
                schema.MinimumCapacity = FieldCount;
            schema.Columns.Add(AllowDBNull, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(BaseColumnName, typeof(string)).ReadOnly = true;
            schema.Columns.Add(BaseSchemaName, typeof(string)).ReadOnly = true;
            schema.Columns.Add(BaseTableName, typeof(string)).ReadOnly = true;
            schema.Columns.Add(ColumnName, typeof(string)).ReadOnly = true;
            schema.Columns.Add(ColumnOrdinal, typeof(int)).ReadOnly = true;
            schema.Columns.Add(ColumnSize, typeof(int)).ReadOnly = true;
            schema.Columns.Add(DataType, typeof(object)).ReadOnly = true;
            schema.Columns.Add(IsAliased, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(IsExpression, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(IsKey, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(IsLong, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(IsUnique, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(NumericPrecision, typeof(short)).ReadOnly = true;
            schema.Columns.Add(NumericScale, typeof(short)).ReadOnly = true;
            schema.Columns.Add(ProviderType, typeof(int)).ReadOnly = true;
            schema.Columns.Add(BaseCatalogName, typeof(string)).ReadOnly = true;
            schema.Columns.Add(BaseServerName, typeof(string)).ReadOnly = true;
            schema.Columns.Add(IsAutoIncrement, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(IsHidden, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(IsReadOnly, typeof(bool)).ReadOnly = true;
            schema.Columns.Add(IsRowVersion, typeof(bool)).ReadOnly = true;

            string[] columnNames =
                _schema is null ? _header.Fields : _schema.Columns.Select(c => c.Name).ToArray();

            // null marks columns that will change for each row
            object[] schemaRow =
                                 [
                                         true, // 00- AllowDBNull
                                         null, // 01- BaseColumnName
                                         null, // 02- BaseSchemaName
                                         null, // 03- BaseTableName
                                         null, // 04- ColumnName
                                         null, // 05- ColumnOrdinal
                                         int.MaxValue, // 06- ColumnSize
                                         null, // 07- DataType
                                         false, // 08- IsAliased
                                         false, // 09- IsExpression
                                         false, // 10- IsKey
                                         false, // 11- IsLong
                                         false, // 12- IsUnique
                                         null, // 13- NumericPrecision
                                         null, // 14- NumericScale
                                         0, // 15- ProviderType
                                         null, // 16- BaseCatalogName
                                         null, // 17- BaseServerName
                                         false, // 18- IsAutoIncrement
                                         false, // 19- IsHidden
                                         true, // 20- IsReadOnly
                                         false // 21- IsRowVersion
                                 ];

            for (var i = 0; i < columnNames.Length; i++)
            {
                schemaRow[0] = _schema?[i].AllowNull ?? true;
                schemaRow[4] = columnNames[i]; // Column name
                schemaRow[5] = i; // Column ordinal
                schemaRow[7] = _schema?[i].Type ?? typeof(string);
                schema.Rows.Add(schemaRow);
            }
        }
        catch
        {
            schema.Dispose();
            throw;
        }
        return schema;
    }

    public bool NextResult()
    {
        while (!_line.IsEmpty && Read())
        {}
        return !_eof;
    }

    public bool Read()
    {
        if (!ReadLine())
        {
            return false;
        }
        return _rows is null || AcceptOrReadNext(record: true);
    }

    /// <summary>
    /// Like <see cref="Read"/>, but with <paramref name="record"/> false the row is not yet counted in the report: typed
    /// reading converts it first, then calls <see cref="RecordRow"/> or <see cref="RejectRow"/>.
    /// </summary>
    internal bool ReadRow(bool record) => ReadLine() && (_rows is null || AcceptOrReadNext(record));

    /// <summary>Counts the current row in the report, after <see cref="ReadRow"/> with record false.</summary>
    internal void RecordRow() => _rows?.Record();

    /// <summary>Records a row that typed reading could not convert, after <see cref="ReadRow"/> with record false.</summary>
    internal void RejectRow(CsvConversionException error) => _rows?.Reject(error);

    /// <summary>Whether rows that fail are skipped (<see cref="InvalidRowAction.Skip"/>).</summary>
    internal bool SkipsInvalidRows => _behaviour.InvalidRowAction == InvalidRowAction.Skip;

    /// <summary>The raw text of field <paramref name="i"/> (by schema ordinal); false when it is null or missing.</summary>
    internal bool TryGetRawSpan(int i, out ReadOnlySpan<char> span)
    {
        var index = GetIndex(i);
        if (index >= _line.Length)
        {
            span = default;
            return false;
        }

        var field = _line.GetField(index);
        span = field.Span;
        return !field.IsNull;
    }

    // Parser line numbers restart in each result set; the report counts across them.
    private void RejectLine(MalformedCsvException error, string column) => _report.Reject(error, column, _lineOffset);

    private bool AcceptOrReadNext(bool record)
    {
        do
        {
            if (_rows.Accept(record))
            {
                return true;
            }
        }
        while (ReadLine());
        return false;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private bool ReadLine()
    {
        if (_eof)
        {
            return false;
        }
        if (!_enumerator.MoveNext())
        {
            _eof = true;
            _report?.Complete();
            return false;
        }

        _line = _enumerator.Current;

        if (_line.IsEmpty && _behaviour.EmptyLineAction == EmptyLineAction.NextResult)
        {
            // Further empty lines separate nothing; the end of the input starts no result set
            // (a file that ends with a line break would otherwise report an empty last one).
            do
            {
                _lineOffset += _parser.LineNumber;
                InitializeResultSet();
            }
            while (_header.Length == 0 && !_parser.IsAtEnd);

            if (_parser.IsAtEnd)
            {
                _eof = true;
                _report?.Complete();
            }
            return false;
        }

        return true;
    }

    public bool HasRows => !_eof;

    public int Depth => 0;
    public bool IsClosed => _isDisposed;
    public int RecordsAffected => -1; // For SELECT statements, -1 must be returned.
}
