## Why

To understand a CSV file today, a person runs `netcsv inspect` or writes code. A browser page where you drop a file and
see it as a sheet — detected dialect, typed columns, sort and filter, the rows that do not fit — shows what the library
concludes and lets you check it against the data at a glance. It is also the quickest demonstration of the library for
someone reading the docs, and a tool to produce a schema contract or C# record without installing anything.

## What Changes

- A **playground**: a Blazor WebAssembly app, `Net.Code.Csv.Playground`, published with the docs site at
  `https://jhgbrt.github.io/netcsv/playground/`. It runs entirely in the browser: the file never leaves the machine.
- **Open a file** by drag and drop, a file picker, pasting text, or one of the sample files.
- **Inspect**: the detected dialect (delimiter, quote, headers, encoding, decimal and group separators) with
  confidences, each editable; changing one reads the file again.
- **Sheet**: an Excel-like grid with a frozen header row, line numbers, a type badge per column, virtual scrolling,
  sorting by typed value, resizable columns and a filter per column suited to its type (text, number or date range,
  boolean, empty, does not fit its type).
- **Problems**: anomalies and the read report (rejected rows with reason and hint); selecting one scrolls to its line.
- **Cell details**: raw text, converted value, and the conversion error if any.
- **Export**: the schema contract (`netcsv-schema` JSON, the same as `netcsv schema`), a C# record, and the filtered
  rows as CSV.

Non-goals: editing cells; formulas; charts; files on a server or in the cloud; saving sessions.

## Capabilities

### New Capabilities
- `csv-playground`: the browser app — opening input, inspection with overrides, the sheet with sorting and filters,
  problems, cell details and exports.

### Modified Capabilities

## Impact

- New projects `Net.Code.Csv.Playground` (Blazor WebAssembly, net10.0) and `Net.Code.Csv.Playground.Tests` (xUnit and
  bUnit), in `Net.Code.Csv.slnx`.
- Dependency: `Microsoft.AspNetCore.Components.QuickGrid` (Microsoft, MIT). No commercial components.
- Reuses the library's public API and the tool's contract mapping (`SchemaContractMapping`), which moves to a place
  both can reference without the playground depending on System.CommandLine or the MCP SDK.
- `.github/workflows/pages.yml` publishes the app into `_site/playground/`; the docs site links to it.
- Docs: a short page on the playground, linked from the overview.
