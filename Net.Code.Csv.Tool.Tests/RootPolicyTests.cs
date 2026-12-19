using System.Diagnostics;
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

    [Fact]
    public void Resolve_FileUnderTheRoot_IsAllowed()
        => Assert.Equal(Path.Combine(Policy.Roots[0], "inside.csv"), Policy.Resolve(Path.Combine(_data, "inside.csv")));

    [Fact]
    public void Resolve_DotDotLeavingTheRoot_IsRefusedNamingTheRoot()
    {
        var e = Assert.Throws<NetcsvException>(() => Policy.Resolve(Path.Combine(_data, "..", "other", "file.csv")));
        Assert.Contains("is outside the allowed roots: " + Policy.Roots[0], e.Message);
    }

    [Fact]
    public void Resolve_DotDotStayingInTheRoot_IsAllowed()
        => Assert.EndsWith("inside.csv", Policy.Resolve(Path.Combine(_data, "sub", "..", "inside.csv")));

    [Fact]
    public void Resolve_SiblingWithTheRootAsPrefix_IsRefused()
    {
        // "data-secrets" starts with "data" but is not under it.
        var sibling = Directory.CreateDirectory(_folder.Combine("data-secrets")).FullName;
        Assert.Throws<NetcsvException>(() => Policy.Resolve(Path.Combine(sibling, "keys.csv")));
    }

    [Fact]
    public void Resolve_RelativePath_IsResolvedAgainstTheFirstRoot()
        => Assert.Equal(Policy.Resolve(Path.Combine(_data, "inside.csv")), Policy.Resolve("inside.csv"));

    [Fact]
    public void Resolve_RelativePathLeavingTheRoot_IsRefused()
        => Assert.Throws<NetcsvException>(() => Policy.Resolve(Path.Combine("..", "other", "file.csv")));

    [Fact]
    public void Resolve_EmptyPath_IsRefused()
        => Assert.Equal("No file given.", Assert.Throws<NetcsvException>(() => Policy.Resolve(" ")).Message);

    [Fact]
    public void Resolve_SymbolicLinkToAFileOutsideTheRoot_IsRefused()
    {
        var link = Path.Combine(_data, "link.csv");
        File.CreateSymbolicLink(link, Path.Combine(_other, "file.csv"));

        Assert.Throws<NetcsvException>(() => Policy.Resolve(link));
    }

    [Fact]
    public void Resolve_SymbolicLinkInsideTheRoot_IsAllowed()
    {
        var link = Path.Combine(_data, "alias.csv");
        File.CreateSymbolicLink(link, Path.Combine(_data, "inside.csv"));

        Assert.Equal(Policy.Resolve(Path.Combine(_data, "inside.csv")), Policy.Resolve(link));
    }

    [Fact]
    public void Resolve_LinkedFolderLeavingTheRoot_IsRefused()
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
            Assert.Equal(0, mklink.ExitCode);
            Assert.NotNull(new DirectoryInfo(link).LinkTarget);
        }
        else
        {
            Directory.CreateSymbolicLink(link, _other);
        }

        try
        {
            Assert.Throws<NetcsvException>(() => Policy.Resolve(Path.Combine(link, "file.csv")));
        }
        finally
        {
            // Remove the link itself; a recursive delete of the temporary folder cannot remove a junction.
            Directory.Delete(link);
        }
    }

    [Fact]
    public void Resolve_RootThroughALink_AllowsTheTarget()
    {
        // A root given as a link is canonicalised to its target, so paths through either name are allowed.
        var link = Path.Combine(_folder.Path, "data-link");
        Directory.CreateSymbolicLink(link, _data);
        var policy = RootPolicy.Create([link], _folder.Path);

        Assert.Equal(Policy.Roots, policy.Roots);
        Assert.EndsWith("inside.csv", policy.Resolve(Path.Combine(link, "inside.csv")));
        Assert.EndsWith("inside.csv", policy.Resolve(Path.Combine(_data, "inside.csv")));
    }

    [Fact]
    public void Resolve_OtherCase_IsAllowedOnWindowsOnly()
    {
        var path = Path.Combine(_data.ToUpperInvariant(), "INSIDE.CSV");
        if (OperatingSystem.IsWindows()) Assert.EndsWith("inside.csv", Policy.Resolve(path));
        else Assert.Throws<NetcsvException>(() => Policy.Resolve(path));
    }

    [Fact]
    public void Create_NoRoots_UsesTheWorkingDirectory()
    {
        var policy = RootPolicy.Create([], _data);

        Assert.Equal(Policy.Roots, policy.Roots);
        Assert.Equal(policy.Roots[0], policy.BaseDirectory);
    }

    [Fact]
    public void Create_MissingRoot_Throws()
    {
        var e = Assert.Throws<NetcsvException>(() => RootPolicy.Create([_folder.Combine("missing")], _folder.Path));
        Assert.Contains("is not an existing folder", e.Message);
    }

    [Fact]
    public void Create_SeveralRoots_AllowsEach()
    {
        var policy = RootPolicy.Create([_data, _other], _folder.Path);

        policy.Resolve(Path.Combine(_data, "inside.csv"));
        policy.Resolve(Path.Combine(_other, "file.csv"));
        Assert.Throws<NetcsvException>(() => policy.Resolve(Path.Combine(_folder.Path, "top.csv")));
    }

    [Fact]
    public void Narrow_ClientRootInsideTheServerRoot_NarrowsAccess()
    {
        var sub = Directory.CreateDirectory(Path.Combine(_data, "sub")).FullName;
        var narrowed = Policy.Narrow([sub]);

        narrowed.Resolve(Path.Combine(sub, "x.csv"));
        Assert.Throws<NetcsvException>(() => narrowed.Resolve(Path.Combine(_data, "inside.csv")));
    }

    [Fact]
    public void Narrow_ClientRootAboveTheServerRoot_DoesNotWiden()
    {
        var narrowed = Policy.Narrow([_folder.Path]);

        Assert.Equal(Policy.Roots, narrowed.Roots);
        Assert.Throws<NetcsvException>(() => narrowed.Resolve(Path.Combine(_other, "file.csv")));
    }

    [Fact]
    public void Narrow_NoOverlap_RefusesEverything()
    {
        var narrowed = Policy.Narrow([_other]);

        Assert.Empty(narrowed.Roots);
        var e = Assert.Throws<NetcsvException>(() => narrowed.Resolve(Path.Combine(_other, "file.csv")));
        Assert.Contains("do not overlap", e.Message);
    }

    [Fact]
    public void Narrow_NoClientRoots_KeepsTheServerRoots()
        => Assert.Equal(Policy.Roots, Policy.Narrow([]).Roots);

    // Through the MCP server.

    [Fact]
    public async Task Inspect_PathOutsideTheRoot_IsRefusedAndNotOpened()
    {
        var outside = Path.Combine(_other, "file.csv");
        // Held open without sharing: opening it would fail with "Cannot read", not with the refusal.
        using var locked = new FileStream(outside, FileMode.Open, FileAccess.Read, FileShare.None);
        await using var mcp = await McpHarness.StartAsync(_data);

        var result = await mcp.CallAsync("csv_inspect", new { path = Path.Combine(_data, "..", "other", "file.csv") });

        Assert.True(result.IsError);
        Assert.Equal($"'{Path.Combine(_data, "..", "other", "file.csv")}' is outside the allowed roots: {Policy.Roots[0]}.", result.Summary());
    }

    [Fact]
    public async Task Preview_SymbolicLinkLeavingTheRoot_IsRefused()
    {
        var link = Path.Combine(_data, "link.csv");
        File.CreateSymbolicLink(link, Path.Combine(_other, "file.csv"));
        await using var mcp = await McpHarness.StartAsync(_data);

        var result = await mcp.CallAsync("csv_preview", new { path = link });

        Assert.True(result.IsError);
        Assert.Contains("is outside the allowed roots", result.Summary());
    }

    [Fact]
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

        Assert.True(allowed.IsError is not true, allowed.Summary());
        Assert.True(refused.IsError);
        Assert.Contains("is outside the allowed roots", refused.Summary());
    }

    [Fact]
    public void Cli_MissingRoot_ExitsWithCode2()
    {
        var result = Netcsv.Run("mcp", "--root", _folder.Combine("missing"));

        Assert.Equal(ExitCodes.CouldNotRun, result.ExitCode);
        Assert.Equal("", result.Out);
        Assert.StartsWith("netcsv: The root '", result.Err);
    }
}
