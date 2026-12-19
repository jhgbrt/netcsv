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
- **Share links**: the address holds the sample or pasted text and the dialect overrides, as in the graph and netpdf
  playgrounds. A dropped file is never put in a link.

Non-goals: editing cells; formulas; charts; files on a server or in the cloud; saving sessions.

## Capabilities

### New Capabilities
- `csv-playground`: the browser app — opening input, inspection with overrides, the sheet with sorting and filters,
  problems, cell details and exports.

### Modified Capabilities

## Impact

- New project `Net.Code.Csv.Playground` (Blazor WebAssembly, net10.0), built like the playgrounds of the sibling
  repositories `graph` and `netpdf`: `Microsoft.AspNetCore.Components.WebAssembly` and `.WebAssembly.DevServer` 10.0.16
  (MIT; the siblings' 11.0.1 packages and `.Gateway` need net11.0), no component libraries; tests in
  `Net.Code.Csv.Tests.Unit/Playground/`.
- Reuses the library's public API and the tool's contract mapping (`SchemaContractMapping`), which moves with the
  contract into a small shared library, `Net.Code.Csv.Contract`, so that it is usable without System.CommandLine, the
  MCP SDK and hosting. The tool's behaviour and output do not change; its package carries the new assembly.
- `.github/workflows/pages.yml` publishes the app into `_site/playground/` and builds the docs with
  `--keep playground`; `docs/site.json` gets a Playground tab and `"optionalFolders": ["playground"]`, which
  `Net.Code.Csv.Site` already supports (ported with the site from the sibling site builders), so links into the
  playground are checked.
- Docs: a short page on the playground, linked from the overview.
