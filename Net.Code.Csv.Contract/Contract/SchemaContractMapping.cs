using System.Globalization;
using System.Text.Json;
using Net.Code.Csv.Tool.Commands;
using Net.Code.Csv.Tool.Json;

namespace Net.Code.Csv.Tool.Contract;

/// <summary>
/// Converts the schema contract to and from JSON, and to and from <see cref="CsvDialect"/> and <see cref="CsvSchema"/>.
/// Every failure is a <see cref="NetcsvException"/> whose message names the problem.
/// </summary>
public static class SchemaContractMapping
{
    private const string VersionProperty = "netcsv-schema";

    /// <summary>The contract for an inspection: its dialect and <see cref="CsvInspection.ToSchema"/>.</summary>
    public static SchemaContract FromInspection(CsvInspection inspection)
        => From(inspection.Dialect, inspection.ToSchema());

    /// <summary>The contract for a dialect and a schema.</summary>
    /// <exception cref="NetcsvException">A column has a type the contract cannot name.</exception>
    public static SchemaContract From(CsvDialect dialect, CsvSchema schema) => new()
    {
        Dialect = ToContract(dialect),
        Columns = schema.Columns.Select(c => new ColumnContract
        {
            Name = c.Name,
            Type = ContractTypes.NameOf(c.Type)
                   ?? throw new NetcsvException($"Column '{c.Name}' has type {c.Type}, which the schema contract cannot describe."),
            Nullable = c.AllowNull,
            Format = c.Format,
        }).ToList(),
    };

    /// <summary>The JSON form of a dialect.</summary>
    public static DialectContract ToContract(CsvDialect dialect)
    {
        var numbers = (dialect.Culture ?? CultureInfo.InvariantCulture).NumberFormat;
        return new DialectContract
        {
            Delimiter = dialect.Delimiter.ToString(),
            Quote = dialect.Quote?.ToString(),
            Escape = dialect.Escape.ToString(),
            Comment = dialect.Comment?.ToString(),
            HasHeaders = dialect.HasHeaders,
            Encoding = Encodings.NameOf(dialect.Encoding),
            DecimalSeparator = numbers.NumberDecimalSeparator,
            GroupSeparator = numbers.NumberGroupSeparator,
        };
    }

    /// <summary>The dialect of a contract.</summary>
    /// <exception cref="NetcsvException">The contract is not valid.</exception>
    public static CsvDialect ToDialect(SchemaContract contract)
    {
        Validate(contract);
        var d = contract.Dialect!;
        return new CsvDialect(
            Delimiter: d.Delimiter![0],
            Quote: d.Quote?[0],
            Escape: d.Escape![0],
            Comment: d.Comment?[0],
            HasHeaders: d.HasHeaders,
            Encoding: d.Encoding is null ? null : Encodings.Resolve(d.Encoding),
            Culture: CultureFor(d.DecimalSeparator!, d.GroupSeparator!));
    }

    /// <summary>
    /// The schema of a contract, built with <see cref="CsvSchemaBuilder"/> and a culture with the contract's decimal
    /// and group separators.
    /// </summary>
    /// <exception cref="NetcsvException">The contract is not valid.</exception>
    public static CsvSchema ToSchema(SchemaContract contract)
    {
        Validate(contract);
        var d = contract.Dialect!;
        var builder = new CsvSchemaBuilder(CultureFor(d.DecimalSeparator!, d.GroupSeparator!) ?? CultureInfo.InvariantCulture);
        foreach (var column in contract.Columns!)
        {
            var (name, nullable, format) = (column.Name!, column.Nullable, column.Format);
            _ = column.Type switch
            {
                "String" => builder.AddString(name, nullable),
                "Boolean" => format is null ? builder.AddBoolean(name, nullable) : builder.AddBoolean(name, format, nullable),
                "Char" => builder.AddChar(name, nullable),
                "Byte" => builder.AddByte(name, nullable),
                "SByte" => builder.AddSByte(name, nullable),
                "Int16" => builder.AddInt16(name, nullable),
                "Int32" => builder.AddInt32(name, nullable),
                "Int64" => builder.AddInt64(name, nullable),
                "UInt16" => builder.AddUInt16(name, nullable),
                "UInt32" => builder.AddUInt32(name, nullable),
                "UInt64" => builder.AddUInt64(name, nullable),
                "Single" => builder.AddSingle(name, nullable),
                "Double" => builder.AddDouble(name, nullable),
                "Decimal" => builder.AddDecimal(name, nullable),
                "Guid" => builder.AddGuid(name, nullable),
                "DateTime" => builder.AddDateTime(name, format, nullable),
                "DateTimeOffset" => builder.AddDateTimeOffset(name, format, nullable),
                "TimeSpan" => builder.AddTimeSpan(name, format, nullable),
                _ => throw UnknownType(column),
            };
        }
        return builder.Schema;
    }

