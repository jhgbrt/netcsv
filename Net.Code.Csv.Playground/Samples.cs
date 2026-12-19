namespace Net.Code.Csv.Playground;

/// <summary>A sample file: its name in links, the title in the picker, and a line on what it shows.</summary>
internal sealed record Sample(string Name, string Title, string Description);

/// <summary>
/// The sample files embedded in the playground (see the project file): <c>orders</c> is the playground's own, the
/// others are the repository's benchmark input and encoding test files. They are kept as bytes, so their encoding and
/// line endings reach the library the way a dropped file does.
/// </summary>
internal static class Samples
{
    private const string Prefix = "samples/";

    /// <summary>The sample shown when the address names none.</summary>
    public const string DefaultName = "orders";

    /// <summary>The samples, in the order of the picker.</summary>
    public static IReadOnlyList<Sample> All { get; } =
    [
        new("orders", "Orders: semicolons, decimal commas, problems", "Belgian number and date formats, a quoted line break, and rows that do not fit."),
        new("semicolon", "People: semicolons, decimal points", "The benchmark input of the repository (CsvTest/test.csv)."),
        new("windows-1252", "Windows-1252: accented letters", "A file in a Western European code page, from the encoding tests."),
        new("windows-1253", "Windows-1253: Greek", "A file in the Greek code page, from the encoding tests."),
    ];

    /// <summary>The sample with this name, or null.</summary>
    public static Sample? Find(string? name) => All.FirstOrDefault(sample => sample.Name == name);

    /// <summary>The bytes of a sample, as stored in the repository.</summary>
    /// <exception cref="ArgumentException">There is no sample with this name.</exception>
    public static byte[] Read(string name)
    {
        using var stream = typeof(Samples).Assembly.GetManifestResourceStream($"{Prefix}{name}.csv")
            ?? throw new ArgumentException($"There is no sample named '{name}'.", nameof(name));
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
