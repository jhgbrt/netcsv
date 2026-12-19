## Context

`add-netcsv-cli` adds the `netcsv` tool with `inspect`, `schema` and `validate`, their JSON output and the schema
contract. MCP hosts start a server process and call its tools over stdio. The official C# SDK (`ModelContextProtocol`)
hosts tools on `Microsoft.Extensions.Hosting` and generates tool schemas from method signatures.

## Goals / Non-Goals

**Goals:** the CLI's operations available to agents without a shell; safe defaults (read-only, path roots, size
caps); one implementation behind both surfaces.

**Non-Goals:** HTTP/SSE transport, authentication, write tools, a separate package.

## Decisions

**CLI or MCP: both, sharing one core.** For an agent that has a shell, the CLI is enough and costs less to set up;
that was the first assessment. MCP is added for hosts without a shell or with per-command approval, where it is the
only way to give the agent parsed data instead of raw text. Typed tool parameters also remove quoting problems with
delimiters such as `;` and `|` on the command line. Both surfaces call the same command classes and the same JSON
serialisation; the "tools match the CLI" requirement keeps them equal.

**`netcsv mcp`, not a separate package.** One install gives both surfaces, and the server shares the contract code.
Host configuration is `{"command": "netcsv", "args": ["mcp", "--root", "<folder>"]}`. A separate `Net.Code.Csv.Mcp`
package would duplicate the contract and the commands for no gain.

**stdio only.** Every major host supports it; it needs no port, no authentication and no process lifetime
management. HTTP can be added later behind the same tools.

**Path policy enforced on the server, from `--root`.** The server canonicalises the path (`Path.GetFullPath`), resolves
symbolic links and junctions on every segment (`FileSystemInfo.ResolveLinkTarget`), and checks the result against the
canonical roots with a separator-terminated, case-insensitive (Windows) prefix comparison. MCP client "roots" are not
trusted to widen access; if the client sends roots, the server uses the intersection with `--root`. Default root: the
working directory, which is what hosts set to the project folder.

**Fixed caps.** 32 KiB per result and 100 preview rows keep a single call from filling an agent's context. The caps
are constants in this change; options can come later if they prove too tight.

**Untrusted content stays in structured fields.** A CSV file can contain text written to manipulate an agent. The
server cannot prevent that, but it never puts cell values into its own prose, and the tool descriptions say that
values are file content.

**Result shape: summary, structured content, JSON copy.** Each result has a summary written by the server (counts and
fixed words only; no column names, values or encoding names from the file), the JSON as `structuredContent`, and the
same JSON as a second text block. The copy is there because the protocol asks servers to mirror structured content in
text for clients that read only text; it holds file text only inside the JSON. The tools declare no output schema:
the `omitted` object is added only when a result is shortened, and a strict client could reject a result that does
not match a declared schema. The server builds `CallToolResult` itself instead of letting the SDK serialise a return
value, so it controls both blocks and the error text.

**Errors as tool results.** `NetcsvException` messages (the same sentences the command prints) become error results.
Any other exception gives only its type name: messages of library exceptions such as `MalformedCsvException` quote
raw file content. Details go to the log on standard error.

**Shortening.** Sizes are measured as UTF-8 with the default JSON encoder, which escapes non-ASCII characters: an upper
bound for any client's serialisation. Items are removed from the end of a list by binary search, in a fixed order per
tool: `csv_inspect` anomalies then columns; `csv_schema` columns, or for C# the last lines; `csv_validate` rejection
groups, then empty-value columns, then column statistics (the counts and `valid` stay); `csv_preview` rows (keeping
one) then columns. A shortened contract keeps the `omitted` property, which the contract parser refuses as unknown, so
it cannot be used to validate a file by mistake; the summary says it is incomplete.

**Line numbers through a public accessor.** `csv_preview` needs the line of each row, and the tool uses only the
library's public API. Counting line breaks in the tool would be wrong for quoted line breaks and skipped empty and
comment lines, so the library gets one extension method, `IDataReader.GetLineNumber()`, that returns the reader's
existing internal count (the one `CsvConversionException.LineNumber` uses). It adds no work per character or per
record. That count does not include line breaks inside quoted fields; the accessor documents that rather than
changing the count, which would change the error line numbers too.

**Validate: contract inline or as a path.** `csv_validate` takes `contract` (a JSON object, or a string holding one,
since some clients send nested JSON as text) or `schemaPath`. The contract path goes through the same narrowed root
policy as the CSV path, before `ValidateCommand` opens it. A file that does not fit is a successful call with
`valid: false`; what the command reports with exit code 2 (bad contract, missing header column, value out of range)
is a tool error.

**Preview reading.** `csv_preview` inspects the file (the same sample as `csv_inspect`) and reads it with the detected
dialect and `CsvBehaviour.Default` with `MissingFieldAction.ReplaceByNull`, so a short row shows nulls instead of
ending the preview. With that setting none of the malformed inputs tried (stray and unclosed quotes, extra fields)
makes the reader throw; should it throw `MalformedCsvException`, the call fails with the line number only.

**SDK 2.5.0, as built.** Tools are static methods with `[McpServerTool(ReadOnly = true, Idempotent = true,
Destructive = false, OpenWorld = false)]`, registered with `WithTools(IEnumerable<Type>)` on a host from
`Host.CreateEmptyApplicationBuilder` (no default configuration or logging providers) and `WithStreamServerTransport`.
`netcsv mcp` passes the raw standard input and output streams and redirects `Console.Out` to standard error, so a
stray write cannot corrupt the protocol; tests pass an in-memory pipe pair to the same host. Client roots are marked
obsolete in 2.5.0 (deprecated from protocol revision 2026-07-28, SEP-2577); the server still asks for them when the
client declares the capability, and falls back to its own roots when the request fails.

**No effect on reading.** The server calls the same command classes as the CLI: no change to the library's hot path,
streaming or the golden file. `csv_preview` reads only up to `offset + rows` lines and stops.

## Risks / Trade-offs

- [SDK churn: the MCP C# SDK and protocol are still moving] → pin the version; the SDK is confined to `Mcp/`; the
  core commands do not reference it.
- [Path checks bypassed through hard links or races (TOCTOU) on a changed symlink] → the server only reads, so the
  worst case is reading a file the user could read anyway. The command opens the canonical path that was checked (all
  links already resolved), not the path the client sent; a link created or changed between the check and the open is
  not caught.
- [Rows with more fields than the header] → the reader drops the extra fields, so `csv_preview` does not show them;
  `csv_inspect` reports such lines as `fieldCount` anomalies.
- [Agents ask for preview pages until they have read the whole file] → acceptable: each page is capped, and `inspect`
  and `validate` are the intended tools for whole-file questions.

## Open Questions

- Should the server also expose the schema contract and the inspection report as MCP resources? Proposed: not until a
  host needs it.
- Resolved: `ModelContextProtocol` 2.5.0 (current stable, pinned), with `Microsoft.Extensions.Hosting` 11.0.1, the
  version the SDK's `Hosting.Abstractions` dependency requires.
