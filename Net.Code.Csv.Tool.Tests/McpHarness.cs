using System.Diagnostics;
using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Net.Code.Csv.Tool.Mcp;

namespace Net.Code.Csv.Tool.Tests;

/// <summary>
/// The real netcsv MCP server (same host, registration and tools as <c>netcsv mcp</c>) connected to an MCP client
/// through in-memory pipes.
/// </summary>
public sealed class McpHarness : IAsyncDisposable
{
    private readonly IHost _host;

    private McpHarness(IHost host, McpClient client, StringWriter log)
    {
        _host = host;
        Client = client;
        Log = log;
    }

    public McpClient Client { get; }

    /// <summary>What the server logged (standard error in the tool).</summary>
    public StringWriter Log { get; }

    public static Task<McpHarness> StartAsync(string root, McpClientOptions? options = null)
        => StartAsync(RootPolicy.Create([root], root), options);

    public static async Task<McpHarness> StartAsync(RootPolicy policy, McpClientOptions? options = null)
    {
        var clientToServer = new Pipe();
        var serverToClient = new Pipe();
        var log = new StringWriter();
        var host = NetcsvMcpServer.CreateHost(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream(), policy, log);
        await host.StartAsync();
        var transport = new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream());
        var client = await McpClient.CreateAsync(transport, options);
        return new McpHarness(host, client, log);
    }

    /// <summary>Call a tool with these arguments.</summary>
    public async Task<CallToolResult> CallAsync(string tool, object arguments)
    {
        var json = JsonSerializer.SerializeToElement(arguments);
        var dictionary = json.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value);
        return await Client.CallToolAsync(tool, dictionary);
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        await _host.StopAsync();
        _host.Dispose();
    }
}

/// <summary>Reading tool results.</summary>
public static class ToolResultExtensions
{
    /// <summary>The structured content as a JSON object.</summary>
    public static JsonObject Structured(this CallToolResult result)
    {
        // Synchronous, so that tests can use it in expressions: Assert.Fail throws.
        if (result.IsError is true)
        {
            Assert.Fail("The call failed: " + result.Summary());
        }

        if (result.StructuredContent is not { } structured)
        {
            Assert.Fail("The result has no structured content.");
            throw new UnreachableException();
        }

        return JsonNode.Parse(structured.GetRawText())!.AsObject();
    }

    /// <summary>The first text block: the summary, or the error message.</summary>
    public static string Summary(this CallToolResult result)
        => result.Content[0] is TextContentBlock text
            ? text.Text
            : throw new InvalidOperationException($"The first content block is a {result.Content[0].GetType().Name}, not text.");

    /// <summary>All the text the result carries, structured content included.</summary>
    public static string AllText(this CallToolResult result)
        => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(t => t.Text))
           + "\n" + result.StructuredContent?.GetRawText();
}
