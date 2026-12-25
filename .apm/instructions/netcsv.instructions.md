---
description: Rules specific to netcsv, Net.Code.Csv (owned by this repository; compiled into AGENTS.md with the harness rules)
applyTo: "**"
---

# netcsv (Net.Code.Csv)

A CSV reader and writer for .NET: read into an `IDataReader` or straight into your own types, inspect an unknown file
(dialect, column types, a schema contract), and write records back. Packages `Net.Code.Csv` (the library) and
`Net.Code.Csv.Tool` (the `netcsv` command and MCP server) on nuget.org; repository `co-creative/netcsv`.

## Repository

- Library: `Net.Code.Csv` (targets `netstandard2.1`, and `net10.0` for the vectorized
  separator search in `Impl/StructuralIndex.cs`; nullable annotations off, the public API is not annotated).
  Public entry points in `ReadCsv.cs` and `WriteCsv.cs`; the parser, layout and conversion helpers under `Impl/`.
- Tool: `Net.Code.Csv.Tool` (`net10.0`, the `netcsv` .NET tool); command logic in `Commands/`, independent of
  System.CommandLine, which is used only in `Cli/`. `Net.Code.Csv.Contract` (`net10.0`, not packable; namespaces
  `Net.Code.Csv.Tool.*`) holds the schema contract and its JSON context, shared by the tool and the playground; the
  tool package carries the assembly.
- Tests (TUnit on Microsoft.Testing.Platform): `Net.Code.Csv.Tests.Unit` (sample inputs under `SampleFiles/`, the
  playground's logic under `Playground/`) and `Net.Code.Csv.Tool.Tests` (runs the commands in-process; the symbolic
  link tests of `RootPolicyTests` need the privilege to create links, which Windows does not give by default).
  `Net.Code.Csv.Tests.Unit` runs one test at a time (code pages provider, console, culture), with
  `EncodingFallbackTests` first. `DocumentationSnippetTests` compiles every ```` ```csharp ```` block in `docs/` and
  runs those that state their output in `// ...` comments; mark an excerpt ```` ```csharp fragment ````.
- Parser regression tests: `ParserV2RegressionTests` compares fuzz and buffer-boundary cases against
  `Csv/ParserV2Golden.txt`. If a deliberate behaviour change breaks them, regenerate the affected entries and say why
  in the commit.
- Playground: `Net.Code.Csv.Playground` (Blazor WebAssembly, `net10.0`); logic in plain classes
  (`CsvPlayground.cs` and its helpers), page in `App.razor`, styles and browser calls under `wwwroot/`. It uses the
  site's stylesheet and script (`../assets/`), so run it on the built site (`kit site`), whose header fills the
  `<!-- site:header -->` block of `wwwroot/index.html`.
- Site host: `Net.Code.Csv.Site` (`DocSite.Run`). `docs/design/` holds historical design notes: frozen, published
  but not in the navigation; new decisions are OpenSpec changes.
- Benchmarks: `CsvTest` (BenchmarkDotNet, against CsvHelper and Sep; `CsvTest/test.csv` is also the playground's
  "semicolon" sample). `Export-Benchmarks.ps1` turns its CSV report into an Excel workbook (PowerShell module ImportExcel).

## Rules

- Prefer a small public API; keep internals under `Impl/`, and extend reading through `CsvLayout` and
  `CsvBehaviour` rather than ad hoc parsing.
- Performance work on the reader and writer follows a tight loop: measure, change one thing, measure again. Capture
  a baseline with `dotnet run --project CsvTest -c Release`, make one change in the hot path (the parser:
  `Impl/CsvStateMachine.cs`, `Impl/CsvLineSliceBuilder.cs`), run it again and put the difference, better or worse,
  in the commit message.
