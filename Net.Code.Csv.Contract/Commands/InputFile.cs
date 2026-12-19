namespace Net.Code.Csv.Tool.Commands;

/// <summary>Checks and opens input files, turning I/O failures into <see cref="NetcsvException"/>.</summary>
internal static class InputFile
{
    /// <summary>Run <paramref name="read"/> on the file, with a message that names the path when it cannot be read.</summary>
    public static T Read<T>(string path, Func<string, T> read)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new NetcsvException("No file given.");
        if (Directory.Exists(path)) throw new NetcsvException($"'{path}' is a directory, not a file.");
        if (!File.Exists(path)) throw new NetcsvException($"File not found: '{path}'.");
        try
        {
            return read(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new NetcsvException($"Cannot read '{path}': {e.Message}", e);
        }
    }
}
