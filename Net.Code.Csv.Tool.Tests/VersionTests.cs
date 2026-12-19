using System.Reflection;
using Net.Code.Csv.Tool.Cli;

namespace Net.Code.Csv.Tool.Tests;

public class VersionTests
{
    [Fact]
    public void ToolVersion_IsTheLibraryVersion()
    {
        var library = typeof(ReadCsv).Assembly.GetName().Version;
        var tool = typeof(NetcsvCommandLine).Assembly.GetName().Version;

        Assert.Equal(library, tool);
    }

    [Fact]
    public void InformationalVersion_IsThePackageVersionWithoutCommit()
    {
        // `netcsv --version` prints the informational version of the entry assembly (checked on the installed tool;
        // in-process the entry assembly is the test host).
        var library = typeof(ReadCsv).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        var tool = typeof(NetcsvCommandLine).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        Assert.Equal(library, tool);
    }
}
