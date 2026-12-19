namespace Net.Code.Csv.Tool.Commands;

/// <summary>
/// A command could not run: the input is missing or unreadable, an option or a schema contract is invalid. The
/// message is one sentence that names the problem; the command line prints it and exits with
/// exit code 2 (<c>ExitCodes.CouldNotRun</c>).
/// </summary>
public sealed class NetcsvException(string message, Exception? innerException = null) : Exception(message, innerException);
