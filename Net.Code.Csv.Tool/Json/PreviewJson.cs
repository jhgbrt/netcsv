using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Json;

/// <summary>
/// The result of <c>csv_preview</c>: parsed rows of a file from an offset. Values are file content.
/// </summary>
/// <param name="Dialect">The dialect the rows were read with.</param>
/// <param name="Columns">The column names, as in <c>csv_inspect</c>.</param>
/// <param name="Offset">The zero-based index of the first data row returned.</param>
/// <param name="RowsRequested">The number of rows asked for.</param>
/// <param name="RowsCapped">Whether more rows were asked for than one preview returns.</param>
/// <param name="Rows">The rows, in file order.</param>
/// <param name="More">Whether the file has rows after the last one returned.</param>
/// <param name="Error">The line that could not be parsed, if the preview stopped early; otherwise null.</param>
public sealed record PreviewJson(
    DialectContract Dialect,
    IReadOnlyList<string> Columns,
    int Offset,
    int RowsRequested,
    bool RowsCapped,
    IReadOnlyList<PreviewRowJson> Rows,
    bool More,
    PreviewErrorJson? Error);

/// <summary>One parsed row.</summary>
/// <param name="Line">The line number, counting from 1, as in <see cref="CsvConversionException.LineNumber"/>.</param>
/// <param name="Values">The field values; null for a field missing from a short row.</param>
/// <param name="Truncated">The indexes of the values cut to <c>PreviewCommand.MaxValueLength</c> characters.</param>
public sealed record PreviewRowJson(long Line, IReadOnlyList<string?> Values, IReadOnlyList<int> Truncated);

/// <summary>Where the preview stopped because a line could not be parsed.</summary>
public sealed record PreviewErrorJson(long Line, string Message);
