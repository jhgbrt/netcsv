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
- Project `Net.Code.Csv.Playground` (net10.0) with `Microsoft.NET.Sdk.BlazorWebAssembly`; packages
  `Microsoft.AspNetCore.Components.WebAssembly` 10.0.16 and `Microsoft.AspNetCore.Components.WebAssembly.DevServer`
  10.0.16 (`PrivateAssets="all"`). The siblings use `.WebAssembly` and `.Gateway` 11.0.1, but those target net11.0
  only, and `.Gateway` exists only from .NET 11 (`.DevServer` is its .NET 10 form); this repository, its CI and the unit
  tests that reference the playground stay on .NET 10. Moving to 11.0.x is a version bump of both packages, the target
  framework and the SDK in the workflows. `IsPackable` false, `OverrideHtmlAssetPlaceholders` true,
  `CompressionEnabled` false (GitHub Pages compresses itself and never serves .br or .gz), and
  `BlazorWebAssemblyLoadAllGlobalizationData` true, as in netpdf, because files use cultures such as nl-BE and fr-FR.
- Files: `Program.cs`, one `App.razor` with the same site header as the docs theme (jhgbrt mark, Net.Code.Csv brand,
  nav with Playground current, theme toggle) and the site's stylesheet `../assets/site.css`, as in netpdf;
  `CsvPlayground.cs` (the logic) with `ColumnStore`, `TypedColumn`, `SheetQuery` (filters and sort order),
  `PlaygroundInput`, `DialectOverrides` and `PlaygroundText`; `Samples.cs`; `PlaygroundLink.cs`; `Badge.razor`; and
  `wwwroot/` with `index.html` (`<base href="./" />`, as in netpdf, so it works under any path), `css/app.css` and
  `js/playground.js` for the few browser calls (drop zone, column resize, download, clipboard, scroll to row, address,
  theme). Files are read with Blazor's `InputFile`, in the toolbar and in a page-wide drop zone that `playground.js`
  shows while files are dragged over the page, so no JavaScript touches file content.
- Samples, embedded as bytes with a `LogicalName` (`samples/<name>.csv`): the repository's own files where they exist,
  so they stay the same as what the tests and the benchmark read (`CsvTest/test.csv` as `semicolon`,
  `Net.Code.Csv.Tests.Unit/SampleFiles/ansi.txt` and `1253.txt` as `windows-1252` and `windows-1253`), and the
  playground's own `Samples/orders.csv` (semicolons, decimal commas, day-first dates, a quoted line break, and rows that
  do not fit), because the docs have no CSV file with problems in it. They are not normalised to one line ending: they
  reach the library as a dropped file would.
- No component libraries. Tests in the existing unit-test project under `Playground/` (`CsvPlaygroundTests`,
  `PlaygroundLinkTests`, `SamplesTests`), against the plain classes; `InternalsVisibleTo` the test project, which also
  references the tool so that the contract export is compared with the output of `netcsv schema` itself.
- Publish as in netpdf's `tools/build-site.sh` and graph's `pages.yml`: `dotnet publish` the app, copy `wwwroot` to
  `_site/playground`, then build the docs with `--keep playground`. `docs/site.json` gets a "Playground" tab with
  url `playground/` and `"optionalFolders": ["playground"]`. `Net.Code.Csv.Site` already had `optionalFolders` and
  `--keep` (ported from the sibling site builders with the site), so it needed no change. Links from Markdown to the
  playground use the site address (`https://jhgbrt.github.io/netcsv/playground/`), which the builder turns into a
  relative link and the link check accepts while the folder is missing.

**The sheet: our own markup on Blazor's `Virtualize`.** The siblings use no component libraries, and Blazor's built-in
`Virtualize` component already renders only the visible rows. The grid is a CSS grid with a sticky header row and a
sticky line-number column; filters sit in a second header row; columns resize with a drag handle in `playground.js`.
Rows are 28 px high and cells do not wrap, as `Virtualize` needs a fixed item size. Sorting and filtering scroll the
sheet back to the top. Alternatives: QuickGrid (Microsoft, MIT; adds a package and its own markup we would restyle),
MudBlazor or Radzen (large, own look), commercial grids (licences).

**Reading: the contract's dialect and schema, the library's public API.**
- Inspection runs on the bytes (`CsvInspector.InspectStream` over a `MemoryStream`), for samples, files and pasted
  text alike (pasted text as UTF-8), so the encoding is detected the way `netcsv` detects it for a file and the
  contract export can be byte-for-byte the CLI's.
