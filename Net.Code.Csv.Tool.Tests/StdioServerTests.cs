using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tool.Tests;

/// <summary>
/// Runs <c>netcsv mcp</c> as a process and talks to it over standard input and output, line by line, to check that
/// standard output carries nothing but protocol messages and that the server stops when its input closes.
/// </summary>
public class StdioServerTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    [Test]
    public async Task Mcp_OverStdio_WritesOnlyProtocolMessagesAndStopsWhenInputCloses()
    {
        _folder.File("orders.csv", TempFolder.Orders);
        var netcsv = Path.Combine(AppContext.BaseDirectory, "netcsv.dll");
        var start = new ProcessStartInfo("dotnet", [netcsv, "mcp", "--root", _folder.Path])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = _folder.Path,
        };
        using var process = Process.Start(start)!;
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            var lines = new List<string>();
            async Task<JsonObject> Request(int id, string method, object parameters)
            {
                var message = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = parameters });
                await process.StandardInput.WriteLineAsync(message);
                await process.StandardInput.FlushAsync();
                while (true)
                {
                    var line = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30))
                        ?? throw new InvalidOperationException("The server closed its output. " + await stderr);
                    lines.Add(line);
                    var response = JsonNode.Parse(line)!.AsObject();
                    if (response["id"]?.GetValue<int>() == id) return response;
                }
            }

            var initialize = await Request(1, "initialize", new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { },
                clientInfo = new { name = "stdio-test", version = "1.0" },
            });
            await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            var list = await Request(2, "tools/list", new { });
            var call = await Request(3, "tools/call", new { name = "csv_inspect", arguments = new { path = "orders.csv" } });

            await Assert.That(initialize["result"]!["serverInfo"]!["name"]!.GetValue<string>()).IsEqualTo("netcsv");
            await Assert.That(list["result"]!["tools"]!.AsArray().Count).IsEqualTo(4);
            await Assert.That(call["result"]!["structuredContent"]!["dialect"]!["delimiter"]!.GetValue<string>()).IsEqualTo(";");

            // Every line on standard output is a JSON-RPC message.
            foreach (var line in lines)
            {
                await Assert.That(JsonNode.Parse(line)!["jsonrpc"]!.GetValue<string>()).IsEqualTo("2.0");
            }

            process.StandardInput.Close();
            await Assert.That(process.WaitForExit(TimeSpan.FromSeconds(30))).IsTrue().Because("The server did not stop when its input closed.");
            await Assert.That(process.ExitCode).IsEqualTo(0);
            await Assert.That(await process.StandardOutput.ReadLineAsync()).IsNull();
            await Assert.That(await stderr).IsEqualTo("");
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }
}
