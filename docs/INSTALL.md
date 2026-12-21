# Install

The library is a single NuGet package, [Net.Code.Csv](https://www.nuget.org/packages/Net.Code.Csv). It targets .NET Standard 2.1, so it runs on .NET Core 3.0 and later, including every current .NET version. It does not run on .NET Framework, which does not implement .NET Standard 2.1.

## Add the package

Pick the way your project manages packages:

```bash tab=".NET CLI"
dotnet add package Net.Code.Csv
```

```xml tab="PackageReference"
<ItemGroup>
  <PackageReference Include="Net.Code.Csv" Version="{{version}}" />
</ItemGroup>
```

```xml tab="Central package management"
<!-- Directory.Packages.props -->
<ItemGroup>
  <PackageVersion Include="Net.Code.Csv" Version="{{version}}" />
</ItemGroup>

<!-- In the project file -->
<ItemGroup>
  <PackageReference Include="Net.Code.Csv" />
</ItemGroup>
```

```bash tab="Paket"
paket add Net.Code.Csv
```

```powershell tab="Package Manager Console"
Install-Package Net.Code.Csv
```

The package depends on two small packages, which NuGet installs with it: `Ude.NetStandard`, which detects the encoding of a file, and `Microsoft.Bcl.AsyncInterfaces`, for writing from an `IAsyncEnumerable<T>`.

## The netcsv command

The [netcsv command](CLI.md) inspects a CSV file and writes a schema for it from the shell. It is a .NET tool in its own package, [Net.Code.Csv.Tool](https://www.nuget.org/packages/Net.Code.Csv.Tool), and needs .NET 10:

```sh
dotnet tool install -g Net.Code.Csv.Tool
```

## Check that it works

Add one `using` and read a line of CSV:

```csharp
using Net.Code.Csv;

using var reader = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
reader.Read();
Console.WriteLine(reader.GetString(0)); // John
```

## Versions

This site describes version {{version}}, the version that NuGet installs by default. The [release notes](RELEASE_NOTES.md) say what changed in each version since 6.0.

To build the library from source instead, clone the [repository](https://github.com/co-creative/netcsv) and run `dotnet build Net.Code.Csv.slnx -c Release`. You need the .NET SDK that `global.json` names (11.0).

## Where to go next

The [quickstart](QUICKSTART.md) reads and writes a small file in a few lines each.
