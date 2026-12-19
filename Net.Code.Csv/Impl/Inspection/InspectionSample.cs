using Ude;

namespace Net.Code.Csv.Impl;

/// <summary>
/// The prefix of an input that an inspection works on, decoded to text.
/// </summary>
/// <param name="Text">The sampled text, cut after the last complete line when the input was longer than the sample.</param>
/// <param name="Encoding">The encoding used to decode it; null for string input.</param>
/// <param name="EncodingConfidence">How sure the detection is about the encoding.</param>
/// <param name="Truncated">Whether the input continues after the sample.</param>
/// <param name="TotalBytes">The length of a seekable input from its start position; null otherwise.</param>
internal sealed record InspectionSample(string Text, Encoding Encoding, Confidence EncodingConfidence, bool Truncated, long? TotalBytes)
{
    public static InspectionSample FromString(string input, InspectOptions options)
    {
        if (input.Length <= options.MaxBytes)
        {
            return new(input, null, Confidence.High, false, null);
        }
        return new(CutAfterLastNewline(input.Substring(0, options.MaxBytes)), null, Confidence.High, true, null);
    }

    public static InspectionSample FromStream(Stream stream, InspectOptions options)
    {
        var start = stream.CanSeek ? stream.Position : 0;
        long? total = stream.CanSeek ? stream.Length - start : null;
        var buffer = new byte[(int)Math.Min(options.MaxBytes, total ?? options.MaxBytes)];

        int count = 0, read;
        while (count < buffer.Length && (read = stream.Read(buffer, count, buffer.Length - count)) > 0)
        {
            count += read;
        }

        var truncated = total.HasValue ? total.Value > count : count == buffer.Length && stream.ReadByte() >= 0;
        if (stream.CanSeek)
        {
            stream.Position = start;
        }

        var (encoding, confidence, preamble) = DetectEncoding(buffer, count, truncated, options.Encoding);
        var text = encoding.GetString(buffer, preamble, count - preamble);
        if (truncated)
        {
            text = CutAfterLastNewline(text);
        }
        return new(text, encoding, confidence, truncated, total);
    }

    private static string CutAfterLastNewline(string text)
    {
        var i = text.LastIndexOf('\n');
        return i < 0 ? text : text.Substring(0, i + 1);
    }

    private static (Encoding encoding, Confidence confidence, int preamble) DetectEncoding(byte[] bytes, int count, bool truncated, Encoding given)
    {
        if (given != null)
        {
            var bom = given.GetPreamble();
            var hasBom = bom.Length > 0 && count >= bom.Length && bytes.AsSpan(0, bom.Length).SequenceEqual(bom);
            return (given, Confidence.Given, hasBom ? bom.Length : 0);
        }

        if (count >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return (Encoding.UTF8, Confidence.High, 3);
        if (count >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return (Encoding.Unicode, Confidence.High, 2);
        if (count >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) return (Encoding.BigEndianUnicode, Confidence.High, 2);

        // A cut sample may end inside a multi-byte character; check only the complete lines.
        var length = count;
        if (truncated)
        {
            var lastNewline = Array.LastIndexOf(bytes, (byte)'\n', count - 1);
            if (lastNewline >= 0) length = lastNewline + 1;
        }

        try
        {
            new UTF8Encoding(false, true).GetCharCount(bytes, 0, length);
            return (Encoding.UTF8, Confidence.High, 0);
        }
        catch (DecoderFallbackException)
        {
        }

        var detector = new CharsetDetector();
        detector.Feed(bytes, 0, Math.Min(length, 64 * 1024));
        detector.DataEnd();
        try
        {
            return (Encoding.GetEncoding(detector.Charset), Confidence.Medium, 0);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException)
        {
            // Code page not available (no CodePagesEncodingProvider registered): Latin-1 at least keeps every byte.
            return (Encoding.GetEncoding("iso-8859-1"), Confidence.Low, 0);
        }
    }
}
