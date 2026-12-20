using Net.Code.Csv.Site;

// Usage: dotnet run --project Net.Code.Csv.Site -- <docs folder> <output folder> [--keep <folder>]... [--version <version>]
// --version: the latest version on nuget.org (tools/build-site.sh asks nuget.org), shown on the site.
// Builds the documentation site and exits with 1 when any page or link has a problem.
if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: Net.Code.Csv.Site <docs folder> <output folder> [--keep <folder>]... [--version <version>]");
    return 2;
}

var keep = new List<string>();
string? version = null;
for (var i = 2; i < args.Length; i++)
{
    if (args[i] == "--keep" && i + 1 < args.Length)
    {
        keep.Add(args[++i]);
    }
    else if (args[i] == "--version" && i + 1 < args.Length)
    {
        version = args[++i];
    }
    else
    {
        Console.Error.WriteLine($"Unknown argument: {args[i]}");
        return 2;
    }
}

var result = SiteBuilder.Build(args[0], args[1], keep, version);
foreach (var error in result.Errors)
{
    Console.Error.WriteLine("error: " + error);
}

Console.WriteLine($"{result.PageCount} pages, {result.Errors.Count} errors.");
return result.Errors.Count == 0 ? 0 : 1;
