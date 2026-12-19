# The netcsv MCP server

`netcsv mcp` runs an [MCP](https://modelcontextprotocol.io) server on standard input and output. It gives agents in hosts without a shell, or with a prompt for every command, the same inspection, schema export and validation as the [netcsv command](CLI.md), plus a parsed preview of the rows. The agent gets parsed values instead of raw file text, so it does not have to guess the delimiter or the decimal separator.

The server comes with the tool; there is no separate package. [Install the tool](CLI.md#install) first.

## Tools

All tools only read files. Each is marked read-only, idempotent and closed-world (no network access).

| Tool | Result |
| --- | --- |
| `csv_inspect` | The JSON of [`netcsv inspect --json`](CLI.md#inspect---json): dialect, column types, anomalies. |
| `csv_schema` | The [schema contract](CLI.md#the-schema-contract) of `netcsv schema`; with `csharpTypeName` (and `namespace`), `{ "csharp": "<source>" }` with the source of `netcsv schema --csharp`. |
| `csv_validate` | The JSON of [`netcsv validate --json`](CLI.md#validate---json): rows read and rejected, rejections, column statistics, and `valid`. |
| `csv_preview` | Parsed rows from a zero-based data row `offset` (default 0): `rows` rows (default 20, at most 100). |

Every tool takes `path`. `csv_inspect`, `csv_schema` and `csv_preview` take `delimiter` (one character or `tab`), `hasHeaders` and `encoding` to set values instead of detecting them; `csv_inspect` and `csv_schema` also take `maxRows`, the number of data lines to sample. For the same file and options, `csv_inspect`, `csv_schema` and `csv_validate` return exactly what the command prints.

### csv_validate

`csv_validate` takes the contract either inline, as `contract` (a JSON object such as the result of `csv_schema`, or a string that holds one), or as a file, as `schemaPath`; the file must lie under a root like the CSV file. `delimiter` and `encoding` replace the contract's values, as `--delimiter` and `--encoding` do for the command. A file that does not fit the contract is not an error: the result has `"valid": false`. A missing or invalid contract and a contract column that is not in the header are errors, as they are exit code 2 for the command; a value out of range for its type is a rejected row.

### csv_preview

For a file `orders.csv` with the content `Name;Amount`, `Jan;1.234,56`, `Piet;12,00`, the call `csv_preview` with `{ "path": "orders.csv", "rows": 2 }` returns:

```json
{
  "dialect": { "delimiter": ";", "quote": "\"", "escape": "\"", "comment": "#", "hasHeaders": true, "encoding": "utf-8", "decimalSeparator": ",", "groupSeparator": "." },
  "columns": ["Name", "Amount"],
  "offset": 0,
  "rowsRequested": 2,
  "rowsCapped": false,
  "rows": [
    { "line": 2, "values": ["Jan", "1.234,56"], "truncated": [] },
    { "line": 3, "values": ["Piet", "12,00"], "truncated": [] }
  ],
  "more": false
}
```

| Property | Value |
| --- | --- |
| `dialect` | The dialect the rows were read with: detected, or as given. |
| `columns` | The column names, as in `csv_inspect`. |
| `rowsCapped` | `true` when more than 100 rows were asked for; 100 are returned. |
| `rows[].line` | The line where the row starts, counting from 1. Header, empty and comment lines count, and so do line breaks inside quoted fields. |
| `rows[].values` | The fields as text. A field missing from a short row is `null`. |
| `rows[].truncated` | The indexes of the values that were longer than 200 characters and were cut to 200. |
| `more` | `true` when the file has rows after the last one returned. |

## Results

A tool result has three parts:

- A short summary written by the server, such as `2 rows from data row 0 (lines 2-3), 2 columns.` It holds counts only, never text from the file.
- The JSON result as structured content.
- The same JSON as a second text block, for clients that read only text.

Text from the file (column names, values, examples) appears only inside the JSON. A file can contain text written to manipulate an agent; the server cannot prevent that, but it never presents file text as its own words, and the tool descriptions say that values are file content.

A tool that cannot run returns an error result with one sentence, the same as the command prints on standard error: a missing file, an invalid option, or a path outside the roots.

## Limits

| Limit | Value |
| --- | --- |
| Text of one result (summary and JSON) | 32 KiB |
| Rows of one preview | 100 (default 20) |
| Characters of one previewed value | 200 |

A result that would be larger than 32 KiB is shortened, and gets an `omitted` object that says how many items were left out, such as `"omitted": { "columns": 1612 }`; the summary says the same. `csv_inspect` leaves out anomalies first, then columns. `csv_schema` leaves out columns (or, for C#, the last lines); a shortened contract is incomplete and cannot be used to validate a file. `csv_validate` leaves out rejection groups, then the columns with empty values, then column statistics; `rowsRead`, `rowsRejected` and `valid` are always complete. `csv_preview` leaves out rows, keeping at least one, then columns. To see the rest, call `csv_preview` again with a higher `offset`, or use the command.

## Which files the server reads

The server reads only files under its roots:

- `--root <folder>` adds a root; repeat it for more. Without `--root`, the root is the working directory of the server.
- A relative `path` is resolved against the first root.
- Before a file is opened, its path is made absolute, `..` is resolved, and every symbolic link and junction on the way is followed to its target. The result must be a root or lie under one; the comparison ignores case on Windows. A link inside a root that points outside it is refused.
- If the client reports roots (an MCP feature of protocol versions before 2026-07-28), the server reads only where its own roots and the client's overlap. Client roots never widen access.

A refused path gives an error that names the allowed roots:

```text
'D:\data\..\secrets\keys.csv' is outside the allowed roots: D:\data.
```

Give the root explicitly when the host does not start the server in your project folder, as Claude Desktop does.

## Configure a host

The server needs no network port and no other settings. Logging goes to standard error.

### Claude Code

```sh
claude mcp add netcsv -- netcsv mcp --root /path/to/data
```

Or, for everyone who works in a repository, in `.mcp.json` at its root:

```json
{
  "mcpServers": {
    "netcsv": { "command": "netcsv", "args": ["mcp"] }
  }
}
```

### Claude Desktop

In `claude_desktop_config.json` (Settings, Developer, Edit Config):

```json
{
  "mcpServers": {
    "netcsv": { "command": "netcsv", "args": ["mcp", "--root", "C:\\Users\\me\\Documents\\data"] }
  }
}
```

### VS Code

In `.vscode/mcp.json`:

```json
{
  "servers": {
    "netcsv": { "type": "stdio", "command": "netcsv", "args": ["mcp", "--root", "${workspaceFolder}"] }
  }
}
```

With a [local tool manifest](CLI.md#install), use `"command": "dotnet"` and put `"netcsv"` first in `args`.