- The detected inspection (no options) gives the "detected" values of the dialect bar. Overrides that equal them are
  dropped, so links hold only real changes. The delimiter, header and encoding overrides go into `InspectOptions` (as
  the CLI's `--delimiter`, `--has-headers` and `--encoding` do), so the column types are inferred again with them.
  The inspector has no quote or decimal option, so those two are applied to the contract
  (`SchemaContractMapping.FromInspection`): the quote (and escape) character, or none; the decimal separator, with the
  group separator set to the other one of `.` and `,` (the contract rejects equal separators). The dialect and schema
  the playground reads with are then `SchemaContractMapping.ToDialect` and `ToSchema` of that contract: exactly what
  `netcsv validate --schema` would read the file with.

**Data model: raw text once, typed values per column on demand.**
- The rows are read once without a schema, so every field is text and a row with a value that does not fit its type
  is loaded too, with `MissingFieldAction.ReplaceByEmpty` (a short row is filled up with empty fields) and
  `InvalidRowAction.Skip` (a line that does not parse is left out; it is listed in the problems). They go into a column
  store: one character buffer and one array of end offsets per column, and the line number of each row
  (`GetLineNumber()`), instead of one string per cell. 500 000 rows of four columns (17 MB of CSV) take 52 MB in the
  store on .NET (unit test).
- Typed values for sorting and filtering are converted per column when first needed, with the schema column's own
  converter (`CsvColumn.FromSpan`, public), so the playground and the reader agree on what fits, including the format,
  the culture and the group separator check. They are cached as a typed array (`TypedColumn<T>`) with a state per cell:
  empty, value, does not fit. Sorting is by value, then the values that do not fit, then the empty cells, stable.
- Overrides rebuild everything. Filtering and sorting produce an index array that `Virtualize` pages through.

**Problems.** After the sheet is shown, the input is read again as far as the loaded rows, with the schema,
`InvalidRowAction.Skip` and a `CsvReadReport`. The list holds the inspection's anomalies and, per rejection group (reason
and column), the lines the report keeps (the first five) with the raw value and hint of the first, and how many more
rows the group has. The "does not fit" filter shows all of them. Selecting a problem finds the row by line number
(binary search; a line that did not parse goes to the next row), clears the filters if they hide it, scrolls to it and
marks the cell.

**Cell details.** The value comes from the column's converter. For a value that does not convert, the error and hint
come from reading that one value with the column's schema (`ReadCsv.FromString` with the dialect, no header, no
comments), so the hint is the library's own (`CsvConversionException.Hint`). The error line is composed from the
exception's properties (value, target type, format, decimal separator) instead of using its message, which names line 1
of that one-value read, or the inner exception's, which in a published WebAssembly app is a resource key
(`UseSystemResourceKeys` is on by default) such as `Format_InvalidStringWithValue`.

**Exports.** The contract is `SchemaContractMapping.ToJson` plus a line break, as `netcsv schema` writes it (tested
byte for byte against `NetcsvCommandLine` for three samples); the C# record is `CsvInspection.ToCSharp` with a type
name from the file name (`orders.csv` gives `Orders`; pasted text `Row`). The filtered rows are written by the
playground: `WriteCsv` writes the properties of a type `T`, and the sheet's columns are not a type. The rule is the
same as `WriteCsv`'s: a field is quoted when it holds the delimiter, the quote or a line break, and quotes in it are
escaped with the escape character; lines end with CR LF; the header is written when the input has one.

**Share links like the siblings.** `PlaygroundLink` holds `sample`, or `text` (deflated, base64url), and the
overrides (`delimiter` as a character or `tab`, `quote` as a character or `none`, `headers`, `encoding`, `decimal`).
A dropped file stays out of the address: it may be private and large. Its link holds the overrides only; the page says
so when the link is copied, and opening such a link waits for a file and applies them to it. The address is kept in
step with every load (`history.replaceState`).

**Limits.** WebAssembly is single-threaded with limited memory. Default limit 50 MB or 1 000 000 rows, whichever comes
first; the rest is not loaded and the page says so. The browser reads at most 50 MB of a file; the playground cuts the
bytes after the last line feed, so the last row is a whole line (a quoted field with a line break across the cut ends
as a row that does not parse). Inspection uses the library's own sample limits. Loading and the problems read yield to
the UI every 25 000 rows and show progress.

