namespace Net.Code.Csv;

/// <summary>
/// What the reader does with a row it cannot read: a line that fails to parse
/// (<see cref="MalformedCsvException"/>, including <see cref="MissingFieldCsvException"/>) or a row with a field that
/// fails to convert (<see cref="CsvConversionException"/>).
/// </summary>
public enum InvalidRowAction
{
    /// <summary>Throw the exception and stop reading. The default.</summary>
    Throw = 0,
    /// <summary>
    /// Leave the row out and continue with the next line. Pass a <see cref="CsvReadReport"/> to see what was left
    /// out; without one, rows are skipped silently. A bad header line still throws.
    /// </summary>
    Skip = 1,
}
