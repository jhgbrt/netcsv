## 1. Server

- [x] 1.1 Add `ModelContextProtocol` (current stable version, pinned) and `Microsoft.Extensions.Hosting` to
      `Net.Code.Csv.Tool`; add the `mcp` command with stdio transport and logging to standard error; test
      `StdioServerTests` (only protocol messages on standard output, exit when input closes)
- [x] 1.2 In-memory MCP client test harness in `Net.Code.Csv.Tool.Tests` (`McpHarness`); test
      `McpServerTests.ListTools_ReturnsTheReadOnlyTools` for the three tools of part 1. The spec's four-tools test,
      `McpServerTests.ListTools_ReturnsFourReadOnlyTools`, is in place but skipped until 3.1b adds `csv_validate`

## 2. Path policy

- [x] 2.1 `RootPolicy` (canonical paths, link resolution, prefix check, client roots intersected); tests
      `RootPolicyTests` for `..` escape, symbolic link escape, case differences on Windows, and the default root

## 3. Tools

- [x] 3.1 `csv_inspect` and `csv_schema` calling the CLI command classes; tests that each result equals the CLI's JSON
      (or C# source) for the same file (`McpServerTests`)
- [ ] 3.1b `csv_validate` calling the `validate` command class (needs `add-netcsv-cli` task 3.3, which needs
      `add-read-report`); add it to `NetcsvMcpServer.ToolTypes` (or as a method of `NetcsvTools`); tests that its result
      equals `netcsv validate --json`, the inline-contract validate scenario, and un-skip
      `McpServerTests.ListTools_ReturnsFourReadOnlyTools` (and remove the three-tools test); add it to `docs/MCP.md`
      and the release note
- [x] 3.2 `csv_preview` with offset, row cap and value truncation; tests `PreviewToolTests` (decimal comma, cap at 100,
      truncated value, line numbers); `IDataReader.GetLineNumber()` in the library, tests `LineNumberTests`
- [x] 3.3 Result size cap with "omitted" notes; test with a 2 000-column file (`OutputLimitTests`)
- [x] 3.4 Structured-content rule; test with an instruction-like cell value (`ContentIsDataTests`)

## 4. Docs and release

- [x] 4.1 Document `netcsv mcp` with configuration for Claude Code, Claude Desktop and VS Code, the root policy and the
      limits; list the page in `docs/site.json` if it is a new page
- [x] 4.2 Update RELEASE_NOTES.md and README
- [x] 4.3 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
