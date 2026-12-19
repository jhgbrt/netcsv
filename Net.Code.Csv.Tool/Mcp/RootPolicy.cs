using Net.Code.Csv.Tool.Commands;

namespace Net.Code.Csv.Tool.Mcp;

/// <summary>
/// The folders the MCP server may read from. A path is allowed when its canonical form (full path, <c>..</c> resolved,
/// every symbolic link and junction resolved to its final target, and on Windows each name as stored on disk) is a
/// root or lies under one. Roots are canonicalised the same way. The comparison ignores case on Windows.
/// </summary>
public sealed class RootPolicy
{
    private const int MaxLinkDepth = 32;
    private static readonly bool IsWindows = OperatingSystem.IsWindows();
    private static readonly StringComparison Comparison = IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    private static readonly StringComparer Comparer = IsWindows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private RootPolicy(IReadOnlyList<string> roots, string baseDirectory)
    {
        Roots = roots;
        BaseDirectory = baseDirectory;
    }

    /// <summary>The canonical roots. Empty when client roots do not overlap the server's roots.</summary>
    public IReadOnlyList<string> Roots { get; }

    /// <summary>The folder that relative paths are resolved against: the first root given to the server.</summary>
    public string BaseDirectory { get; }

    /// <summary>The policy for the roots given with <c>--root</c>, or the working directory when none is given.</summary>
    /// <param name="roots">The roots; relative roots are resolved against <paramref name="workingDirectory"/>.</param>
    /// <param name="workingDirectory">The working directory of the server.</param>
    /// <exception cref="NetcsvException">A root is not an existing folder.</exception>
    public static RootPolicy Create(IReadOnlyList<string> roots, string workingDirectory)
    {
        var given = roots.Count > 0 ? roots : [workingDirectory];
        var canonical = new List<string>();
        foreach (var root in given)
        {
            var path = TryCanonicalize(root, workingDirectory);
            if (path is null || !Directory.Exists(path)) throw new NetcsvException($"The root '{root}' is not an existing folder.");
            if (!canonical.Contains(path, Comparer)) canonical.Add(path);
        }
        return new RootPolicy(canonical, canonical[0]);
    }

    /// <summary>
    /// The canonical path of <paramref name="path"/> if it lies under a root. The file is not opened or read: only
    /// the names of its folders and the targets of links are looked at.
    /// </summary>
    /// <exception cref="NetcsvException">The path is empty, invalid, or outside the roots.</exception>
    public string Resolve(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new NetcsvException("No file given.");
        if (Roots.Count == 0)
        {
            throw new NetcsvException("No folder is allowed: the client's roots do not overlap the server's roots.");
        }
        var canonical = TryCanonicalize(path, BaseDirectory);
        if (canonical is null || !Roots.Any(root => IsUnder(canonical, root)))
        {
            throw new NetcsvException($"'{path}' is outside the allowed roots: {string.Join(", ", Roots)}.");
        }
        return canonical;
    }

    /// <summary>
    /// The policy narrowed to client roots: the parts of the tree that lie both under a server root and under a client
    /// root. Client roots never widen access. Paths that cannot be canonicalised are ignored; no paths at all leaves
    /// the policy as it is.
    /// </summary>
    public RootPolicy Narrow(IEnumerable<string> clientRoots)
    {
        var client = clientRoots.Select(r => TryCanonicalize(r, BaseDirectory)).OfType<string>().ToList();
        if (client.Count == 0) return this;

        var narrowed = new List<string>();
        foreach (var c in client)
        {
            foreach (var root in Roots)
            {
                var overlap = IsUnder(c, root) ? c : IsUnder(root, c) ? root : null;
                if (overlap is not null && !narrowed.Contains(overlap, Comparer)) narrowed.Add(overlap);
            }
        }
        return new RootPolicy(narrowed, BaseDirectory);
    }

    /// <summary>Whether <paramref name="path"/> is <paramref name="root"/> or lies under it; both canonical.</summary>
    private static bool IsUnder(string path, string root)
    {
        if (string.Equals(path, root, Comparison)) return true;
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, Comparison);
    }

    /// <summary>The canonical form of a path, or null when it is not a valid path.</summary>
    internal static string? TryCanonicalize(string path, string basePath)
    {
        try
        {
            return Canonicalize(Path.GetFullPath(path, basePath), 0);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string Canonicalize(string fullPath, int depth)
    {
        if (depth > MaxLinkDepth) throw new IOException("Too many levels of links.");

        var root = Path.GetPathRoot(fullPath);
        if (string.IsNullOrEmpty(root)) throw new ArgumentException("The path has no root.", nameof(fullPath));
        var segments = fullPath[root.Length..].Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        var current = root;
        for (var i = 0; i < segments.Length; i++)
        {
            var next = Path.Join(current, segments[i]);
            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (info.LinkTarget is not null)
            {
                // A symbolic link or junction, also one whose target is missing: continue from its final target.
                var target = info.ResolveLinkTarget(returnFinalTarget: true)
                    ?? throw new IOException("The link target cannot be resolved.");
                current = Canonicalize(target.FullName, depth + 1);
            }
            else if (!info.Exists)
            {
                // Nothing on disk to resolve: keep the rest of the path as given.
                return Path.Join([current, .. segments[i..]]);
            }
            else
            {
                current = IsWindows ? Path.Join(current, NameOnDisk(current, segments[i])) : next;
            }
        }
        return current;
    }

    /// <summary>
    /// The name of an existing entry as stored on disk, so that a short (8.3) name or a different case gives the same
    /// canonical path as the long name.
    /// </summary>
    private static string NameOnDisk(string folder, string name)
    {
        if (name.IndexOfAny(['*', '?', '<', '>', '"']) >= 0) return name;
        try
        {
            return new DirectoryInfo(folder).EnumerateFileSystemInfos(name).FirstOrDefault()?.Name ?? name;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return name;
        }
    }
}
