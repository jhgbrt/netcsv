using System.Text;

namespace Net.Code.Csv.Tool.Commands;

/// <summary>
/// Encoding names for options and contracts. Registers the code page encodings (windows-1252 and the like) once, so
/// that the library can detect them and a name such as <c>windows-1252</c> resolves, whichever surface calls first.
/// </summary>
public static class Encodings
{
    static Encodings() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Make sure the code page encodings are registered.</summary>
    public static void EnsureRegistered()
    {
        // The static constructor does the work.
    }

    /// <summary>The encoding with this name (web name, such as <c>utf-8</c>, or code page name).</summary>
    /// <exception cref="NetcsvException">No encoding has this name.</exception>
    public static Encoding Resolve(string name)
    {
        try
        {
            return Encoding.GetEncoding(name);
        }
        catch (ArgumentException e)
        {
            throw new NetcsvException($"Unknown encoding '{name}'.", e);
        }
    }

    /// <summary>The name of an encoding as written in output and contracts: its web name.</summary>
    public static string? NameOf(Encoding? encoding) => encoding?.WebName;
}
