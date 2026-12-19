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

**No effect on reading.** The server calls the same command classes as the CLI: no change to the library's hot path,
streaming or the golden file. `csv_preview` reads only up to `offset + rows` lines and stops.

## Risks / Trade-offs

- [SDK churn: the MCP C# SDK and protocol are still moving] → pin the version; the SDK is confined to `Mcp/`; the
  core commands do not reference it.
- [Path checks bypassed through hard links or races (TOCTOU) on a changed symlink] → the server only reads, so the
  worst case is reading a file the user could read anyway; the check is done on the opened handle's final path where
  the platform allows it.
- [Agents ask for preview pages until they have read the whole file] → acceptable: each page is capped, and `inspect`
  and `validate` are the intended tools for whole-file questions.

## Open Questions

- Should the server also expose the schema contract and the inspection report as MCP resources? Proposed: not until a
  host needs it.
- Confirm the current stable `ModelContextProtocol` version when implementing (task 1.1).
