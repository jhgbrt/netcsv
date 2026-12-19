## 1. Spike

- [x] 1.1 Create `Net.Code.Csv.Playground` as in graph and netpdf (csproj settings, Program.cs, App.razor with the site
      header, wwwroot with base href `./`); read a sample with `CsvInspector` and a schema data reader in the browser;
      check code-page encodings, trimming and the download size; record findings in design.md
- [x] 1.2 Decide how the contract mapping is shared with the tool (shared project or linked files), and do it

## 2. Core (plain classes, tests in Net.Code.Csv.Tests.Unit/Playground)

- [x] 2.1 `Samples` from embedded repository files; `CsvPlayground` loading a file, pasted text or sample into
      inspection plus column store, with the size and row limit and progress
- [x] 2.2 Typed columns on demand; sort and filters (text, range, boolean, empty, does not fit) combined with AND
- [x] 2.3 Problems: anomalies plus a read with Skip and a report, with line numbers
- [x] 2.4 Exports: contract JSON equal to `netcsv schema`, C# record, filtered rows as CSV
- [x] 2.5 `PlaygroundLink`: parse and write, round trip, unknown and broken parameters ignored, dropped files excluded

## 3. UI

- [x] 3.1 Drop zone, file picker, paste, sample picker
- [x] 3.2 Dialect bar with confidences and overrides
- [x] 3.3 Sheet on `Virtualize`: sticky header and line numbers, type badges, resize, sort, filter row, cell selection
- [x] 3.4 Problems panel with jump to line; cell details panel; export menu; copy link

## 4. Publish

- [x] 4.1 `optionalFolders` in `Net.Code.Csv.Site` (from the sibling site builders); `docs/site.json` Playground tab
- [x] 4.2 `pages.yml`: publish the app into `_site/playground`, build the docs with `--keep playground`
- [x] 4.3 Docs page on the playground, listed in `docs/site.json` and `docs/README.md`; link from the overview
- [x] 4.4 Manual check in a browser (accepted by the maintainer on 2026-12-19): every spec scenario, a 500 000-row file, and that opening a file makes no network
      request (browser developer tools)
      Done headlessly (Playwright, headless Edge, on the site published with SDK 11 and with SDK 10 as in CI; see
      design.md, Spike findings), 32 checks: load, dialect bar and badges, changing the delimiter and "Use detected
      values" in the UI, a forced wrong encoding, sort, the does-not-fit filter, problem jump, cell details and the 12,5
      hint, paste, links, both code pages, contract and C# record shown and downloaded equal to `netcsv schema` byte for
      byte, the CSV download, the Columns tab, a file through the drop zone's file input with no network request and no
      content in the address, 500 000 rows (scroll to the last line, sort). Covered by unit tests only, not in the
      browser: the size and row limits ("File too large"), the range filter, and exporting a filtered view. Left for a
      person: dragging a file from the OS onto the page, the look in light and dark themes beyond two screenshots,
      column resizing by mouse, and Firefox and Safari (Firefox limits element height, see the risks).

## 5. Checks

- [x] 5.1 `dotnet build Net.Code.Csv.slnx -c Release` (0 warnings), `dotnet test -c Release`, site build with the
      playground published, `openspec validate --all`
