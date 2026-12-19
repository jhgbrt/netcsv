using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Commands;

/// <summary>What to write a schema for.</summary>
/// <param name="Path">The CSV file.</param>
/// <param name="Overrides">Values to use instead of detecting them; null to detect everything.</param>
/// <param name="CSharpTypeName">Write the source of a C# record with this name instead of the JSON contract.</param>
/// <param name="Namespace">The namespace of the C# record; null for none. Only with <paramref name="CSharpTypeName"/>.</param>
public sealed record SchemaRequest(
    string Path,
    DetectionOverrides? Overrides = null,
    string? CSharpTypeName = null,
    string? Namespace = null);

/// <summary>
/// <c>netcsv schema</c>: inspects a file and turns the inspection into a JSON schema contract or C# record source.
/// Independent of the command line, so that other surfaces give exactly the same result.
/// </summary>
public static class SchemaCommand
{
    /// <summary>Inspect the file and write its schema.</summary>
    /// <exception cref="NetcsvException">
    /// The file cannot be read, an override is invalid, or the type name or namespace is not a valid C# name.
    /// </exception>
    public static SchemaResult Run(SchemaRequest request)
    {
        if (request.Namespace is not null && request.CSharpTypeName is null)
        {
            throw new NetcsvException("A namespace applies only to C# output; give a type name as well.");
        }

        var inspection = InspectCommand.Run(new InspectRequest(request.Path, request.Overrides)).Inspection;
        if (request.CSharpTypeName is { } typeName)
        {
            try
            {
                return new SchemaResult(null, inspection.ToCSharp(typeName, request.Namespace));
            }
            catch (ArgumentException e)
            {
                throw new NetcsvException(e.Message.Split(" (Parameter")[0], e);
            }
        }

        var contract = SchemaContractMapping.FromInspection(inspection);
        return new SchemaResult(contract, null);
    }
}

/// <summary>The result of <see cref="SchemaCommand"/>: a contract or C# source, and the text to write.</summary>
public sealed class SchemaResult(SchemaContract? contract, string? cSharp)
{
    /// <summary>The schema contract, or null when C# source was asked for.</summary>
    public SchemaContract? Contract { get; } = contract;

    /// <summary>The C# record source, or null when the contract was asked for.</summary>
    public string? CSharp { get; } = cSharp;

    /// <summary>The output: the contract as indented JSON, or the C# source; ending with a line break.</summary>
    public string ToText() => Contract is not null ? SchemaContractMapping.ToJson(Contract) + "\n" : CSharp!;
}
