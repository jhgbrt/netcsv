using System.Data;
using Net.Code.Csv.Impl;
using Net.Code.Csv.Tool.Contract;
using Net.Code.Csv.Tool.Json;

namespace Net.Code.Csv.Tool.Commands;

/// <summary>Which rows to preview.</summary>
/// <param name="Path">The CSV file.</param>
/// <param name="Overrides">Values to use instead of detecting them; null to detect everything.</param>
/// <param name="Offset">The zero-based index of the first data row to return.</param>
/// <param name="Rows">How many rows to return; more than <see cref="PreviewCommand.MaxRows"/> is capped.</param>
public sealed record PreviewRequest(
    string Path,
    DetectionOverrides? Overrides = null,
    int Offset = 0,
    int Rows = PreviewCommand.DefaultRows);

/// <summary>
/// Parsed rows of a file, read with the detected dialect (or the overrides), from an offset and capped: the MCP
/// server's <c>csv_preview</c>. Reads the inspection sample, then the file up to <c>offset + rows + 1</c> data rows.
/// </summary>
public static class PreviewCommand
{
    /// <summary>The number of rows returned when none is asked for.</summary>
    public const int DefaultRows = 20;

    /// <summary>The most rows one preview returns.</summary>
    public const int MaxRows = 100;

    /// <summary>The most characters of one value; longer values are cut and listed in <see cref="PreviewRowJson.Truncated"/>.</summary>
    public const int MaxValueLength = 200;

    // Rows with too few fields are shown with nulls for the missing fields instead of ending the preview.
    private static readonly CsvBehaviour Behaviour = CsvBehaviour.Default with { MissingFieldAction = MissingFieldAction.ReplaceByNull };

    /// <summary>Read the rows.</summary>
    /// <exception cref="NetcsvException">The file cannot be read, or an option is invalid.</exception>
    public static PreviewJson Run(PreviewRequest request)
    {
        if (request.Offset < 0) throw new NetcsvException($"The offset must be 0 or more, not {request.Offset}.");
        if (request.Rows < 1) throw new NetcsvException($"The number of rows must be at least 1, not {request.Rows}.");
        var count = Math.Min(request.Rows, MaxRows);

        var inspection = InspectCommand.Run(new InspectRequest(request.Path, request.Overrides)).Inspection;
        var rows = new List<PreviewRowJson>();
        var more = false;
        using (var reader = InputFile.Read(request.Path, path => ReadCsv.FromFile(inspection.Dialect, path, behaviour: Behaviour)))
        {
            try
            {
                var index = 0L;
                while (reader.Read())
                {
                    if (index++ < request.Offset) continue;
                    if (rows.Count == count)
                    {
                        more = true;
                        break;
                    }
                    rows.Add(ReadRow(reader));
                }
            }
            catch (MalformedCsvException e)
            {
                // With missing fields replaced by null the reader does not throw this for any input tried; should it,
                // the message leaves out the exception's own, which quotes raw file content.
                throw new NetcsvException($"Line {e.LineNumber} cannot be parsed (field {e.FieldNumber}).", e);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new NetcsvException($"Cannot read '{request.Path}': {e.Message}", e);
            }
        }

        return new PreviewJson(
            SchemaContractMapping.ToContract(inspection.Dialect),
            inspection.Columns.Select(c => c.Name).ToList(),
            request.Offset,
            request.Rows,
            request.Rows > MaxRows,
            rows,
            more);
    }

    private static PreviewRowJson ReadRow(IDataReader reader)
    {
        var values = new string?[reader.FieldCount];
        var truncated = new List<int>();
        for (var i = 0; i < values.Length; i++)
        {
            var value = reader.IsDBNull(i) ? null : reader.GetString(i);
            if (value is { Length: > MaxValueLength })
            {
                // Do not split a surrogate pair.
                var length = char.IsHighSurrogate(value[MaxValueLength - 1]) ? MaxValueLength - 1 : MaxValueLength;
                value = value[..length];
                truncated.Add(i);
            }
            values[i] = value;
        }
        return new PreviewRowJson(reader.GetLineNumber(), values, truncated);
    }
}
