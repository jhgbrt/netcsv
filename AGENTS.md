# Repository Guidelines

## Project Structure & Module Organization
- `Net.Code.Csv/`: Core library (targets `netstandard2.1`); public entry points in `ReadCsv.cs` and `WriteCsv.cs`; internal engines under `Impl/` (parser, state machine, layout).
- `Net.Code.Csv.Tests.Unit/`: xUnit tests targeting `net10.0`; sample inputs under `SampleFiles/`.
- `Net.Code.Csv.Tool/`: the `netcsv` .NET tool (`net10.0`, package `Net.Code.Csv.Tool`); command logic in `Commands/`, independent of System.CommandLine, which is used only in `Cli/`. Tests in `Net.Code.Csv.Tool.Tests/` run the commands in-process.
- `Net.Code.Csv.Contract/`: the schema contract (`Contract/`), its JSON context and the helpers it needs (`net10.0`, not packable; namespaces `Net.Code.Csv.Tool.*`), shared by the tool and the playground; the tool package carries the assembly.
- `Net.Code.Csv.Playground/`: the Blazor WebAssembly playground (`net10.0`, not packable), published by `pages.yml` into the site under `/playground/`; logic in plain classes (`CsvPlayground.cs` and its helpers), tested in `Net.Code.Csv.Tests.Unit/Playground/`; page in `App.razor`, styles and the few browser calls under `wwwroot/`. Run it on the published site (it uses the site stylesheet `../assets/site.css`).
- `Version.props`: the one version number of the library and the tool.
- `RELEASING.md`: how a release is made, and the one-time nuget.org setup for the tool.
- `CsvTest/`: Small console app/benchmarks using the library; run locally for manual checks and benchmarks.
- `.github/workflows/`: CI for build, tests, and publishing; `pages.yml` publishes the documentation site and the playground.
- `docs/`: Source of the documentation site (https://jhgbrt.github.io/netcsv/). `docs/site.json` sets the navigation; every page must be listed there or match an `unlisted` pattern.
- `Net.Code.Csv.Site/`: Builds the site from `docs/` (Markdig, theme under `Theme/`); fails on broken links and unlisted pages. Ported from the sibling `graph` repository.
- `docs/design/`: Historical design notes (specs written during the span/parser rework); not kept in sync with the code. Published but not in the navigation. Frozen: don't add to it; new decisions are OpenSpec changes.
- `openspec/`: OpenSpec specs (`specs/`, current behaviour) and changes (`changes/`, work in progress and archive); see the OpenSpec section.

## OpenSpec
- Plan and record work with OpenSpec (`openspec/`; commands `/opsx:explore`, `/opsx:propose`, `/opsx:apply`,
  `/opsx:archive`). Project context and artifact rules are in `openspec/config.yaml`; keep it in step with this file.
- Every feature, behaviour change or material decision starts as a change in `openspec/changes/<kebab-name>/`.
  Trivial fixes, mechanical refactors and typos don't need one.
- Decisions go in the change's `design.md`. `docs/design/` is frozen history.
- Specs start empty and grow from archived changes. When a change modifies older behaviour that has no spec yet,
  write the requirement for that behaviour as part of the change.
- Tick tasks in `tasks.md` as they are done and commit with them. Archive the change (`openspec archive <name>`)
  in the same pull request that finishes it. Run `openspec validate --all` before committing OpenSpec files.
- Regenerate the tool files (`.claude/`, `.github/prompts/`, `.github/skills/`, `.codex/`, `.opencode/`) with
  `openspec update`, never by hand.

## Build, Test, and Development Commands
- Prerequisite: .NET SDK 10.0 or later (`dotnet --version`).
- Restore: `dotnet restore Net.Code.Csv.slnx`.
- Build: `dotnet build Net.Code.Csv.slnx -c Release`.
- Test:
  `dotnet test -c Release`
- Sample run: `dotnet run --project CsvTest -c Release` (uses `CsvTest/test.csv`).
- Pack (NuGet): `dotnet pack Net.Code.Csv -c Release -o ./artifacts` and `dotnet pack Net.Code.Csv.Tool -c Release -o ./artifacts`.
- Docs site: `dotnet run --project Net.Code.Csv.Site -c Release -- docs _site`, then serve `_site` over HTTP (e.g. `python -m http.server -d _site`). With the playground: first `dotnet publish Net.Code.Csv.Playground -c Release -o <tmp>` and copy `<tmp>/wwwroot` to `_site/playground`, then build the docs with `--keep playground`.
- Docs examples: `DocumentationSnippetTests` compiles every ```` ```csharp ```` block in `docs/` and runs those that state their output in `// ...` comments; mark a block ```` ```csharp fragment ```` to skip it.

## Coding Style & Naming Conventions
- Language: C#; indent with 4 spaces; file‑scoped namespaces.
- Naming: PascalCase for types/methods; camelCase for locals/params; `_camelCase` for private fields.
- Brace/formatting: follow existing files. Use `dotnet format` if available to align with standard C# style.
- Public API changes: prefer minimal surface area; keep internals under `Impl/`.

## Testing Guidelines
- Framework: xUnit (`[Fact]`, `[Theory]`).
- Location: add tests in `Net.Code.Csv.Tests.Unit/*` mirroring feature area (e.g., `Csv/WriteCsvTests.cs`).
- Naming: method names in Given_When_Then or clear underscore style, e.g., `FromString_WhenInputNull_Throws`.
- Run: `dotnet test -c Release`. Aim to cover parsing, layout, and edge cases (quotes, headers, encodings).

## Performance Workflow
- Reader/writer performance work must follow a tight loop: **measure → change one thing → measure again**.
- Capture a BenchmarkDotNet baseline by running `dotnet run --project CsvTest -c Release` (records are emitted by `CsvReaderBenchmark`); save the relevant table for reference.
- Implement exactly one performance-focused change in the hot path, keeping unrelated refactors for later.
- Re-run the benchmark command, compare against the saved baseline, and summarize the delta (positive or negative) in your PR description.
- Focus performance efforts on the V2 parser (`Impl/CsvStateMachine.cs`, `Impl/CsvLineSliceBuilder.cs`).

## Commit & Pull Request Guidelines
- Commits: imperative mood (“Add CsvStateMachine test”); keep focused; reference issues (`#123`) when applicable.
- PRs: clear description, rationale, and scope; link issues; include tests for behavior changes; update README if user-facing.
- CI: ensure all workflows pass; no failing or skipped tests without justification.

## Architecture Notes
- Entry points: `ReadCsv`/`WriteCsv` create `CsvLayout` + `CsvBehaviour` and drive a streaming state machine.
- Internals: `Impl/` contains parser, header detection, and conversion helpers; prefer extending via behavior/layout rather than ad‑hoc parsing.
- Parser: there is a single parser (`Impl/CsvParser.cs` + `Impl/CsvStateMachine.cs`); the old V1 parser has been removed (see git history). `CsvParserKind` and `CsvBehaviour.Parser` were removed in 7.0.
- Parser regression tests: `ParserV2RegressionTests` compares fuzz and buffer-boundary cases against `Csv/ParserV2Golden.txt` (recorded from V1). If a deliberate behaviour change breaks these, regenerate the affected entries and explain why in the PR.
