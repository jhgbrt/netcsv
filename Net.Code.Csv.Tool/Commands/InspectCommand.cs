using Net.Code.Csv.Tool.Json;

namespace Net.Code.Csv.Tool.Commands;

/// <summary>What to inspect.</summary>
/// <param name="Path">The CSV file.</param>
/// <param name="Overrides">Values to use instead of detecting them; null to detect everything.</param>
public sealed record InspectRequest(string Path, DetectionOverrides? Overrides = null);

/// <summary>
/// <c>netcsv inspect</c>: inspects a file with <see cref="CsvInspector"/>. Independent of the command line, so that
/// other surfaces (the MCP server) give exactly the same result.
/// </summary>
public static class InspectCommand
{
    /// <summary>Inspect the file.</summary>
    /// <exception cref="NetcsvException">The file cannot be read or an override is invalid.</exception>
    public static InspectResult Run(InspectRequest request)
    {
        Encodings.EnsureRegistered();
        var options = (request.Overrides ?? DetectionOverrides.None).ToInspectOptions();
        var inspection = InputFile.Read(request.Path, path => CsvInspector.InspectFile(path, options));
        return new InspectResult(inspection);
    }
}

/// <summary>The result of <see cref="InspectCommand"/>, with its text and JSON forms.</summary>
public sealed class InspectResult(CsvInspection inspection)
{
    /// <summary>The library's inspection.</summary>
    public CsvInspection Inspection { get; } = inspection;

    /// <summary>The object that <see cref="ToJson"/> serializes.</summary>
    public InspectionJson Json { get; } = InspectionJson.From(inspection);

    /// <summary>The text report: <see cref="CsvInspection.ToString"/>, ending with a line break.</summary>
    public string ToText() => Inspection.ToString();

    /// <summary>The JSON object, indented, ending with a line break.</summary>
    public string ToJson() => NetcsvJson.Serialize(Json, NetcsvJson.Context.InspectionJson) + "\n";
}
