using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Net.Code.Csv.Tool.Commands;
using Net.Code.Csv.Tool.Mcp;

namespace Net.Code.Csv.Tool.Tests;

public class RootPolicyTests : IDisposable
{
    // data/ is the root; other/ is a sibling outside it.
    private readonly TempFolder _folder = new();
    private readonly string _data;
    private readonly string _other;

    public RootPolicyTests()
    {
        _data = Directory.CreateDirectory(_folder.Combine("data")).FullName;
        _other = Directory.CreateDirectory(_folder.Combine("other")).FullName;
        File.WriteAllText(Path.Combine(_data, "inside.csv"), TempFolder.Orders);
        File.WriteAllText(Path.Combine(_other, "file.csv"), TempFolder.Orders);
    }

    public void Dispose() => _folder.Dispose();

    private RootPolicy Policy => RootPolicy.Create([_data], _folder.Path);

    [Test]
    public async Task Resolve_FileUnderTheRoot_IsAllowed()
        => await Assert.That(Policy.Resolve(Path.Combine(_data, "inside.csv"))).IsEqualTo(Path.Combine(Policy.Roots[0], "inside.csv"));

    [Test]
    public async Task Resolve_DotDotLeavingTheRoot_IsRefusedNamingTheRoot()
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => Policy.Resolve(Path.Combine(_data, "..", "other", "file.csv")));
        await Assert.That(e.Message).Contains("is outside the allowed roots: " + Policy.Roots[0]);
    }

    [Test]
    public async Task Resolve_DotDotStayingInTheRoot_IsAllowed()
        => await Assert.That(Policy.Resolve(Path.Combine(_data, "sub", "..", "inside.csv"))).EndsWith("inside.csv");

    [Test]
    public void Resolve_SiblingWithTheRootAsPrefix_IsRefused()
    {
        // "data-secrets" starts with "data" but is not under it.
        var sibling = Directory.CreateDirectory(_folder.Combine("data-secrets")).FullName;
        Assert.ThrowsExactly<NetcsvException>(() => Policy.Resolve(Path.Combine(sibling, "keys.csv")));
    }

    [Test]
    public async Task Resolve_RelativePath_IsResolvedAgainstTheFirstRoot()
        => await Assert.That(Policy.Resolve("inside.csv")).IsEqualTo(Policy.Resolve(Path.Combine(_data, "inside.csv")));

    [Test]
    public void Resolve_RelativePathLeavingTheRoot_IsRefused()
        => Assert.ThrowsExactly<NetcsvException>(() => Policy.Resolve(Path.Combine("..", "other", "file.csv")));

    [Test]
    public async Task Resolve_EmptyPath_IsRefused()
        => await Assert.That(Assert.ThrowsExactly<NetcsvException>(() => Policy.Resolve(" ")).Message).IsEqualTo("No file given.");

    [Test]
    public void Resolve_SymbolicLinkToAFileOutsideTheRoot_IsRefused()
    {
        var link = Path.Combine(_data, "link.csv");
        File.CreateSymbolicLink(link, Path.Combine(_other, "file.csv"));

        Assert.ThrowsExactly<NetcsvException>(() => Policy.Resolve(link));
    }

    [Test]
    public async Task Resolve_SymbolicLinkInsideTheRoot_IsAllowed()
    {
        var link = Path.Combine(_data, "alias.csv");
        File.CreateSymbolicLink(link, Path.Combine(_data, "inside.csv"));

        await Assert.That(Policy.Resolve(link)).IsEqualTo(Policy.Resolve(Path.Combine(_data, "inside.csv")));
    }

    [Test]
    public async Task Resolve_LinkedFolderLeavingTheRoot_IsRefused()
    {
        // A directory junction on Windows (no privilege needed), a symbolic link elsewhere.
        var link = Path.Combine(_data, "linked");
        if (OperatingSystem.IsWindows())
        {
            using var mklink = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, _other])
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            })!;
            mklink.StandardOutput.ReadToEnd();
            mklink.WaitForExit();
            await Assert.That(mklink.ExitCode).IsEqualTo(0);
            await Assert.That(new DirectoryInfo(link).LinkTarget).IsNotNull();
        }
        else
        {
            Directory.CreateSymbolicLink(link, _other);
        }

        try
        {
            Assert.ThrowsExactly<NetcsvException>(() => Policy.Resolve(Path.Combine(link, "file.csv")));
        }
        finally
        {
            // Remove the link itself; a recursive delete of the temporary folder cannot remove a junction.
            Directory.Delete(link);
        }
    }

    [Test]
    public async Task Resolve_RootThroughALink_AllowsTheTarget()
    {
        // A root given as a link is canonicalised to its target, so paths through either name are allowed.
        var link = Path.Combine(_folder.Path, "data-link");
        Directory.CreateSymbolicLink(link, _data);
        var policy = RootPolicy.Create([link], _folder.Path);

        await Assert.That(policy.Roots).IsEquivalentTo(Policy.Roots, CollectionOrdering.Matching);
        await Assert.That(policy.Resolve(Path.Combine(link, "inside.csv"))).EndsWith("inside.csv");
        await Assert.That(policy.Resolve(Path.Combine(_data, "inside.csv"))).EndsWith("inside.csv");
    }

    [Test]
    public async Task Resolve_OtherCase_IsAllowedOnWindowsOnly()
    {
        var path = Path.Combine(_data.ToUpperInvariant(), "INSIDE.CSV");
        if (OperatingSystem.IsWindows()) await Assert.That(Policy.Resolve(path)).EndsWith("inside.csv");
        else Assert.ThrowsExactly<NetcsvException>(() => Policy.Resolve(path));
    }

    [Test]
    public async Task Create_NoRoots_UsesTheWorkingDirectory()
    {
        var policy = RootPolicy.Create([], _data);

        await Assert.That(policy.Roots).IsEquivalentTo(Policy.Roots, CollectionOrdering.Matching);
        await Assert.That(policy.BaseDirectory).IsEqualTo(policy.Roots[0]);
    }

    [Test]
    public async Task Create_MissingRoot_Throws()
    {
        var e = Assert.ThrowsExactly<NetcsvException>(() => RootPolicy.Create([_folder.Combine("missing")], _folder.Path));
        await Assert.That(e.Message).Contains("is not an existing folder");
    }

    [Test]
    public void Create_SeveralRoots_AllowsEach()
    {
        var policy = RootPolicy.Create([_data, _other], _folder.Path);

        policy.Resolve(Path.Combine(_data, "inside.csv"));
        policy.Resolve(Path.Combine(_other, "file.csv"));
        Assert.ThrowsExactly<NetcsvException>(() => policy.Resolve(Path.Combine(_folder.Path, "top.csv")));
    }

    [Test]
    public void Narrow_ClientRootInsideTheServerRoot_NarrowsAccess()
    {
        var sub = Directory.CreateDirectory(Path.Combine(_data, "sub")).FullName;
        var narrowed = Policy.Narrow([sub]);

        narrowed.Resolve(Path.Combine(sub, "x.csv"));
        Assert.ThrowsExactly<NetcsvException>(() => narrowed.Resolve(Path.Combine(_data, "inside.csv")));
    }

    [Test]
    public async Task Narrow_ClientRootAboveTheServerRoot_DoesNotWiden()
    {
        var narrowed = Policy.Narrow([_folder.Path]);

        await Assert.That(narrowed.Roots).IsEquivalentTo(Policy.Roots, CollectionOrdering.Matching);
        Assert.ThrowsExactly<NetcsvException>(() => narrowed.Resolve(Path.Combine(_other, "file.csv")));
    }

    [Test]
    public async Task Narrow_NoOverlap_RefusesEverything()
    {
        var narrowed = Policy.Narrow([_other]);

        await Assert.That(narrowed.Roots).IsEmpty();
        var e = Assert.ThrowsExactly<NetcsvException>(() => narrowed.Resolve(Path.Combine(_other, "file.csv")));
        await Assert.That(e.Message).Contains("do not overlap");
    }

    [Test]
    public async Task Narrow_NoClientRoots_KeepsTheServerRoots()
        => await Assert.That(Policy.Narrow([]).Roots).IsEquivalentTo(Policy.Roots, CollectionOrdering.Matching);

    // Through the MCP server.

    [Test]
    public async Task Inspect_PathOutsideTheRoot_IsRefusedAndNotOpened()
    {
        var outside = Path.Combine(_other, "file.csv");
        // Held open without sharing: opening it would fail with "Cannot read", not with the refusal.
        using var locked = new FileStream(outside, FileMode.Open, FileAccess.Read, FileShare.None);
        await using var mcp = await McpHarness.StartAsync(_data);

        var result = await mcp.CallAsync("csv_inspect", new { path = Path.Combine(_data, "..", "other", "file.csv") });

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Summary()).IsEqualTo($"'{Path.Combine(_data, "..", "other", "file.csv")}' is outside the allowed roots: {Policy.Roots[0]}.");
    }

    [Test]
    public async Task Preview_SymbolicLinkLeavingTheRoot_IsRefused()
    {
        var link = Path.Combine(_data, "link.csv");
        File.CreateSymbolicLink(link, Path.Combine(_other, "file.csv"));
        await using var mcp = await McpHarness.StartAsync(_data);

        var result = await mcp.CallAsync("csv_preview", new { path = link });

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Summary()).Contains("is outside the allowed roots");
    }

    [Test]
    public async Task Inspect_ClientRoots_NarrowTheServerRoots()
    {
        var sub = Directory.CreateDirectory(Path.Combine(_data, "sub")).FullName;
        File.WriteAllText(Path.Combine(sub, "deep.csv"), TempFolder.Orders);
#pragma warning disable MCP9005 // Roots are deprecated from protocol revision 2026-07-28; the server still honours them.
        var options = new McpClientOptions
        {
            Capabilities = new ClientCapabilities { Roots = new RootsCapability() },
            Handlers = new McpClientHandlers
            {
                RootsHandler = (_, _) => ValueTask.FromResult(new ListRootsResult { Roots = [new Root { Uri = new Uri(sub).AbsoluteUri }] }),
            },
        };
#pragma warning restore MCP9005
        await using var mcp = await McpHarness.StartAsync(_data, options);

        var allowed = await mcp.CallAsync("csv_inspect", new { path = Path.Combine(sub, "deep.csv") });
        var refused = await mcp.CallAsync("csv_inspect", new { path = Path.Combine(_data, "inside.csv") });

        await Assert.That(allowed.IsError is not true).IsTrue().Because(allowed.Summary());
        await Assert.That(refused.IsError).IsTrue();
        await Assert.That(refused.Summary()).Contains("is outside the allowed roots");
    }

    [Test]
    public async Task Cli_MissingRoot_ExitsWithCode2()
    {
        var result = Netcsv.Run("mcp", "--root", _folder.Combine("missing"));

        await Assert.That(result.ExitCode).IsEqualTo(ExitCodes.CouldNotRun);
        await Assert.That(result.Out).IsEqualTo("");
        await Assert.That(result.Err).StartsWith("netcsv: The root '");
    }
}
