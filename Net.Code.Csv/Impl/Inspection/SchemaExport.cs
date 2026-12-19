namespace Net.Code.Csv.Impl;

/// <summary>
/// Turns an inspection into a <see cref="CsvSchema"/> and into the source of a C# record. Runs after inspection,
/// outside the parser.
/// </summary>
internal static class SchemaExport
{
    private const int MaxSingleLineLength = 120;

    public static CsvSchema ToSchema(CsvInspection inspection)
    {
        var builder = new CsvSchemaBuilder(inspection.Culture);
        foreach (var column in inspection.Columns)
        {
            var (name, allowNull) = (column.Name, column.AllowNull);
            var type = column.Type;
            if (type == typeof(bool)) builder.AddBoolean(name, allowNull);
            else if (type == typeof(int)) builder.AddInt32(name, allowNull);
            else if (type == typeof(long)) builder.AddInt64(name, allowNull);
            else if (type == typeof(decimal)) builder.AddDecimal(name, allowNull);
            else if (type == typeof(double)) builder.AddDouble(name, allowNull);
            else if (type == typeof(DateTime)) builder.AddDateTime(name, column.Format, allowNull);
            else if (type == typeof(Guid)) builder.AddGuid(name, allowNull);
            else if (type == typeof(string)) builder.AddString(name, allowNull);
            else throw new NotSupportedException($"Column '{name}' has type {type}, which inspection does not infer.");
        }
        return builder.Schema;
    }

    public static string ToCSharp(CsvInspection inspection, string typeName, string @namespace)
    {
        if (!Identifiers.IsValid(typeName) || Identifiers.NotATypeName.Contains(typeName))
        {
            throw new ArgumentException($"'{typeName}' is not a valid C# type name.", nameof(typeName));
        }
        if (!string.IsNullOrEmpty(@namespace) && !@namespace.Split('.').All(Identifiers.IsValid))
        {
            throw new ArgumentException($"'{@namespace}' is not a valid C# namespace.", nameof(@namespace));
        }

        var columns = inspection.Columns;
        var names = Identifiers.ForColumns(columns.Select(c => c.Name).ToList(), typeName);
        var parameters = new List<(string Text, string Check)>();
        bool usesSystem = false, usesColumn = false, usesFormat = false;
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            var attributes = new List<string>();
            if (names[i] != column.Name)
            {
                attributes.Add($"Column({Literal(column.Name)})");
                usesColumn = true;
            }
            if (column.Format != null)
            {
                attributes.Add($"CsvFormat({Literal(column.Format)})");
                usesFormat = true;
            }
            usesSystem |= column.Type == typeof(DateTime) || column.Type == typeof(Guid);

            var text = $"{TypeName(column.Type)}{(column.AllowNull ? "?" : "")} {names[i]}";
            if (attributes.Count > 0) text = $"[property: {string.Join(", ", attributes)}] {text}";
            var first = FirstWithName(columns, column.Name);
            parameters.Add((text, Check(inspection, column, first < i ? first : null)));
        }

        var sb = new StringBuilder();
        sb.Append("#nullable enable\n\n");
        if (usesSystem) sb.Append("using System;\n");
        if (usesColumn) sb.Append("using System.ComponentModel.DataAnnotations.Schema;\n");
        if (usesFormat) sb.Append("using Net.Code.Csv;\n");
        if (usesSystem || usesColumn || usesFormat) sb.Append('\n');
        if (!string.IsNullOrEmpty(@namespace)) sb.Append("namespace ").Append(@namespace).Append(";\n\n");

        var singleLine = $"public record {typeName}({string.Join(", ", parameters.Select(p => p.Text))});";
        if (parameters.All(p => p.Check == null) && singleLine.Length <= MaxSingleLineLength)
        {
            sb.Append(singleLine).Append('\n');
        }
        else
        {
            sb.Append("public record ").Append(typeName).Append("(\n");
            for (var i = 0; i < parameters.Count; i++)
            {
                sb.Append("    ").Append(parameters[i].Text);
                if (i < parameters.Count - 1) sb.Append(',');
                if (parameters[i].Check is { } check) sb.Append(" // check: ").Append(check);
                sb.Append('\n');
            }
            sb.Append(");\n");
        }

