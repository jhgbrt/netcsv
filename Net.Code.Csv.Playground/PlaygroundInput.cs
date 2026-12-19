using System.Text;

namespace Net.Code.Csv.Playground;

/// <summary>Where the open input came from; decides what a share link can hold.</summary>
internal enum InputSource
{
    /// <summary>One of <see cref="Samples"/>: the link names it.</summary>
    Sample,

    /// <summary>Text typed or pasted into the page: the link holds it, compressed.</summary>
    Text,

    /// <summary>A file dropped on or opened in the page: never put in a link.</summary>
    File,
}

/// <summary>
/// The input the playground reads: the bytes, where they came from, and whether the size limit cut them off.
/// </summary>
internal sealed class PlaygroundInput
{
    private PlaygroundInput(InputSource source, string name, byte[] bytes, long totalBytes, string? text)
    {
        Source = source;
        Name = name;
        Bytes = bytes;
        TotalBytes = totalBytes;
        Text = text;
    }

    /// <summary>Where the input came from.</summary>
    public InputSource Source { get; }

    /// <summary>The sample name, the file name, or <c>pasted.csv</c> for text.</summary>
    public string Name { get; }

    /// <summary>The bytes the playground reads: at most the size limit, ending at a line break when cut off.</summary>
    public byte[] Bytes { get; }

    /// <summary>The size of the whole input, which is more than <see cref="Bytes"/> when it was cut off.</summary>
    public long TotalBytes { get; }

    /// <summary>The pasted text, for <see cref="InputSource.Text"/>; otherwise null.</summary>
    public string? Text { get; }

    /// <summary>Whether the size limit left part of the input out.</summary>
    public bool Truncated => Bytes.Length < TotalBytes;

    /// <summary>A sample, by name.</summary>
    public static PlaygroundInput FromSample(string name, PlaygroundLimits? limits = null)
        => Create(InputSource.Sample, name, Samples.Read(name), null, null, limits);

    /// <summary>Typed or pasted text, read as UTF-8.</summary>
    public static PlaygroundInput FromText(string text, PlaygroundLimits? limits = null)
        => Create(InputSource.Text, "pasted.csv", Encoding.UTF8.GetBytes(text), null, text, limits);

    /// <summary>
    /// A file. <paramref name="bytes"/> may be only the start of it (the browser reads no more than the limit); then
    /// <paramref name="totalBytes"/> is the size of the whole file.
    /// </summary>
    public static PlaygroundInput FromFile(string name, byte[] bytes, long? totalBytes = null, PlaygroundLimits? limits = null)
        => Create(InputSource.File, name, bytes, totalBytes, null, limits);

    private static PlaygroundInput Create(InputSource source, string name, byte[] bytes, long? totalBytes, string? text, PlaygroundLimits? limits)
    {
        limits ??= PlaygroundLimits.Default;
        var total = Math.Max(totalBytes ?? bytes.Length, bytes.Length);
        if (bytes.Length > limits.MaxBytes)
        {
            bytes = CutAtLineBreak(bytes, limits.MaxBytes);
        }
        else if (total > bytes.Length)
        {
            // The browser handed over only the first part: drop the line it cut through.
            bytes = CutAtLineBreak(bytes, bytes.Length);
        }

        return new PlaygroundInput(source, name, bytes, total, text);
    }

    /// <summary>
    /// The first <paramref name="limit"/> bytes, shortened to end after the last line feed, so that the last row read
    /// is a whole line. Without a line feed in that part, all of it.
    /// </summary>
    internal static byte[] CutAtLineBreak(byte[] bytes, int limit)
    {
        limit = Math.Min(limit, bytes.Length);
        var end = Array.LastIndexOf(bytes, (byte)'\n', limit - 1);
        if (end < 0)
        {
            return bytes[..limit];
        }

        // UTF-16 little endian: a line feed is 0A 00, so keep the zero byte that belongs to it.
        if (end + 1 < bytes.Length && bytes[end + 1] == 0 && end + 1 < limit)
        {
            end++;
        }

        return bytes[..(end + 1)];
    }
}

/// <summary>
/// How much the playground loads. WebAssembly runs on one thread with limited memory, so the rest of a bigger input
/// is left out, and the page says so.
/// </summary>
/// <param name="MaxBytes">The most bytes read from the input.</param>
/// <param name="MaxRows">The most rows loaded into the sheet.</param>
internal sealed record PlaygroundLimits(int MaxBytes, int MaxRows)
{
    /// <summary>50 MB or 1 000 000 rows, whichever comes first.</summary>
    public static PlaygroundLimits Default { get; } = new(50 * 1024 * 1024, 1_000_000);
}
