## Why

Many agent hosts have no shell (Claude Desktop, chat in an IDE, hosted agents), or allow one only with a prompt per
command. There, the `netcsv` CLI is out of reach and the agent falls back to reading raw file text into its context,
which is slow, costly and where the delimiter and culture mistakes happen. An MCP server gives those hosts the same
inspect, schema and validate operations as typed tools, plus a small parsed preview, with paths and output sizes kept
under control.

## What Changes

- New command `netcsv mcp` in the `Net.Code.Csv.Tool` package: an MCP server over stdio.
- Tools, all read-only: `csv_inspect`, `csv_schema`, `csv_validate` (the CLI commands as tools) and `csv_preview`
  (parsed rows from an offset, capped).
- Files are read only under the roots given with `--root` (repeatable; default the current directory).
- Every tool result is capped in size and returns structured JSON with a short text summary.
- Library, additive: `IDataReader.GetLineNumber()`, the line number of the current record of a reader created by
  `ReadCsv`, so that `csv_preview` can report line numbers through the public API.
- Not breaking: the existing library API and the existing CLI commands do not change.

Non-goals:
- No write, convert or delete tools; the server never modifies files.
- No network access, no fetching of URLs.
- No LLM calls inside the server, and no natural-language query tool.
- No HTTP transport in this change (stdio only).
- No separate NuGet package; the server ships inside the CLI tool.

## Capabilities

### New Capabilities
- `mcp-server`: the `netcsv mcp` server, its tools, the path policy and the output limits.

### Modified Capabilities
- `error-diagnostics`: the line number of the current record, counted like the line numbers of the errors.

## Impact

- Depends on `add-netcsv-cli` (the tool project, the schema contract and the commands it exposes) and through it on
  `add-csv-inspect`, `add-schema-export` and `add-read-report`.
- New package dependency, in the tool only: the official MCP C# SDK (`ModelContextProtocol`) and
  `Microsoft.Extensions.Hosting`. The library is unaffected.
- Code: `Net.Code.Csv.Tool/Mcp/`; tests in `Net.Code.Csv.Tool.Tests` with an in-memory MCP client. One extension
  method in the library (`Extensions.GetLineNumber`); no change to the parser, its hot path or the golden file.
- Docs: `docs/READING.md` mentions `GetLineNumber()`.
- Docs: a section in `docs/CLI.md` (or a new `docs/MCP.md`) with host configuration examples for Claude Code, Claude
  Desktop and VS Code; RELEASE_NOTES.md; README.
