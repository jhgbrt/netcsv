namespace Net.Code.Csv.Tool.Commands;

/// <summary>The exit codes of <c>netcsv</c>, the same for every command.</summary>
public static class ExitCodes
{
    /// <summary>The command ran and found nothing wrong.</summary>
    public const int Success = 0;

    /// <summary>
    /// The command ran and the file does not fit its contract: rows were rejected, or a column that is not nullable had
    /// empty values (<c>validate</c> only).
    /// </summary>
    public const int RowsRejected = 1;

    /// <summary>The command could not run: a usage error, an unreadable file or an invalid contract.</summary>
    public const int CouldNotRun = 2;
}
