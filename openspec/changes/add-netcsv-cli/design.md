## Context

After the three library changes, inspection, schema export and the read report exist as APIs. The library targets
netstandard2.1 and has no JSON dependency. The sibling `graph` repository ships a .NET tool (`Net.Code.Graph.Tool`)
built on Cocona 2.2.0, whose last upstream commit is from June 2024; it is moving to System.CommandLine as well.

## Goals / Non-Goals

**Goals:** one command per capability; output that fits in an agent's context; stable exit codes a script can branch
on; a schema contract that can live next to the data in version control.

**Non-Goals:** a general CSV toolkit (convert, query, sort, edit); an interactive mode.

## Decisions

**A separate tool project on net10.0.** A tool needs a runnable TFM, and System.Text.Json and the argument parser must not become
library dependencies. The project references the library by project reference and is packed as its own package.

**System.CommandLine for argument parsing.** It is maintained by Microsoft and stable since .NET 10, and the `graph`
tool is moving to it too, so both tools share one parser and its conventions. Alternative: Cocona; rejected because it
has had no upstream activity since mid-2024. Decided by the maintainer when this change was reviewed. Version 3.0.1,
pinned: `RootCommand`/`Command`/`Option<T>`/`Argument<T>`, `Command.SetAction(Func<ParseResult, int>)`,
`Command.Parse(string[])` and `ParseResult.Invoke(InvocationConfiguration)` with `Output` and `Error` writers, so tests
run the command line in-process with captured output.

**Command logic independent of the parser.** Each command is a plain class in `Commands/` (`InspectCommand`,
`SchemaCommand`) that takes a request record and returns a result object with its text and JSON forms; the schema
contract lives in `Contract/`. Only `Cli/` references System.CommandLine: it maps parsed options onto the request
records, writes the result and sets the exit code. The MCP server (`add-mcp-server`) calls the same classes, so its
results equal the CLI's by construction. Failures that mean "could not run" are thrown as one exception type
(`NetcsvException`) with a one-sentence message; I/O exceptions are turned into it with the path in the message.

**Parse errors exit with 2 and keep standard output empty.** System.CommandLine's default parse-error action prints
help to standard output and returns 1, which would clash with `validate`'s "rows rejected". The CLI checks
`ParseResult.Errors` before invoking and writes the errors on one line to standard error instead; `--help` and
`--version` keep exit code 0. The default exception handler is off: any exception becomes exit code 2 with one line.
Output is built in full before anything is written, and `schema --out` writes the file only on success.

**The JSON contract lives in the tool, not the library.** Reading JSON on netstandard2.1 would add a package to every
library user. The contract maps one-to-one onto `CsvDialect` and `CsvSchemaBuilder` calls, so the tool converts it
with a few lines; the mapping is tested both ways (contract → schema → contract).

**Contract names types by name (`Int32`, `Decimal`, `DateTime`, ...), not CLR type names.** The list is closed (the
inspection lattice plus the remaining `CsvSchemaBuilder.AddX` types), so the contract stays readable and an unknown
name fails loudly. Names are matched exactly (`int32` is refused). A format is allowed only on Boolean (`yes|no`),
DateTime, DateTimeOffset and TimeSpan.

**Strict reading, with defaults for the dialect.** The version is checked first, on the raw JSON, so a version 2
contract is reported as an unsupported version and not as a list of unknown properties. Unknown properties are
refused (a misspelt `nullabel` would otherwise be ignored silently); `dialect` and `columns` are required; a dialect
property that is left out takes the `CsvDialect` default. The contract keeps only the decimal and group separators of
the culture, not the inspection culture's date pattern: date columns carry their own format, and a test reads files
with decimal commas and `dd/MM/yyyy`, `dd.MM.yyyy` and month-first dates both ways (inspection dialect and schema,
contract dialect and schema) and compares the values.

**JSON settings.** camelCase, indented with `\n` line breaks, null values written (a stable shape), and only the
characters JSON requires escaped (`JavaScriptEncoder.UnsafeRelaxedJsonEscaping`), so non-ASCII column names and the
quote character stay readable. Confidences and anomaly kinds are written as fixed lowercase words (`high`, `given`,
`typeMismatch`), not as enum names, so renaming an enum member cannot change the output. The dialect in
`inspect --json` has the same shape as the contract's dialect. Standard output is switched to UTF-8 when it is
redirected.

**`schema` has no `--json`.** Its default output is the JSON contract; `--csharp` switches to C#. Accepting `--json`
as a no-op would suggest a second format; it is a usage error (exit code 2).

**One version number.** `Version.props` holds the version; the library and the tool import it, and a test checks
that both assemblies carry it. The tool's informational version has no commit suffix, so `netcsv --version` prints
the package version.

**Exit codes 0 / 1 / 2.** 0: ran and found nothing wrong; 1: ran and found that the file does not fit its contract
(validate only: rows rejected, or empty values in a column that is not nullable); 2: could not
run. This lets `netcsv validate` gate a pipeline step.

**Text output by default, `--json` for machines.** The text form is the same `ToString()` the library produces, so
the CLI adds no second wording to keep in step; `validate` adds only its section on empty values (see below). The JSON form serialises the result types with System.Text.Json source
generation (trimming-safe, no reflection).

**No effect on reading.** The tool calls the library's public API only: no change to the hot path, streaming or the
golden file. `validate` streams the file: memory holds the current row, the column statistics and the rejection groups
(at most three per column, five line numbers each), however long the file is.

**`validate` reads as a consumer would, and checks what the reader does not.** `ValidateCommand` takes a request
(`ValidateRequest`: the file, a contract path or an in-memory contract for the MCP server, and the `--delimiter` and
`--encoding` overrides) and reads with `CsvBehaviour.Default` plus `InvalidRowAction.Skip` and a `CsvReadReport`. Three
gaps of the reader are closed in the tool, without a library change:
- The reader matches schema columns to the header by name but falls back to the column position for a name it does not
  find, which would read the wrong field silently. `validate` reads the header line first and refuses (exit 2) a
  contract column that is not in it. Reordered and extra columns are allowed; they are read correctly by name.
- An empty field is read as null whatever the column's `nullable`. `validate` counts empty values in columns that are
  not nullable from the report's column statistics, lists them per column (no line numbers: the report keeps none for
  rows it accepts) and exits with 1. Rejecting those rows would need a library change.
- `OverflowException` is not a conversion error, so `Skip` does not skip it (`add-read-report`) and the read stops.
  `validate` exits with 2 and names the column (found by converting the row's fields again) and the data row. The line
  number is internal to the reader. A later library change can turn overflow into a rejection; then `validate` reports
  it like any other conversion error.

The text output is the report's `ToString()`, plus a section for the empty values when there are any. The JSON output
(`ValidationJson`) writes reasons as fixed words (`missingField`, `malformedQuote`, `conversion`), types by contract
name, minimum and maximum as invariant strings (the source generator cannot serialise `object`), and cuts a rejected
value at 100 characters. It holds no path or time, so the MCP tool `csv_validate` returns the same JSON.

## Risks / Trade-offs

- [A second package to version and publish] → same version number as the library (`Version.props`), packed by the
  same workflow job. Until trusted publishing is configured for `Net.Code.Csv.Tool` (task 4.2), the push of the tool
  can fail after the library was pushed.
- [Option names and exit codes drift between `netcsv` and `graph`] → follow the same conventions (`--json`,
  exit codes 0/1/2) in both.
- [Contract drift from the C# record] → both come from the same inspection; `validate` checks the data against the
  contract, and teams that use the record can generate it from the contract with `schema --csharp` (future option,
  not in this change).