    /// <summary>
    /// The culture for these separators: null (the invariant culture) for <c>.</c> and <c>,</c>, otherwise a copy of
    /// the invariant culture with the separators replaced.
    /// </summary>
    public static CultureInfo? CultureFor(string decimalSeparator, string groupSeparator)
    {
        var invariant = CultureInfo.InvariantCulture.NumberFormat;
        if (decimalSeparator == invariant.NumberDecimalSeparator && groupSeparator == invariant.NumberGroupSeparator) return null;
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        var numbers = culture.NumberFormat;
        numbers.NumberDecimalSeparator = numbers.CurrencyDecimalSeparator = numbers.PercentDecimalSeparator = decimalSeparator;
        numbers.NumberGroupSeparator = numbers.CurrencyGroupSeparator = numbers.PercentGroupSeparator = groupSeparator;
        return culture;
    }

    /// <summary>Read a contract from JSON text and check it.</summary>
    /// <exception cref="NetcsvException">The text is not a valid contract of version 1.</exception>
    public static SchemaContract Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException e)
        {
            throw new NetcsvException($"The schema contract is not valid JSON: {e.Message}", e);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new NetcsvException("The schema contract must be a JSON object.");
            if (!root.TryGetProperty(VersionProperty, out var version))
            {
                throw new NetcsvException($"The schema contract has no \"{VersionProperty}\" version property.");
            }
            if (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != SchemaContract.CurrentVersion)
            {
                throw new NetcsvException(
                    $"Unsupported schema contract version {version.GetRawText()}: this netcsv reads version {SchemaContract.CurrentVersion}.");
            }

            SchemaContract? contract;
            try
            {
                contract = root.Deserialize(ContractJson.Context.SchemaContract);
            }
            catch (JsonException e)
            {
                throw new NetcsvException($"Invalid schema contract: {e.Message}", e);
            }
            Validate(contract!);
            return contract!;
        }
    }

    /// <summary>Read a contract from a file and check it.</summary>
    /// <exception cref="NetcsvException">The file cannot be read or is not a valid contract.</exception>
    public static SchemaContract Load(string path)
    {
        var json = InputFile.Read(path, File.ReadAllText);
        try
        {
            return Parse(json);
        }
        catch (NetcsvException e)
        {
            throw new NetcsvException($"{path}: {e.Message}", e);
        }
    }

    /// <summary>The JSON text of a contract, indented, ending without a line break.</summary>
    public static string ToJson(SchemaContract contract) => JsonSerializer.Serialize(contract, ContractJson.Context.SchemaContract);

    /// <summary>Check a contract: the version, a dialect and columns, single characters, separators, encoding, types.</summary>
    /// <exception cref="NetcsvException">The first problem found.</exception>
    public static void Validate(SchemaContract contract)
    {
        if (contract.Version != SchemaContract.CurrentVersion)
        {
            throw new NetcsvException(
                $"Unsupported schema contract version {contract.Version}: this netcsv reads version {SchemaContract.CurrentVersion}.");
        }

        var d = contract.Dialect ?? throw new NetcsvException("The schema contract has no \"dialect\".");
        OneCharacter("delimiter", d.Delimiter, nullable: false);
        OneCharacter("quote", d.Quote, nullable: true);
        OneCharacter("escape", d.Escape, nullable: false);
        OneCharacter("comment", d.Comment, nullable: true);
        if (string.IsNullOrEmpty(d.DecimalSeparator)) throw new NetcsvException("The dialect's \"decimalSeparator\" must not be empty.");
        if (d.GroupSeparator is null) throw new NetcsvException("The dialect's \"groupSeparator\" must not be null.");
        if (d.DecimalSeparator == d.GroupSeparator)
        {
            throw new NetcsvException($"The dialect's decimal and group separators are both '{d.DecimalSeparator}'.");
        }
        if (d.Encoding is not null) Encodings.Resolve(d.Encoding);

        var columns = contract.Columns ?? throw new NetcsvException("The schema contract has no \"columns\".");
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i] ?? throw new NetcsvException($"Column {i} of the schema contract is null.");
            if (string.IsNullOrEmpty(column.Name)) throw new NetcsvException($"Column {i} of the schema contract has no name.");
            if (column.Type is null || ContractTypes.TypeOf(column.Type) is null) throw UnknownType(column);
            if (column.Format is not null && !ContractTypes.WithFormat.Contains(column.Type))
            {
                throw new NetcsvException(
                    $"Column '{column.Name}' has a format, but formats apply only to {string.Join(", ", ContractTypes.WithFormat)}.");
            }
        }
    }

    private static void OneCharacter(string property, string? value, bool nullable)
    {
        if (value is null && nullable) return;
        if (value is not { Length: 1 })
        {
            var shown = value is null ? "null" : $"\"{value}\"";
            throw new NetcsvException($"The dialect's \"{property}\" must be one character{(nullable ? " or null" : "")}, not {shown}.");
        }
    }

    private static NetcsvException UnknownType(ColumnContract column)
        => new(column.Type is null
            ? $"Column '{column.Name}' has no type."
            : $"Column '{column.Name}' has unknown type '{column.Type}'; expected one of {string.Join(", ", ContractTypes.Names)}.");
}