        sb.Append('\n').Append(DialectComment(inspection)).Append('\n');
        return sb.ToString();
    }

    private static string TypeName(Type type)
        => type == typeof(bool) ? "bool"
        : type == typeof(int) ? "int"
        : type == typeof(long) ? "long"
        : type == typeof(decimal) ? "decimal"
        : type == typeof(double) ? "double"
        : type == typeof(DateTime) ? "DateTime"
        : type == typeof(Guid) ? "Guid"
        : type == typeof(string) ? "string"
        : throw new NotSupportedException($"Inspection does not infer {type}.");

    private static int FirstWithName(IReadOnlyList<CsvColumnProfile> columns, string name)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Name == name) return i;
        }
        return -1;
    }

    /// <summary>
    /// The text of the <c>// check:</c> comment for a column, or null when nothing needs checking. A column whose name
    /// an earlier column has is matched to that column when the file is read by name.
    /// </summary>
    private static string Check(CsvInspection inspection, CsvColumnProfile column, int? sameNameAs)
    {
        var checks = new List<string>();
        if (sameNameAs is int earlier)
        {
            checks.Add($"duplicate column name; reads the values of column {earlier.ToString(CultureInfo.InvariantCulture)}");
        }
        if (column.Format != null && column.FormatConfidence == Confidence.Low)
        {
            checks.Add(column.FormatAlternatives.Count > 0
                ? string.Join(" or ", new[] { column.Format }.Concat(column.FormatAlternatives))
                : $"format {column.Format}");
        }
        if ((column.Type == typeof(decimal) || column.Type == typeof(double)) && inspection.NumberFormatConfidence == Confidence.Low)
        {
            var dec = inspection.DecimalSeparator;
            checks.Add($"decimal separator '{dec}' or '{(dec == "," ? "." : ",")}'");
        }
        if (column.NonFittingCount > 0)
        {
            var count = column.NonFittingCount;
            var text = $"{count.ToString(CultureInfo.InvariantCulture)} {(count == 1 ? "value" : "values")} did not fit";
            if (column.FirstNonFittingLine is long line) text += $" (first on line {line.ToString(CultureInfo.InvariantCulture)})";
            checks.Add(text);
        }
        return checks.Count == 0 ? null : string.Join("; ", checks);
    }

    private static string DialectComment(CsvInspection inspection)
    {
        var dialect = inspection.Dialect;
        var delimiter = dialect.Delimiter == '\t' ? "tab" : $"'{dialect.Delimiter}'";
        var text = $"// Read with the inspected dialect: delimiter {delimiter}, {(dialect.HasHeaders ? "header line" : "no header line")}, "
            + $"decimal separator '{inspection.DecimalSeparator}', group separator '{inspection.GroupSeparator}'";
        if (dialect.Encoding != null) text += $", encoding {dialect.Encoding.WebName}";
        return text + ".";
    }

    /// <summary>A C# string literal for a value.</summary>
    internal static string Literal(string value)
    {
        var sb = new StringBuilder(value.Length + 2).Append('"');
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\0': sb.Append("\\0"); break;
                default:
                    if (char.IsControl(ch) || ch is '\u0085' or '\u2028' or '\u2029' || char.IsSurrogate(ch))
                    {
                        sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                    break;
            }
        }
        return sb.Append('"').ToString();
    }
}

/// <summary>Property names for columns.</summary>
internal static class Identifiers
{
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const",
        "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern",
        "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface",
        "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override",
        "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
        "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
    };

    /// <summary>
    /// Names a property of a positional record cannot take: members every record or object has. Properties named
    /// like the types and attributes the source uses (DateTime, Guid, Column, CsvFormat, System) do compile.
    /// </summary>
    private static readonly string[] Reserved =
    [
        "EqualityContract", "Equals", "GetHashCode", "ToString", "PrintMembers", "Deconstruct", "GetType",
        "MemberwiseClone", "Finalize",
    ];

    /// <summary>Contextual keywords a type cannot be named after (CS9029, CS9056, CS9062 and records).</summary>
    public static readonly string[] NotATypeName = ["record", "required", "file", "scoped"];

    /// <summary>Whether a name is a valid C# identifier (letters, digits and '_', not starting with a digit, no keyword).</summary>
    public static bool IsValid(string name)
        => !string.IsNullOrEmpty(name)
           && (char.IsLetter(name[0]) || name[0] == '_')
           && name.All(ch => char.IsLetterOrDigit(ch) || ch == '_')
           && !Keywords.Contains(name);

    /// <summary>Whether a column name is used as it is: letters and digits only, starting with a letter, no keyword.</summary>
    private static bool IsPlain(string name)
        => !string.IsNullOrEmpty(name) && char.IsLetter(name[0]) && name.All(char.IsLetterOrDigit) && !Keywords.Contains(name);

    /// <summary>
    /// The identifier for a column name: the name itself when it is plain; otherwise its runs of letters and digits,
    /// each starting with an upper-case letter, prefixed with '_' when it starts with a digit; null when the name
    /// has no letters or digits.
    /// </summary>
    public static string FromName(string name)
    {
        if (IsPlain(name)) return name;
        var sb = new StringBuilder();
        var wordStart = true;
        foreach (var ch in name ?? "")
        {
            if (!char.IsLetterOrDigit(ch))
            {
                wordStart = true;
                continue;
            }
            sb.Append(wordStart ? char.ToUpperInvariant(ch) : ch);
            wordStart = false;
        }
        if (sb.Length == 0) return null;
        if (char.IsDigit(sb[0])) sb.Insert(0, '_');
        return sb.ToString();
    }

    /// <summary>
    /// One distinct identifier per column. Plain names are taken first, so that a column whose name is already an
    /// identifier keeps it; then the others, in order, with 2, 3, ... appended on collision. A column whose name has
    /// no letters or digits is named <c>Column{index}</c>.
    /// </summary>
    public static IReadOnlyList<string> ForColumns(IReadOnlyList<string> columnNames, string typeName)
    {
        var used = new HashSet<string>(Reserved.Append(typeName), StringComparer.Ordinal);
        var result = new string[columnNames.Count];
        for (var i = 0; i < columnNames.Count; i++)
        {
            if (IsPlain(columnNames[i]) && used.Add(columnNames[i])) result[i] = columnNames[i];
        }
        for (var i = 0; i < columnNames.Count; i++)
        {
            if (result[i] != null) continue;
            var name = FromName(columnNames[i]) ?? $"Column{i}";
            var candidate = name;
            for (var n = 2; !used.Add(candidate); n++) candidate = name + n.ToString(CultureInfo.InvariantCulture);
            result[i] = candidate;
        }
        return result;
    }
}
