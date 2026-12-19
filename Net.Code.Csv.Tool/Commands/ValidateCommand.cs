using System.Text;
using Net.Code.Csv.Impl;
using Net.Code.Csv.Tool.Contract;
using Net.Code.Csv.Tool.Json;

namespace Net.Code.Csv.Tool.Commands;

/// <summary>What to validate, and against which contract.</summary>
/// <param name="Path">The CSV file.</param>
/// <param name="SchemaPath">The path of the schema contract; give this or <paramref name="Contract"/>, not both.</param>
/// <param name="Contract">The schema contract itself (for callers that have it in memory, such as the MCP server).</param>
/// <param name="Delimiter">The field delimiter to use instead of the contract's.</param>
/// <param name="Encoding">The encoding name to use instead of the contract's, such as <c>windows-1252</c>.</param>
public sealed record ValidateRequest(
    string Path,
    string? SchemaPath = null,
    SchemaContract? Contract = null,
    char? Delimiter = null,
    string? Encoding = null);

/// <summary>
/// <c>netcsv validate</c>: reads a whole file with the dialect and columns of a schema contract, skipping and recording
/// the rows that do not fit (<see cref="InvalidRowAction.Skip"/> and a <see cref="CsvReadReport"/>). Independent of
/// the command line, so that other surfaces (the MCP server) give exactly the same result.
/// </summary>
/// <remarks>
/// The file is streamed: memory holds the current row, the rejection groups (at most three per column, five line
/// numbers each) and the column statistics, whatever the length of the file.
/// </remarks>
public static class ValidateCommand
{
    /// <summary>Validate the file.</summary>
    /// <exception cref="NetcsvException">
    /// No contract or two were given; the file or the contract cannot be read; the contract or an override is invalid;
    /// the header lacks a column of the contract; or a value is out of range for its column type.
    /// </exception>
    public static ValidateResult Run(ValidateRequest request)
    {
        Encodings.EnsureRegistered();
        var contract = request switch
        {
            { Contract: not null, SchemaPath: not null } => throw new NetcsvException("Give a schema contract or the path of one, not both."),
            { Contract: { } inline } => inline,
            { SchemaPath: { } path } => SchemaContractMapping.Load(path),
            _ => throw new NetcsvException("No schema contract given."),
        };

        var dialect = SchemaContractMapping.ToDialect(contract);
        if (request.Delimiter is char delimiter) dialect = dialect with { Delimiter = delimiter };
        if (request.Encoding is { } encoding) dialect = dialect with { Encoding = Encodings.Resolve(encoding) };
        var schema = SchemaContractMapping.ToSchema(contract);

        var report = InputFile.Read(request.Path, path => Read(path, dialect, schema));
        return new ValidateResult(schema, report);
    }

    private static CsvReadReport Read(string path, CsvDialect dialect, CsvSchema schema)
    {
        try
        {
            CheckHeader(path, dialect, schema);

            var report = new CsvReadReport();
            var behaviour = CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip };
            using var reader = ReadCsv.FromFile(dialect, path, report, schema, behaviour);
            try
            {
                while (reader.Read())
                {
                }
            }
            catch (OverflowException e)
            {
                throw OutOfRange(reader, schema, report, e);
            }
            return report;
        }
        catch (MalformedCsvException e)
        {
            // Under Skip only a malformed header line still throws.
            throw new NetcsvException($"Cannot read the header of '{path}': {e.Message}", e);
        }
    }

    // The reader matches schema columns to header names and falls back to the column position for a name it does not
    // find, so a renamed or missing column would be read from the wrong field without a word. Refuse that up front.
    private static void CheckHeader(string path, CsvDialect dialect, CsvSchema schema)
    {
        if (!dialect.HasHeaders) return;

        using var reader = ReadCsv.FromFile(dialect, path);
        var header = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
        var missing = schema.Columns
            .Select(c => c.Name)
            .Where(name => !header.Any(h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (missing.Count == 0) return;

        var names = string.Join(", ", missing.Select(n => $"'{n}'"));
        throw new NetcsvException(header.Count == 0
            ? $"'{path}' has no header line, but the contract expects one."
            : $"The header of '{path}' has no column {names} of the contract.");
    }

    // The library does not skip a value out of range for its type (OverflowException is not a conversion error): it
    // stops the read. The reader is still on the row, so find the column by converting its fields again.
    private static NetcsvException OutOfRange(System.Data.IDataReader reader, CsvSchema schema, CsvReadReport report, OverflowException e)
    {
        var row = report.RowsRead + report.RowsRejected + 1;
        for (var i = 0; i < schema.Columns.Count; i++)
        {
            try
            {
                reader.GetValue(i);
            }
            catch (OverflowException)
            {
                var column = schema.Columns[i];
                return new NetcsvException(
                    $"A value in column '{column.Name}' of data row {row} is out of range for {ContractTypes.NameOf(column.Type)}; "
                    + "validate stops at values out of range.", e);
            }
            catch (Exception)
            {
                // Another field of the row; keep looking.
            }
        }
        return new NetcsvException($"A value in data row {row} is out of range for its column type; validate stops at values out of range.", e);
    }
}

/// <summary>The result of <see cref="ValidateCommand"/>, with its text and JSON forms and the exit code.</summary>
public sealed class ValidateResult
{
    internal ValidateResult(CsvSchema schema, CsvReadReport report)
    {
        Report = report;
        EmptyValues = report.Columns
            .Where(c => c.ResultSet == 0)
            .Zip(schema.Columns)
            .Where(pair => !pair.Second.AllowNull && pair.First.Empty > 0)
            .Select(pair => new EmptyValuesJson(pair.First.Name, pair.First.Empty))
            .ToList();
        Json = ValidationJson.From(report, schema, EmptyValues);
    }

    /// <summary>The library's read report.</summary>
    public CsvReadReport Report { get; }

    /// <summary>Columns that are not nullable in the contract but had empty values, with the number of such rows.</summary>
    public IReadOnlyList<EmptyValuesJson> EmptyValues { get; }

    /// <summary>True when no row was rejected and no column that is not nullable had an empty value.</summary>
    public bool IsValid => Report.RowsRejected == 0 && EmptyValues.Count == 0;

    /// <summary><see cref="ExitCodes.Success"/> when the file is valid, otherwise <see cref="ExitCodes.RowsRejected"/>.</summary>
    public int ExitCode => IsValid ? ExitCodes.Success : ExitCodes.RowsRejected;

    /// <summary>The object that <see cref="ToJson"/> serializes.</summary>
    public ValidationJson Json { get; }

    /// <summary>
    /// The text report: <see cref="CsvReadReport.ToString"/>, followed, when there are any, by the columns that are not
    /// nullable but had empty values. Ends with a line break.
    /// </summary>
    public string ToText()
    {
        var text = new StringBuilder(Report.ToString());
        if (EmptyValues.Count > 0)
        {
            text.Append("empty values in columns that are not nullable\n");
            foreach (var empty in EmptyValues)
            {
                text.Append($"  column '{empty.Column}': {empty.Count} {(empty.Count == 1 ? "row" : "rows")}\n");
            }
        }
        return text.ToString();
    }

    /// <summary>The JSON object, indented, ending with a line break.</summary>
    public string ToJson() => NetcsvJson.Serialize(Json, NetcsvJson.Context.ValidationJson) + "\n";
}
