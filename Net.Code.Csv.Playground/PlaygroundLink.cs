using System.IO.Compression;
using System.Text;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Playground;

/// <summary>
/// The playground's state in its address, as in the graph and netpdf playgrounds: <c>?sample=orders</c> for a
/// sample, or <c>?text=…</c> with pasted text (UTF-8, raw deflate, base64url without padding), plus the dialect
/// overrides <c>delimiter</c> (a character or <c>tab</c>), <c>quote</c> (a character or <c>none</c>), <c>headers</c>
/// (<c>true</c> or <c>false</c>), <c>encoding</c> (a name) and <c>decimal</c> (<c>.</c> or <c>,</c>). A dropped
/// file is never in the link: it may be private, and large. Unknown or undecodable parameters are ignored.
/// </summary>
internal sealed record PlaygroundLink(string? Sample = null, string? Text = null, DialectOverrides? Overrides = null)
{
    /// <summary>The overrides, never null.</summary>
    public DialectOverrides Dialect => Overrides ?? DialectOverrides.None;

    /// <summary>The link for an input and the overrides applied to it; a file contributes only the overrides.</summary>
    public static PlaygroundLink For(PlaygroundInput input, DialectOverrides overrides) => input.Source switch
    {
        InputSource.Sample => new(Sample: input.Name, Overrides: overrides),
        InputSource.Text => new(Text: input.Text, Overrides: overrides),
        _ => new(Overrides: overrides),
    };

    /// <summary>Writes the link as a query string with a leading <c>?</c>, or an empty string when it holds nothing.</summary>
    public string ToQuery()
    {
        var parts = new List<string>();
        if (Text is not null)
        {
            parts.Add("text=" + Encode(Text));
        }
        else if (Sample is not null)
        {
            parts.Add("sample=" + Uri.EscapeDataString(Sample));
        }

        var o = Dialect;
        Add("delimiter", o.Delimiter is { } delimiter ? DialectOverrides.DelimiterName(delimiter) : null);
        Add("quote", o.Quote switch { null => null, "" => "none", var q => q });
        Add("headers", o.HasHeaders switch { true => "true", false => "false", null => null });
        Add("encoding", o.Encoding);
        Add("decimal", o.DecimalSeparator?.ToString());
        return parts.Count == 0 ? string.Empty : "?" + string.Join('&', parts);

        void Add(string name, string? value)
        {
            if (value is not null)
            {
                parts.Add(name + "=" + Uri.EscapeDataString(value));
            }
        }
    }

    /// <summary>
    /// Reads a link from a query string, with or without its leading <c>?</c>. Unknown parameters, unknown samples,
    /// text that does not decode and override values that are not valid are ignored.
    /// </summary>
    public static PlaygroundLink Parse(string? query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in (query ?? string.Empty).TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0)
            {
                try
                {
                    values.TryAdd(pair[..separator], Uri.UnescapeDataString(pair[(separator + 1)..].Replace('+', ' ')));
                }
                catch (UriFormatException)
                {
                    // Not a value: ignored like an unknown parameter.
                }
            }
        }

        string? Get(string name) => values.TryGetValue(name, out var value) ? value : null;

        var link = new PlaygroundLink();
        if (Get("text") is { } encoded && TryDecode(encoded, out var text))
        {
            link = link with { Text = text };
        }
        else if (Samples.Find(Get("sample")) is { } sample)
        {
            link = link with { Sample = sample.Name };
        }

        var overrides = new DialectOverrides(
            DialectOverrides.ParseDelimiter(Get("delimiter")),
            Get("quote") switch
            {
                "none" => "",
                { Length: 1 } q when q[0] is not ('\r' or '\n') => q,
                _ => null,
            },
            Get("headers") switch
            {
                "true" => true,
                "false" => false,
                _ => null,
            },
            KnownEncoding(Get("encoding")),
            Get("decimal") switch
            {
                "." => '.',
                "," => ',',
                _ => null,
            });
        return overrides.IsEmpty ? link : link with { Overrides = overrides };
    }

    private static string? KnownEncoding(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        try
        {
            return Encodings.Resolve(name).WebName;
        }
        catch (NetcsvException)
        {
            return null;
        }
    }

    /// <summary>Compresses text into a URL-safe string: UTF-8, raw deflate, base64url without padding.</summary>
    public static string Encode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var buffer = new MemoryStream();
        using (var deflate = new DeflateStream(buffer, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            deflate.Write(Encoding.UTF8.GetBytes(text));
        }

        return Convert.ToBase64String(buffer.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Reverses <see cref="Encode"/>.</summary>
    /// <returns>Whether the value decoded to text that is not empty.</returns>
    public static bool TryDecode(string value, out string text)
    {
        ArgumentNullException.ThrowIfNull(value);
        text = string.Empty;
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
        try
        {
            using var deflate = new DeflateStream(new MemoryStream(Convert.FromBase64String(base64)), CompressionMode.Decompress);
            using var reader = new StreamReader(deflate, Encoding.UTF8);
            text = reader.ReadToEnd();
            return text.Length > 0;
        }
        catch (Exception exception) when (exception is FormatException or InvalidDataException)
        {
            return false;
        }
    }
}