**Sharing the contract mapping: a small shared library.** `Net.Code.Csv.Tool` is an executable with
System.CommandLine, the MCP SDK and hosting, none of which belong in the browser. The move was small, so
`Net.Code.Csv.Contract` (net10.0, not packable) now holds `Contract/` (`SchemaContract`, `ContractTypes`,
`SchemaContractMapping`), the three helpers the mapping needs (`NetcsvException`, `Encodings`, and `InputFile`,
internal and visible to the tool) and `ContractJson`, a source-generated JSON context for the contract with the
netcsv settings. The files moved unchanged, in their namespaces (`Net.Code.Csv.Tool.*`), so the tool's code and tests
did not change; the tool's own JSON context (`NetcsvJson`) keeps the inspection, preview and validation outputs and
takes its settings from `ContractJson.CreateOptions()`. The tool references the library and its package carries
`Net.Code.Csv.Contract.dll`. Linking the source files, as graph does for its catalogue, would have worked too, but
would compile the mapping twice.

**Trimming.** The playground uses the data reader with a schema, not `FromFile<T>`. Publishing trims with the Blazor
default `TrimMode=partial`: only assemblies marked trimmable are trimmed, so `Net.Code.Csv` (not marked) is kept whole
and needs no root. The publish gives no trimming warnings.

## Spike findings

Measured with `dotnet publish -c Release` (SDK 11.0.101, net10.0, packages 10.0.16), and in headless Microsoft Edge
(Playwright) on the published site:

- **Download size:** 59 files, 10.5 MiB (11 056 342 bytes) uncompressed, 4.2 MiB (4 410 059 bytes) with gzip -9, about
  what GitHub Pages sends. The largest: `dotnet.native.wasm` 3.0 MB (1.2 MB gzip), `System.Private.CoreLib` 2.0 MB
  (0.76 MB), `icudt.dat` 1.5 MB (0.46 MB; all globalization data), `System.Text.Encoding.CodePages` 0.70 MB (0.51 MB),
  `System.Text.Json` 0.38 MB, `System.Linq.Expressions` 0.36 MB, `System.Data.Common` 0.28 MB, `Net.Code.Csv` 0.21 MB.
- **With SDK 10** (as in CI): the publish gives no warnings, 59 files, 10.2 MiB (10 718 149 bytes), and passes the
  same browser checks.
- **Trimming:** no warnings; see Trimming. The exports were checked in the published (trimmed) app: the contract and
  C# record it shows and downloads for the orders sample equal the output of `netcsv schema` byte for byte.
- **Encodings:** code pages work in WebAssembly once `CodePagesEncodingProvider` is registered (`Encodings`
  does it before the first inspection): the `windows-1252` sample is detected as windows-1252 and shows `ä û` and
  `België`, the `windows-1253` sample is detected as windows-1253 and shows Greek text. Verified in the browser.
- **Speed in the browser:** the page shows the orders sample about 1.5 s after navigation on a local server. A file
  of 500 000 rows (17 MB) loads in about 5.5 s, the problems read takes about 5 s more, and a sort by a Decimal column
  about 1.4 s. The JavaScript heap stays at about 80 MB (the .NET heap lives in WebAssembly memory and is not in that
  number).

## Risks / Trade-offs

- [Download size, with all globalization data] → 4.2 MiB compressed; netpdf accepts the same trade-off.
- [Encoding detection in the browser (code pages, Ude)] → verified with the sample files.
- [Memory on large files] → the row and size limit; the column store; typed columns only when needed.
- [Line numbers with line breaks inside quoted fields] → the playground shows what the library reports; since
  `count-quoted-line-breaks`, `GetLineNumber()` counts those, so it is the physical line where the row starts.
- [Own grid instead of a component] → more CSS and JavaScript to write, but the same look as the sister playgrounds and
  no dependency to follow.
- [Very tall sheets] → `Virtualize` gives the sheet its full height: 28 px × 1 000 000 rows is 28 million pixels.
  Chromium allows about 33 million; Firefox caps element heights at about 17.9 million pixels, so in Firefox rows past
  about 640 000 may not be reachable by scrolling. Not verified in Firefox.
- [Sorting and filtering very large files block the page for a second or two] → a status line says so; no worker.

## Open Questions

None.
