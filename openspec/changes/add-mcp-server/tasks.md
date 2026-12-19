## 1. Server

- [ ] 1.1 Add `ModelContextProtocol` (current stable version, pinned) and `Microsoft.Extensions.Hosting` to
      `Net.Code.Csv.Tool`; add the `mcp` command with stdio transport and logging to standard error
- [ ] 1.2 In-memory MCP client test harness in `Net.Code.Csv.Tool.Tests`; test `McpServerTests.ListTools_ReturnsFourReadOnlyTools`

## 2. Path policy

- [ ] 2.1 `RootPolicy` (canonical paths, link resolution, prefix check, client roots intersected); tests
      `RootPolicyTests` for `..` escape, symbolic link escape, case differences on Windows, and the default root

## 3. Tools

- [ ] 3.1 `csv_inspect`, `csv_schema`, `csv_validate` calling the CLI command classes; tests that each result equals the
      CLI's JSON for the same file, and the inline-contract validate scenario
- [ ] 3.2 `csv_preview` with offset, row cap and value truncation; tests `PreviewToolTests` (decimal comma, cap at 100,
      truncated value, line numbers)
- [ ] 3.3 Result size cap with "omitted" notes; test with a 2 000-column file
- [ ] 3.4 Structured-content rule; test with an instruction-like cell value

## 4. Docs and release

- [ ] 4.1 Document `netcsv mcp` with configuration for Claude Code, Claude Desktop and VS Code, the root policy and the
      limits; list the page in `docs/site.json` if it is a new page
- [ ] 4.2 Update RELEASE_NOTES.md and README
- [ ] 4.3 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
