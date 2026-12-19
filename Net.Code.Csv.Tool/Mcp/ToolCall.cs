using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Mcp;

/// <summary>The steps every tool takes: narrow the roots, check the path, run the command, turn errors into results.</summary>
internal static class ToolCall
{
    /// <summary>
    /// Check <paramref name="path"/> against the policy (narrowed to the client's roots, if the client has any) and run
    /// <paramref name="work"/> on the canonical path. The file is not opened when the path is refused. <paramref name="work"/>
    /// also gets the narrowed policy, to resolve any other path the tool reads (such as a contract file).
    /// </summary>
    public static async Task<CallToolResult> RunAsync(
        McpServer server,
        RootPolicy policy,
        ILogger logger,
        string path,
        CancellationToken cancellationToken,
        Func<string, RootPolicy, CallToolResult> work)
    {
        try
        {
            var effective = await NarrowToClientRootsAsync(server, policy, logger, cancellationToken);
            var file = effective.Resolve(path);
            return await Task.Run(() => work(file, effective), cancellationToken);
        }
        catch (NetcsvException e)
        {
            return ToolResults.Error(e.Message);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The message of an unexpected exception can quote file content; only its type is returned.
            logger.LogError(e, "Unexpected error in a tool call.");
            return ToolResults.Error($"Unexpected error: {e.GetType().Name}.");
        }
    }

    // Roots are deprecated from protocol revision 2026-07-28 (SEP-2577) but still sent by clients on earlier
    // revisions. They can only narrow access, so a client without them keeps the server's roots.
#pragma warning disable MCP9005
    private static async Task<RootPolicy> NarrowToClientRootsAsync(
        McpServer server, RootPolicy policy, ILogger logger, CancellationToken cancellationToken)
    {
        if (server.ClientCapabilities?.Roots is null) return policy;
        try
        {
            var result = await server.RequestRootsAsync(new ListRootsRequestParams(), cancellationToken);
            var paths = result.Roots
                .Select(r => Uri.TryCreate(r.Uri, UriKind.Absolute, out var uri) && uri.IsFile ? uri.LocalPath : null)
                .OfType<string>();
            return policy.Narrow(paths);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "The client's roots could not be read; using the server's roots.");
            return policy;
        }
    }
#pragma warning restore MCP9005
}
