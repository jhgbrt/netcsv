using System.Globalization;
using System.Text;

namespace Net.Code.Csv.Playground;

/// <summary>The words and numbers the page shows, kept out of the markup so they can be tested.</summary>
internal static class PlaygroundText
{
    /// <summary>A confidence as the dialect bar shows it: <c>high</c>, <c>medium</c>, <c>low</c> or <c>given</c>.</summary>
    public static string Confidence(Confidence confidence) => confidence.ToString().ToLowerInvariant();

    /// <summary>The row count: <c>3 of 12 rows</c> when filtered, <c>12 rows</c> otherwise.</summary>
    public static string RowCount(int shown, int total) => shown == total
        ? $"{N(total)} {(total == 1 ? "row" : "rows")}"
        : $"{N(shown)} of {N(total)} rows";

    /// <summary>A delimiter as the dialect bar shows it.</summary>
    public static string Delimiter(char delimiter) => delimiter switch
    {
        '\t' => "tab",
        ' ' => "space",
        _ => delimiter.ToString(),
    };

    /// <summary>A quote character as the dialect bar shows it.</summary>
    public static string Quote(char? quote) => quote is { } q ? q.ToString() : "none";

    /// <summary>An encoding as the dialect bar shows it: its web name.</summary>
    public static string Encoding(Encoding? encoding) => encoding?.WebName ?? "unknown";

    /// <summary>A type as the schema contract names it, such as <c>Int32</c>.</summary>
    public static string TypeName(Type type) => Net.Code.Csv.Tool.Contract.ContractTypes.NameOf(type) ?? type.Name;

    /// <summary>A number with thousands separators, the same in every browser language.</summary>
    public static string N(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
