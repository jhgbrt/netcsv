using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Json;

/// <summary>
/// The JSON settings of every netcsv output and of the schema contract: camelCase names, indented with two spaces and
/// <c>\n</c> line breaks, null values written, characters escaped only where JSON requires it (non-ASCII text is
/// written as is), and unknown properties rejected when reading.
/// </summary>
public static class ContractJson
{
    /// <summary>The source-generated serialization context of the schema contract, with the netcsv settings.</summary>
    public static ContractJsonContext Context { get; } = new(CreateOptions());

    /// <summary>
    /// New options with the netcsv settings. A context takes its own instance, so the tool's context for its other
    /// outputs (<c>NetcsvJson</c>) uses these settings too.
    /// </summary>
    public static JsonSerializerOptions CreateOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };
}

/// <summary>Source-generated JSON metadata for the schema contract.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(SchemaContract))]
public sealed partial class ContractJsonContext : JsonSerializerContext;
