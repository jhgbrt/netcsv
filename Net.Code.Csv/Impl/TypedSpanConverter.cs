namespace Net.Code.Csv.Impl;

/// <summary>
/// The culture-carrying part of <see cref="TypedSpanConverter{T}"/>, reachable without knowing <c>T</c>.
/// </summary>
internal abstract class TypedSpanConverter
{
    protected TypedSpanConverter(CultureInfo culture) => Culture = culture;

    /// <summary>The culture of the conversion, or null when it is a caller's function.</summary>
    public CultureInfo Culture { get; }

    protected abstract CsvSpanConverter<object> FromSpan { get; }

    /// <summary>
    /// Returns the culture of a column's <see cref="CsvColumn.FromSpan"/> delegate when it was created by
    /// <see cref="TypedSpanConverter{T}.Create"/> from one of the library's conversions; otherwise null.
    /// </summary>
    public static CultureInfo CultureOf(CsvSpanConverter<object> fromSpan)
        => fromSpan?.Target is TypedSpanConverter typed && ReferenceEquals(typed.FromSpan, fromSpan)
            ? typed.Culture
            : null;
}

/// <summary>
/// Holds a strongly typed span converter for a schema column. The column's public
/// <see cref="CsvColumn.FromSpan"/> delegate is bound to this instance, so the typed
/// converter can be recovered from that delegate without adding members to
/// <see cref="CsvColumn"/>, and the typed read paths can avoid boxing.
/// </summary>
internal sealed class TypedSpanConverter<T> : TypedSpanConverter
{
    private readonly CsvSpanConverter<T> _convert;
    private readonly CsvSpanConverter<object> _fromSpan;

    private TypedSpanConverter(CsvSpanConverter<T> convert, CultureInfo culture)
        : base(culture)
    {
        _convert = convert;
        _fromSpan = ToObject;
    }

    protected override CsvSpanConverter<object> FromSpan => _fromSpan;

    private object ToObject(ReadOnlySpan<char> value) => _convert(value);

    /// <summary>
    /// Creates the boxing <see cref="CsvSpanConverter{T}"/> of object to store in <see cref="CsvColumn.FromSpan"/>.
    /// The culture is the given one or, when <paramref name="convert"/> is a method of the library's converter, its culture.
    /// </summary>
    public static CsvSpanConverter<object> Create(CsvSpanConverter<T> convert, CultureInfo culture = null)
        => new TypedSpanConverter<T>(convert, culture ?? (convert?.Target as Converter)?.Culture)._fromSpan;

    /// <summary>
    /// Returns the typed converter behind <paramref name="fromSpan"/> when that delegate is exactly
    /// the one created by <see cref="Create"/> for <typeparamref name="T"/>; otherwise null
    /// (e.g. a user-supplied or combined delegate), in which case callers use the object path.
    /// </summary>
    public static CsvSpanConverter<T> TryGet(CsvSpanConverter<object> fromSpan)
        => fromSpan?.Target is TypedSpanConverter<T> typed && ReferenceEquals(typed._fromSpan, fromSpan)
            ? typed._convert
            : null;
}
