## 1. Project

- [ ] 1.1 Add `Net.Code.Csv.Tool` (net10.0, `PackAsTool`, `ToolCommandName` = `netcsv`, package ID
      `Net.Code.Csv.Tool`, System.CommandLine) to `Net.Code.Csv.slnx`, and a test project `Net.Code.Csv.Tool.Tests` that runs the
      commands in-process and captures output and exit code

## 2. Schema contract

- [ ] 2.1 Contract model with System.Text.Json source generation; mapping to `CsvDialect` and `CsvSchema`; tests
      `SchemaContractTests` (round trip, unknown version, unknown type)

## 3. Commands

- [ ] 3.1 `inspect` with `--json` and overrides; tests `InspectCommandTests` for each spec scenario
- [ ] 3.2 `schema` with `--csharp` and `--out`; tests `SchemaCommandTests`
- [ ] 3.3 `validate`; tests `ValidateCommandTests` (clean file exit 0, bad value exit 1)
- [ ] 3.4 Error handling and exit code 2 with empty standard output; tests `ErrorExitCodeTests`

## 4. Publishing

- [ ] 4.1 Pack `Net.Code.Csv.Tool` in the publish workflow; test locally with `dotnet pack` and
      `dotnet tool install --add-source ./artifacts -g Net.Code.Csv.Tool`
- [ ] 4.2 Configure trusted publishing for the new package ID on nuget.org (manual, maintainer)

## 5. Docs and release

- [ ] 5.1 Add `docs/CLI.md` and list it in `docs/site.json`; add the install command to `docs/INSTALL.md`
- [ ] 5.2 Update RELEASE_NOTES.md and README
- [ ] 5.3 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
