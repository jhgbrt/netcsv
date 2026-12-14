#nullable enable

using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Markdig;
using Markdig.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Net.Code.Csv.Tests.Unit.Documentation;

/// <summary>
/// Compiles every C# example in docs/ as a program of its own, against the library as it is now. When an example
/// states what it prints, it is also run and must print exactly that, in the invariant culture. Output is stated
/// either at the end of the line that prints (<c>Console.WriteLine(x); // 42</c>) or as a run of comment lines right
/// after a line that prints or a closing brace. A block marked <c>```csharp fragment</c> is skipped.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed partial class DocumentationSnippetTests
{
    private static readonly string Docs = FindDocs();

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    private static readonly Lazy<MetadataReference[]> References = new(() =>
    {
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return [.. platform.Append(typeof(ReadCsv).Assembly.Location).Distinct(StringComparer.OrdinalIgnoreCase).Select(path => MetadataReference.CreateFromFile(path))];
    });

    private const string ImplicitUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Threading.Tasks;
        """;

    public static TheoryData<string> Pages()
    {
        var data = new TheoryData<string>();
        foreach (var page in Directory.EnumerateFiles(Docs, "*.md", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Docs, path).Replace('\\', '/'))
            .Where(path => !path.StartsWith("design/", StringComparison.Ordinal))
            .Where(path => File.ReadAllText(Path.Combine(Docs, path)).Contains("```csharp", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal))
        {
            data.Add(page);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Every_CSharp_example_compiles_and_prints_what_it_says(string page)
    {
        var markdown = File.ReadAllText(Path.Combine(Docs, page));
        var document = Markdown.Parse(markdown, new MarkdownPipelineBuilder().UseYamlFrontMatter().Build());
        var problems = new List<string>();
        foreach (var block in document.Descendants<FencedCodeBlock>())
        {
            if (block.Info is not ("csharp" or "cs") || (block.Arguments ?? string.Empty).Contains("fragment", StringComparison.Ordinal))
            {
                continue;
            }

            var code = block.Lines.ToString();
            var where = $"{page}:{block.Line + 1}";
            var (image, errors) = Compile(code);
            if (errors.Count > 0)
            {
                problems.Add($"{where} does not compile:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", errors.Take(5))}");
                continue;
            }

            var expected = ExpectedOutput(code);
            if (expected.Count == 0)
            {
                continue;
            }

            var actual = Run(image!);
            if (!actual.SequenceEqual(expected))
            {
                problems.Add($"{where} prints{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", actual)}{Environment.NewLine}but its comments say{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", expected)}");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine + Environment.NewLine, problems));
    }

    [Fact]
    public void The_output_comments_are_found()
    {
        var code = """
            Console.WriteLine(1); // one
            foreach (var x in new[] { 2, 3 })
            {
                Console.WriteLine(x);
            }
            // 2
            // 3

            // A remark before code, not output.
            Console.Write("4\n");
            // 4
            """;

        Assert.Equal(["one", "2", "3", "4"], ExpectedOutput(code));
    }

    /// <summary>The lines an example says it prints, in order.</summary>
    internal static List<string> ExpectedOutput(string code)
    {
        var lines = code.ReplaceLineEndings("\n").Split('\n');
        var expected = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            var inline = PrintsComment().Match(lines[i]);
            if (inline.Success)
            {
                expected.Add(inline.Groups["output"].Value.Trim());
                continue;
            }

            var previous = lines[i].Trim();
            if (previous == "}" || PrintsStatement().IsMatch(previous))
            {
                while (i + 1 < lines.Length && OutputLine().Match(lines[i + 1]) is { Success: true } output)
                {
                    expected.Add(output.Groups["output"].Value.Trim());
                    i++;
                }
            }
        }

        return expected;
    }

    /// <summary>Compiles a complete program with the library and the implicit usings of a console project.</summary>
    internal static (byte[]? Image, IReadOnlyList<Diagnostic> Errors) Compile(string code)
    {
        var compilation = CSharpCompilation.Create(
            "Snippet" + Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(code, ParseOptions), CSharpSyntaxTree.ParseText(ImplicitUsings, ParseOptions)],
            References.Value,
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        var errors = emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        return (errors.Count == 0 ? image.ToArray() : null, errors);
    }

    /// <summary>Runs a compiled program in a temporary folder and returns the lines it printed, in the invariant culture.</summary>
    internal static List<string> Run(byte[] image)
    {
        var assembly = Assembly.Load(image);
        var entry = assembly.EntryPoint!;
        // TypeDescriptor finds [TypeConverter] types by name; an assembly loaded from bytes must be resolved by hand.
        ResolveEventHandler resolve = (_, args) => args.Name == assembly.FullName ? assembly : null;
        var original = Console.Out;
        var culture = CultureInfo.CurrentCulture;
        var directory = Environment.CurrentDirectory;
        var scratch = Directory.CreateTempSubdirectory("netcsv-docs-");
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Console.SetOut(output);
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Environment.CurrentDirectory = scratch.FullName;
        try
        {
            var result = entry.Invoke(null, entry.GetParameters().Length == 0 ? null : [Array.Empty<string>()]);
            if (result is Task task)
            {
                task.GetAwaiter().GetResult();
            }
        }
        finally
        {
            Console.SetOut(original);
            AppDomain.CurrentDomain.AssemblyResolve -= resolve;
            CultureInfo.CurrentCulture = culture;
            Environment.CurrentDirectory = directory;
            scratch.Delete(recursive: true);
        }

        return [.. output.ToString().ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').Select(line => line.Trim())];
    }

    private static string FindDocs()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var docs = Path.Combine(folder.FullName, "docs");
            if (File.Exists(Path.Combine(docs, "site.json")))
            {
                return docs;
            }
        }

        throw new DirectoryNotFoundException("The docs folder was not found above the test output folder.");
    }

    [GeneratedRegex(@"^\s*Console\.Write(Line)?\(.*\);\s*//\s*(?<output>.+)$")]
    private static partial Regex PrintsComment();

    [GeneratedRegex(@"^Console\.Write(Line)?\(.*\);$")]
    private static partial Regex PrintsStatement();

    [GeneratedRegex(@"^\s*//\s?(?<output>.*)$")]
    private static partial Regex OutputLine();
}

/// <summary>Tests that redirect the console or change the current folder run one at a time.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConsoleCollection
{
    public const string Name = "Console";
}
