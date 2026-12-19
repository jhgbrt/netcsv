## Context

The library targets netstandard2.1 and runs in Blazor WebAssembly. The docs site is static (Net.Code.Csv.Site) and
deployed to GitHub Pages by `pages.yml`. Inspection, schema export, error diagnostics and read reports already exist;
the tool (`Net.Code.Csv.Tool`) holds the schema contract and its JSON. The playground shows these to a person.

## Goals / Non-Goals

**Goals:** drop a file and see it as a sheet within a second for typical files (up to some megabytes); sort and filter
by typed values; show what the library detected and what does not fit; export a contract or record. No server.

**Non-Goals:** editing data, formulas, charts, persistence, server-side processing, files beyond the browser's memory.

## Decisions

**Blazor WebAssembly, standalone, on GitHub Pages.** Client-only keeps files private and needs no hosting. It is
published to `_site/playground/` with base href `/netcsv/playground/`; Pages serves it like the docs.
Alternatives: Blazor Server or an API (needs hosting, uploads data); a JavaScript grid with the library compiled to
WASM some other way (two stacks).

**QuickGrid with virtualization, own header filters.** `Microsoft.AspNetCore.Components.QuickGrid` is Microsoft's,
MIT-licensed and small; it has sorting, `Virtualize` and column options where our filters go. Excel-like behaviour
(frozen header, line-number column, resize, cell selection with keyboard) is added in our components and CSS.
Alternatives: MudBlazor, Radzen (free but large, their own look and theming); Syncfusion, Telerik, DevExpress
(commercial licences).

**Data model: raw strings once, typed values per column on demand.** The file is parsed once into a column store of
raw strings plus line numbers (from `GetLineNumber()`). Typed values for sorting and filtering are converted per
column when first needed, using the column's type and the dialect culture, and cached as typed arrays; a value that
does not convert is marked, which feeds the "does not fit" filter. Overrides rebuild the store. Filtering and sorting
produce an index array that the grid's `ItemsProvider` pages through.

**Limits.** WebAssembly is single-threaded with limited memory. Default limit 50 MB or 1 000 000 rows, whichever comes
first; the rest is not loaded and the page says so. Inspection uses the library's own sample limits. Long-running
loads show progress and yield to the UI between chunks.

**Logic outside components.** Loading, the column store, sort and filter, and export are plain classes tested with
xUnit; components are thin and tested with bUnit. The contract mapping is shared with the tool by moving
`Contract/` and its JSON context into a small library (`Net.Code.Csv.Contract`, net10.0, no System.CommandLine), or by
linking the source files; the first task decides by trying the move.

**Trimming.** The library builds typed readers with reflection and expressions. The playground uses the data reader
with a schema, not `FromFile<T>`; trimming is enabled with the library marked as a root assembly if needed. Verified in
the first task.

## Risks / Trade-offs

- [Download size of the WASM app] → trimming, Brotli; a loading screen. Measured in the spike.
- [Encoding detection in the browser (code pages, Ude)] → verified in the spike with the sample files.
- [Memory on large files] → the row and size limit; typed columns only when needed.
- [Line numbers with line breaks inside quoted fields] → `GetLineNumber()` does not count those today (see
  mcp-server design); the playground shows what the library reports, and the scenario documents it.

## Open Questions

None.
