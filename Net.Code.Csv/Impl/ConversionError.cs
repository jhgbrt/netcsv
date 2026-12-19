namespace Net.Code.Csv.Impl;

/// <summary>Builds the <see cref="CsvConversionException"/> for a field that failed to convert, with its hint.</summary>
internal static class ConversionError
{
    /// <summary>
    /// True for an exception a conversion throws when the text does not fit the target type: a
    /// <see cref="FormatException"/> (not already a <see cref="CsvConversionException"/>) or an
    /// <see cref="OverflowException"/> for a value out of range.
    /// </summary>
    public static bool IsConversionFailure(Exception e)
        => e is OverflowException || (e is FormatException && e is not CsvConversionException);

    /// <param name="lineNumber">The line of the record, counting from 1.</param>
    /// <param name="fieldNumber">The position of the field in the line, counting from 0.</param>
    /// <param name="columnName">The column the field was read for.</param>
    /// <param name="rawValue">The text of the field.</param>
    /// <param name="targetType">The type it was converted to.</param>
    /// <param name="format">The format used, or null.</param>
    /// <param name="culture">The culture used, or null when the conversion is a caller's function.</param>
    /// <param name="delimiter">The configured delimiter.</param>
    /// <param name="converts">Converts a piece of text the same way, for the wrong-delimiter hint; may throw.</param>
    /// <param name="inner">The exception the conversion threw.</param>
    public static CsvConversionException Create(
        long lineNumber,
        int fieldNumber,
        string columnName,
        string rawValue,
        Type targetType,
        string format,
        CultureInfo culture,
        char? delimiter,
        Func<string, bool> converts,
        Exception inner)
    {
        var hint = ErrorHints.For(rawValue, targetType, format, culture, delimiter, converts);
        return new CsvConversionException(lineNumber, fieldNumber, columnName, rawValue, targetType, format, culture?.Name, hint, inner);
    }
}
