using System.Reflection;

namespace Net.Code.Csv;

/// <summary>The columns of a CSV file and how each one converts to a property; build one with <see cref="CsvSchemaBuilder"/> or <see cref="Schema"/>.</summary>
/// <param name="Columns">The columns, in the order of the file.</param>
public record CsvSchema(IList<CsvColumn> Columns)
{
    private string _signature;

    /// <summary>The column at position <paramref name="i"/>.</summary>
    /// <param name="i">The zero-based position of the column.</param>
    public CsvColumn this[int i] => Columns[i];

    /// <summary>The name of the column at position <paramref name="i"/>.</summary>
    /// <param name="i">The zero-based position of the column.</param>
    /// <returns>The column name.</returns>
    public string GetName(int i) => Columns[i].Name;

    /// <summary>The position of the column named <paramref name="name"/>: an exact match first, then one that ignores case.</summary>
    /// <param name="name">The column name.</param>
    /// <returns>The zero-based position, or -1 when there is no such column.</returns>
    public int GetOrdinal(string name)
    {
        for (var i = 0; i < Columns.Count; i++)
        {
            if (Columns[i].Name == name) return i;
        }
        for (var i = 0; i < Columns.Count; i++)
        {
            if (string.Equals(Columns[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    // Cached structural signature used for activator caching; avoids rebuilding schema metadata per call.
    internal string Signature
    {
        get
        {
            if (_signature != null)
            {
                return _signature;
            }

            var columns = Columns;
            var builder = new StringBuilder(columns.Count * 32);
            for (var i = 0; i < columns.Count; i++)
            {
                var column = columns[i];
                builder.Append(column.Name)
                    .Append('|')
                    .Append(column.PropertyName)
                    .Append('|')
                    .Append(column.Type.FullName)
                    .Append('|')
                    .Append(column.AllowNull)
                    .Append('|')
                    .Append(column.Format)
                    .Append(';');
            }

            _signature = builder.ToString();
            return _signature;
        }
    }
}

/// <summary>Converts the text of a field to a value.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="value">The text of the field.</param>
/// <returns>The value.</returns>
public delegate T CsvSpanConverter<out T>(ReadOnlySpan<char> value);

/// <summary>Converts the text of a field to a value, with a format.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="value">The text of the field.</param>
/// <param name="format">The format the text is written in.</param>
/// <returns>The value.</returns>
public delegate T CsvSpanConverterWithFormat<out T>(ReadOnlySpan<char> value, string format);

/// <summary>A column of a <see cref="CsvSchema"/>.</summary>
/// <param name="Name">The name of the column in the file.</param>
/// <param name="PropertyName">The name of the property the column maps to.</param>
/// <param name="Type">The type of the values.</param>
/// <param name="FromSpan">Converts the text of a field to a value.</param>
/// <param name="AllowNull">Whether an empty field is read as <see langword="null"/>.</param>
public record struct CsvColumn(
    string Name,
    string PropertyName,
    Type Type,
    CsvSpanConverter<object> FromSpan,
    bool AllowNull)
{
    /// <summary>The format the values are written in, or <see langword="null"/>.</summary>
    public string Format { get; init; }
}

/// <summary>Creates schemas from the public properties of types.</summary>
public static class Schema
{
    /// <summary>The schema of <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The type whose properties are the columns.</typeparam>
    /// <returns>The schema.</returns>
    public static CsvSchema From<T>() => new CsvSchemaBuilder().From<T>().Schema;
    /// <summary>The schema of <paramref name="t"/>.</summary>
    /// <param name="t">The type whose properties are the columns.</param>
    /// <returns>The schema.</returns>
    public static CsvSchema From(Type t) => new CsvSchemaBuilder().From(t).Schema;
    /// <summary>The schemas of two types, for a file with two result sets.</summary>
    /// <typeparam name="T1">The type of the first result set.</typeparam>
    /// <typeparam name="T2">The type of the second result set.</typeparam>
    /// <returns>The schemas, in order.</returns>
    public static CsvSchema[] From<T1, T2>() =>
    [
        new CsvSchemaBuilder().From<T1>().Schema,
        new CsvSchemaBuilder().From<T2>().Schema,
    ];
    /// <summary>The schemas of three types, for a file with three result sets.</summary>
    /// <typeparam name="T1">The type of the first result set.</typeparam>
    /// <typeparam name="T2">The type of the second result set.</typeparam>
    /// <typeparam name="T3">The type of the third result set.</typeparam>
    /// <returns>The schemas, in order.</returns>
    public static CsvSchema[] From<T1, T2, T3>() =>
    [
        new CsvSchemaBuilder().From<T1>().Schema,
        new CsvSchemaBuilder().From<T2>().Schema,
        new CsvSchemaBuilder().From<T3>().Schema,
    ];
}

/// <summary>Builds a <see cref="CsvSchema"/> column by column, or from the properties of a type.</summary>
/// <param name="cultureInfo">The culture that converts numbers and dates; <see langword="null"/> for the invariant culture.</param>
public class CsvSchemaBuilder(CultureInfo cultureInfo)
{
    private readonly List<CsvColumn> _columns = [];
    private readonly Converter _converter = new(cultureInfo ?? CultureInfo.InvariantCulture);

    /// <summary>A builder that converts with the invariant culture.</summary>
    public CsvSchemaBuilder() : this(CultureInfo.InvariantCulture)
    {
    }
    /// <summary>Adds a column with its own conversion.</summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="convert">Converts the text of a field to a value.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder Add<T>(string name, CsvSpanConverter<T> convert, bool allowNull)
    {
        _columns.Add(new(name, name, typeof(T), TypedSpanConverter<T>.Create(convert), allowNull));
        return this;
    }
    /// <summary>Adds a column with its own conversion.</summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="convert">Converts the text of a field to a value.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder Add<T>((string columnName, string propertyName) name, CsvSpanConverter<T> convert, bool allowNull)
    {
        _columns.Add(new(name.columnName, name.propertyName, typeof(T), TypedSpanConverter<T>.Create(convert), allowNull));
        return this;
    }

    private CsvSchemaBuilder Add<T>((string columnName, string propertyName) name, string format, CsvSpanConverterWithFormat<T> convert, bool allowNull)
    {
        _columns.Add(new(name.columnName, name.propertyName, typeof(T), TypedSpanConverter<T>.Create(s => convert(s, format), _converter.Culture), allowNull)
        {
            Format = format
        });
        return this;
    }


    private CsvSchemaBuilder Add((string columnName, string propertyName) name, Type type, bool allowNull)
    {
        _columns.Add(new(name.columnName, name.propertyName, type, s => _converter.FromSpan(type, s), allowNull));
        return this;
    }

    /// <summary>Adds a column of type <see cref="string"/>.</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddString((string columnName, string propertyName) name, bool allowNull = false) => Add(name, s => s.ToString(), allowNull);
    /// <summary>Adds a column of type <see cref="bool"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddBoolean((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToBoolean, allowNull);
    /// <summary>Adds a column of type <see cref="bool"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="true">The text that means <see langword="true"/>.</param>
    /// <param name="false">The text that means <see langword="false"/>.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddBoolean((string columnName, string propertyName) name, string @true, string @false, bool allowNull = false) => Add(name, $"{@true}|{@false}", _converter.ToBoolean, allowNull);
    /// <summary>Adds a column of type <see cref="bool"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="format">The texts for true and false, as <c>"true|false"</c> (for example <c>"yes|no"</c>).</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddBoolean((string columnName, string propertyName) name, string format, bool allowNull = false) => Add(name, format, _converter.ToBoolean, allowNull);
    /// <summary>Adds a column of type <see cref="short"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddInt16((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToInt16, allowNull);
    /// <summary>Adds a column of type <see cref="int"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddInt32((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToInt32, allowNull);
    /// <summary>Adds a column of type <see cref="long"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddInt64((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToInt64, allowNull);
    /// <summary>Adds a column of type <see cref="ushort"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddUInt16((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToUInt16, allowNull);
    /// <summary>Adds a column of type <see cref="uint"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddUInt32((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToUInt32, allowNull);
    /// <summary>Adds a column of type <see cref="ulong"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddUInt64((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToUInt64, allowNull);
    /// <summary>Adds a column of type <see cref="float"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddSingle((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToSingle, allowNull);
    /// <summary>Adds a column of type <see cref="double"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddDouble((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToDouble, allowNull);
    /// <summary>Adds a column of type <see cref="decimal"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddDecimal((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToDecimal, allowNull);
    /// <summary>Adds a column of type <see cref="char"/>.</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddChar((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToChar, allowNull);
    /// <summary>Adds a column of type <see cref="byte"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddByte((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToByte, allowNull);
    /// <summary>Adds a column of type <see cref="sbyte"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddSByte((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToSByte, allowNull);
    /// <summary>Adds a column of type <see cref="Guid"/>.</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddGuid((string columnName, string propertyName) name, bool allowNull = false) => Add(name, _converter.ToGuid, allowNull);
    /// <summary>Adds a column of type <see cref="DateTime"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="format">The .NET format string the values are written in, or <see langword="null"/> for any format the culture parses.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddDateTime((string columnName, string propertyName) name, string format = null, bool allowNull = false) => Add(name, format, _converter.ToDateTime, allowNull);
    /// <summary>Adds a column of type <see cref="DateTimeOffset"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="format">The .NET format string the values are written in, or <see langword="null"/> for any format the culture parses.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddDateTimeOffset((string columnName, string propertyName) name, string format = null, bool allowNull = false) => Add(name, format, _converter.ToDateTimeOffset, allowNull);
    /// <summary>Adds a column of type <see cref="TimeSpan"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column in the file and the name of the property it maps to.</param>
    /// <param name="format">The .NET format string the values are written in, or <see langword="null"/> for any format the culture parses.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddTimeSpan((string columnName, string propertyName) name, string format = null, bool allowNull = false) => Add(name, format, _converter.ToTimeSpan, allowNull);
    /// <summary>Adds a column of type <see cref="string"/>.</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddString(string name, bool allowNull = false) => Add((name, name), s => s.ToString(), allowNull);
    /// <summary>Adds a column of type <see cref="bool"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddBoolean(string name, bool allowNull = false) => Add((name, name), _converter.ToBoolean, allowNull);
    /// <summary>Adds a column of type <see cref="bool"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="true">The text that means <see langword="true"/>.</param>
    /// <param name="false">The text that means <see langword="false"/>.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddBoolean(string name, string @true, string @false, bool allowNull = false) => Add((name, name), $"{@true}|{@false}", _converter.ToBoolean, allowNull);
    /// <summary>Adds a column of type <see cref="bool"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="format">The texts for true and false, as <c>"true|false"</c> (for example <c>"yes|no"</c>).</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddBoolean(string name, string format, bool allowNull = false) => Add((name, name), format, _converter.ToBoolean, allowNull);
    /// <summary>Adds a column of type <see cref="short"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddInt16(string name, bool allowNull = false) => Add((name, name), _converter.ToInt16, allowNull);
    /// <summary>Adds a column of type <see cref="int"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddInt32(string name, bool allowNull = false) => Add((name, name), _converter.ToInt32, allowNull);
    /// <summary>Adds a column of type <see cref="long"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddInt64(string name, bool allowNull = false) => Add((name, name), _converter.ToInt64, allowNull);
    /// <summary>Adds a column of type <see cref="ushort"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddUInt16(string name, bool allowNull = false) => Add((name, name), _converter.ToUInt16, allowNull);
    /// <summary>Adds a column of type <see cref="uint"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddUInt32(string name, bool allowNull = false) => Add((name, name), _converter.ToUInt32, allowNull);
    /// <summary>Adds a column of type <see cref="ulong"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddUInt64(string name, bool allowNull = false) => Add((name, name), _converter.ToUInt64, allowNull);
    /// <summary>Adds a column of type <see cref="float"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddSingle(string name, bool allowNull = false) => Add((name, name), _converter.ToSingle, allowNull);
    /// <summary>Adds a column of type <see cref="double"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddDouble(string name, bool allowNull = false) => Add((name, name), _converter.ToDouble, allowNull);
    /// <summary>Adds a column of type <see cref="decimal"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddDecimal(string name, bool allowNull = false) => Add((name, name), _converter.ToDecimal, allowNull);
    /// <summary>Adds a column of type <see cref="char"/>.</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddChar(string name, bool allowNull = false) => Add((name, name), _converter.ToChar, allowNull);
    /// <summary>Adds a column of type <see cref="byte"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddByte(string name, bool allowNull = false) => Add((name, name), _converter.ToByte, allowNull);
    /// <summary>Adds a column of type <see cref="sbyte"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddSByte(string name, bool allowNull = false) => Add((name, name), _converter.ToSByte, allowNull);
    /// <summary>Adds a column of type <see cref="Guid"/>.</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddGuid(string name, bool allowNull = false) => Add((name, name), _converter.ToGuid, allowNull);
    /// <summary>Adds a column of type <see cref="DateTime"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="format">The .NET format string the values are written in, or <see langword="null"/> for any format the culture parses.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddDateTime(string name, string format = null, bool allowNull = false) => Add((name, name), format, _converter.ToDateTime, allowNull);
    /// <summary>Adds a column of type <see cref="DateTimeOffset"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="format">The .NET format string the values are written in, or <see langword="null"/> for any format the culture parses.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddDateTimeOffset(string name, string format = null, bool allowNull = false) => Add((name, name), format, _converter.ToDateTimeOffset, allowNull);
    /// <summary>Adds a column of type <see cref="TimeSpan"/> (converted with the builder's culture).</summary>
    /// <param name="name">The name of the column, which is also the name of the property it maps to.</param>
    /// <param name="format">The .NET format string the values are written in, or <see langword="null"/> for any format the culture parses.</param>
    /// <param name="allowNull">Whether an empty field is read as <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder AddTimeSpan(string name, string format = null, bool allowNull = false) => Add((name, name), format, _converter.ToTimeSpan, allowNull);

    /// <summary>Adds a column for each public property of <typeparamref name="T"/> (see <see cref="From(Type)"/>).</summary>
    /// <typeparam name="T">The type whose properties are the columns.</typeparam>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder From<T>()
    {
        var type = typeof(T);
        return From(type);
    }
    /// <summary>
    /// Adds a column for each public property of <paramref name="type"/>, named after the property or its
    /// <c>[Column]</c> attribute, with the format of its <see cref="CsvFormatAttribute"/>. Collection properties are left out.
    /// </summary>
    /// <param name="type">The type whose properties are the columns.</param>
    /// <returns>This builder.</returns>
    public CsvSchemaBuilder From(Type type)
    {
        var properties = type.GetPropertiesWithCsvFormat();
        foreach (var x in properties)
        {
            var (p, format) = x;
            bool allowNull = p.PropertyType.IsNullableType() || !p.PropertyType.IsValueType;
            var underlyingType = p.PropertyType.GetUnderlyingType();

            var columnName = p.GetCustomAttribute<System.ComponentModel.DataAnnotations.Schema.ColumnAttribute>(false)?.Name ?? p.Name;
            var propertyName = p.Name;

            if (underlyingType == typeof(string))
            {
                AddString((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(DateTime))
            {
                AddDateTime((columnName, propertyName), format, allowNull);
            }
            else if (underlyingType == typeof(DateTimeOffset))
            {
                AddDateTimeOffset((columnName, propertyName), format, allowNull);
            }
            else if (underlyingType == typeof(TimeSpan))
            {
                AddTimeSpan((columnName, propertyName), format, allowNull);
            }
            else if (underlyingType == typeof(decimal))
            {
                AddDecimal((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(double))
            {
                AddDouble((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(float))
            {
                AddSingle((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(long))
            {
                AddInt64((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(int))
            {
                AddInt32((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(short))
            {
                AddInt16((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(byte))
            {
                AddByte((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(sbyte))
            {
                AddSByte((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(char))
            {
                AddChar((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(ushort))
            {
                AddUInt16((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(uint))
            {
                AddUInt32((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(ulong))
            {
                AddUInt64((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(ushort))
            {
                AddUInt16((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(Guid))
            {
                AddGuid((columnName, propertyName), allowNull);
            }
            else if (underlyingType == typeof(bool))
            {
                AddBoolean((columnName, propertyName), format, allowNull);
            }
            else if (!typeof(IEnumerable).IsAssignableFrom(underlyingType))
            {
                Add((columnName, propertyName), underlyingType, allowNull);
            }
        }
        return this;
    }

    /// <summary>The schema of the columns added so far.</summary>
    public CsvSchema Schema => new([.. _columns]);
}


/// <summary>
/// Use this attribute to specify the format for boolean values (form: "True|False", e.g. "yes|no")
/// or DateTime, DateTimeOffset, or TimeSpan values (form: .Net format string)
/// </summary>
/// <param name="format">The format.</param>
[AttributeUsage(AttributeTargets.All, AllowMultiple = false)]
public class CsvFormatAttribute(string format) : Attribute
{
    /// <summary>The format.</summary>
    public string Format => format;
}
