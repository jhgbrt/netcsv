// One test at a time, as under xUnit (DisableTestParallelization): tests register the code pages provider, which
// can't be undone, redirect the console (DocumentationSnippetTests) and read the current culture. A named constraint,
// so that EncodingFallbackTests can run first within it (Order).
[assembly: NotInParallel(Net.Code.Csv.Tests.Unit.TestAssemblyInfo.OneAtATime)]

namespace Net.Code.Csv.Tests.Unit;

internal static class TestAssemblyInfo
{
    public const string OneAtATime = "one-at-a-time";
}
