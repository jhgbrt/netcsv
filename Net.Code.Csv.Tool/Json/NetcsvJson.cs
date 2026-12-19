using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Json;

/// <summary>
/// The JSON settings of every netcsv output and of the schema contract: camelCase names, indented with two spaces and
/// <c>\n</c> line breaks, null values written, characters escaped only where JSON requires it (non-ASCII text is
/// written as is), and unknown properties rejected when reading.
/// </summary>
public static class NetcsvJson
{
    /// <summary>The source-generated serialization context with the netcsv settings.</summary>
    public static NetcsvJsonContext Context { get; } = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    });

    /// <summary>Serialize a value with the netcsv settings.</summary>
    public static string Serialize<T>(T value, JsonTypeInfo<T> typeInfo) => JsonSerializer.Serialize(value, typeInfo);
}

/// <summary>Source-generated JSON metadata for the netcsv outputs and the schema contract.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(SchemaContract))]
[JsonSerializable(typeof(InspectionJson))]
[JsonSerializable(typeof(PreviewJson))]
[JsonSerializable(typeof(ValidationJson))]
public sealed partial class NetcsvJsonContext : JsonSerializerContext;
