## Context

The library targets netstandard2.1 and runs in Blazor WebAssembly. The docs site is static (Net.Code.Csv.Site),
deployed to GitHub Pages by `pages.yml`. The sibling repositories `graph` (`src/Net.Code.Graph.Playground`) and
`netpdf` (`Net.Code.Pdf.Playground`) each have a playground on their docs site; this one follows them so the three look
and work alike. Inspection, schema export, error diagnostics and read reports exist; the tool holds the schema
contract and its JSON.

## Goals / Non-Goals

**Goals:** drop a file and see it as a sheet within a second for typical files (up to some megabytes); sort and filter
by typed values; show what the library detected and what does not fit; export a contract or record; share a link.
No server.

**Non-Goals:** editing data, formulas, charts, persistence, server-side processing, files beyond the browser's memory.

## Decisions

**Same pattern as the graph and netpdf playgrounds.**
- Project `Net.Code.Csv.Playground` with `Microsoft.NET.Sdk.BlazorWebAssembly`; packages
  `Microsoft.AspNetCore.Components.WebAssembly` and `Microsoft.AspNetCore.Components.Gateway` (`PrivateAssets="all"`)
  at the version the siblings use (11.0.1). `IsPackable` false, `OverrideHtmlAssetPlaceholders` true,
  `CompressionEnabled` false (GitHub Pages compresses itself and never serves .br or .gz), and
  `BlazorWebAssemblyLoadAllGlobalizationData` true, as in netpdf, because files use cultures such as nl-BE and fr-FR.
- Files: `Program.cs`, one `App.razor` with the same site header as the docs theme (jhgbrt mark, Net.Code.Csv brand,
  nav with Playground current), `CsvPlayground.cs` (the logic), `Samples.cs` (samples embedded from
  `Net.Code.Csv.Tests.Unit/SampleFiles` and the docs as `EmbeddedResource` with a `LogicalName`, so they stay the same
  as what the docs and tests use), `PlaygroundLink.cs`, and `wwwroot/` with `index.html` (`<base href="./" />`, as in
  netpdf, so it works under any path), `css/app.css` and `js/playground.js` for the few browser calls (drop zone, file
  reading, download, clipboard, scroll to row).
- No component libraries. Tests in the existing unit-test project under `Playground/` (`CsvPlaygroundTests`,
  `PlaygroundLinkTests`), against the plain classes; `InternalsVisibleTo` the test project.
- Publish as in netpdf's `tools/build-site.sh` and graph's `pages.yml`: `dotnet publish` the app, move `wwwroot` to
  `_site/playground`, then build the docs with `--keep playground`. `docs/site.json` gets a "Playground" tab with
  url `playground/` and `"optionalFolders": ["playground"]`; `Net.Code.Csv.Site` learns `optionalFolders` from the
  sibling site builders, so the link check accepts links into a folder that only exists after publishing.

**The sheet: our own markup on Blazor's `Virtualize`.** The siblings use no component libraries, and Blazor's built-in
`Virtualize` component already renders only the visible rows. The grid is a CSS grid with a sticky header row and a
sticky line-number column; filters sit in a second header row; columns resize with a drag handle in `playground.js`.
Alternatives: QuickGrid (Microsoft, MIT; adds a package and its own markup we would restyle), MudBlazor or Radzen
(large, own look), commercial grids (licences).

**Data model: raw strings once, typed values per column on demand.** The file is parsed once into a column store of
raw strings plus line numbers (`GetLineNumber()`). Typed values for sorting and filtering are converted per column
when first needed, using the column's type and the dialect culture, and cached as typed arrays; a value that does not
convert is marked, which feeds the "does not fit" filter. Overrides rebuild the store. Filtering and sorting produce an
index array that `Virtualize` pages through.

**Share links like the siblings.** `PlaygroundLink` holds `sample`, or `text` (deflated, base64url), and the
overrides (`delimiter`, `quote`, `headers`, `encoding`, `decimal`). A dropped file stays out of the address: it may be
private and large.

**Limits.** WebAssembly is single-threaded with limited memory. Default limit 50 MB or 1 000 000 rows, whichever comes
first; the rest is not loaded and the page says so. Inspection uses the library's own sample limits. Loading yields to
the UI between chunks and shows progress.

**Sharing the contract mapping.** `Net.Code.Csv.Tool` is an executable with System.CommandLine, the MCP SDK and
hosting, none of which belong in the browser. The first task decides between a small shared project for `Contract/`
and its JSON context, and linking those source files into the playground, by trying the move.

**Trimming.** The library builds typed readers with reflection and expressions. The playground uses the data reader
with a schema, not `FromFile<T>`; if trimming removes something the library needs, the library is kept as a root
assembly. Verified in the spike, together with the download size.

## Risks / Trade-offs

- [Download size, with all globalization data] → measured in the spike; netpdf accepts the same trade-off.
- [Encoding detection in the browser (code pages, Ude)] → verified in the spike with the sample files.
- [Memory on large files] → the row and size limit; typed columns only when needed.
- [Line numbers with line breaks inside quoted fields] → `GetLineNumber()` does not count those today (see the
  mcp-server design); the playground shows what the library reports.
- [Own grid instead of a component] → more CSS and JavaScript to write, but the same look as the sister playgrounds and
  no dependency to follow.

## Open Questions

None.
