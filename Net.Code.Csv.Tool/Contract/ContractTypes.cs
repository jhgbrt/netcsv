namespace Net.Code.Csv.Tool.Contract;

/// <summary>
/// The column type names of the schema contract: a closed list, one per <see cref="CsvSchemaBuilder"/> type. Names
/// are the .NET type names without namespace (<c>Int32</c>, not <c>int</c> or <c>System.Int32</c>) and are matched
/// exactly.
/// </summary>
public static class ContractTypes
{
    private static readonly (string Name, Type Type)[] All =
    [
        ("String", typeof(string)),
        ("Boolean", typeof(bool)),
        ("Char", typeof(char)),
        ("Byte", typeof(byte)),
        ("SByte", typeof(sbyte)),
        ("Int16", typeof(short)),
        ("Int32", typeof(int)),
        ("Int64", typeof(long)),
        ("UInt16", typeof(ushort)),
        ("UInt32", typeof(uint)),
        ("UInt64", typeof(ulong)),
        ("Single", typeof(float)),
        ("Double", typeof(double)),
        ("Decimal", typeof(decimal)),
        ("Guid", typeof(Guid)),
        ("DateTime", typeof(DateTime)),
        ("DateTimeOffset", typeof(DateTimeOffset)),
        ("TimeSpan", typeof(TimeSpan)),
    ];

    /// <summary>Every type name, in the order of the documentation.</summary>
    public static IReadOnlyList<string> Names { get; } = All.Select(t => t.Name).ToArray();

    /// <summary>The types whose values a column format applies to: Boolean (<c>yes|no</c>) and the date and time types.</summary>
    public static IReadOnlyList<string> WithFormat { get; } = ["Boolean", "DateTime", "DateTimeOffset", "TimeSpan"];

    /// <summary>The contract name of a .NET type, or null when the contract has no name for it.</summary>
    public static string? NameOf(Type type) => All.FirstOrDefault(t => t.Type == type).Name;

    /// <summary>The .NET type for a contract name, or null when the name is not in the list.</summary>
    public static Type? TypeOf(string name) => All.FirstOrDefault(t => t.Name == name).Type;
}
