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
has had no upstream activity since mid-2024. Decided by the maintainer when this change was reviewed.

**The JSON contract lives in the tool, not the library.** Reading JSON on netstandard2.1 would add a package to every
library user. The contract maps one-to-one onto `CsvDialect` and `CsvSchemaBuilder` calls, so the tool converts it
with a few lines; the mapping is tested both ways (contract → schema → contract).

**Contract names types by name (`Int32`, `Decimal`, `DateTime`, ...), not CLR type names.** The list is closed (the
inspection lattice plus the remaining `CsvSchemaBuilder.AddX` types), so the contract stays readable and an unknown
name fails loudly.

**Exit codes 0 / 1 / 2.** 0: ran and found nothing wrong; 1: ran and found rejected rows (validate only); 2: could not
run. This lets `netcsv validate` gate a pipeline step.

**Text output by default, `--json` for machines.** The text form is the same `ToString()` the library produces, so
the CLI adds no second wording to keep in step. The JSON form serialises the result types with System.Text.Json source
generation (trimming-safe, no reflection).

**No effect on reading.** The tool calls the library's public API only: no change to the hot path, streaming or the
golden file. `validate` streams the file; it never holds more than the current row.

## Risks / Trade-offs

- [A second package to version and publish] → same version number as the library, packed by the same workflow job.
- [Option names and exit codes drift between `netcsv` and `graph`] → follow the same conventions (`--json`,
  exit codes 0/1/2) in both.
- [Contract drift from the C# record] → both come from the same inspection; `validate` checks the data against the
  contract, and teams that use the record can generate it from the contract with `schema --csharp` (future option,
  not in this change).
