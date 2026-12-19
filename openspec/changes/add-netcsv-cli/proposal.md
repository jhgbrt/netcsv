## Why

Agents work in a shell, and so do people checking a file quickly. Using inspection, schema export and the read report
today means writing and compiling a C# program first. A `netcsv` .NET tool makes them one command each, with output
that is short enough to paste into a conversation and a JSON form for scripts and agents. It also needs a schema file
format: a compiled record cannot be passed to a command.

## What Changes

- New project `Net.Code.Csv.Tool` (net10.0), packed as the .NET tool `Net.Code.Csv.Tool` with command `netcsv`.
- `netcsv inspect <file>`: the inspection report from `add-csv-inspect`.
- `netcsv schema <file> [--csharp <TypeName>]`: writes a JSON schema contract (default) or C# record source from
  `add-schema-export` to standard output or `--out <path>`.
- `netcsv validate <file> --schema <contract.json>`: reads the whole file with the contract, `InvalidRowAction.Skip`
  and a report from `add-read-report`, prints the report, and sets the exit code.
- Every command accepts `--json` for machine-readable output and `--max-rows`, `--delimiter`, `--encoding`,
  `--has-headers` to override detection.
- A versioned JSON schema contract (`"netcsv-schema": 1`): dialect plus columns (name, type, nullable, format).
- The publish workflow packs and pushes the tool next to the library.

Non-goals:
- No conversion between formats, no querying, no editing of CSV files (use DuckDB or a script for those).
- No `head`/preview command in this change; `add-mcp-server` adds a capped preview where no shell is available.
- No change to the library's public API.

## Capabilities

### New Capabilities
- `netcsv-cli`: the `netcsv` commands, their output and exit codes, and the JSON schema contract.

### Modified Capabilities

## Impact

- Depends on `add-csv-inspect`, `add-schema-export`, `add-read-report`.
- New project in `Net.Code.Csv.slnx`; new test project `Net.Code.Csv.Tool.Tests` (or tests in the existing project
  referencing the tool).
- New package dependency, in the tool only: System.CommandLine. The library keeps netstandard2.1 and its
  dependencies.
- `.github/workflows/`: the publish workflow packs `Net.Code.Csv.Tool` as well as `Net.Code.Csv`; trusted publishing
  must be configured on nuget.org for the new package ID.
- Docs: new page `docs/CLI.md` in `docs/site.json`; INSTALL.md (`dotnet tool install -g Net.Code.Csv.Tool`);
  RELEASE_NOTES.md; README.
