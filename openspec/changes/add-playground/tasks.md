## 1. Spike

- [ ] 1.1 Blazor WebAssembly project referencing the library; read a sample with `CsvInspector` and a schema data reader
      in the browser; check code-page encodings, trimming and the download size; record findings in design.md
- [ ] 1.2 Decide how the contract mapping is shared with the tool (shared project or linked files), and do it

## 2. Core (plain classes, xUnit)

- [ ] 2.1 Loader: file, pasted text or sample to inspection plus column store, with the size and row limit and progress
- [ ] 2.2 Typed columns on demand; sort and filters (text, range, boolean, empty, does not fit) combined with AND
- [ ] 2.3 Problems: anomalies plus a read with Skip and a report, with line numbers
- [ ] 2.4 Exports: contract JSON equal to `netcsv schema`, C# record, filtered rows as CSV

## 3. UI (bUnit)

- [ ] 3.1 Drop zone, file picker, paste, sample files
- [ ] 3.2 Dialect bar with confidences and overrides
- [ ] 3.3 Sheet: QuickGrid with virtualization, frozen header, line numbers, type badges, resize, sort, header filters,
      cell selection
- [ ] 3.4 Problems panel with jump to line; cell details panel; export menu

## 4. Publish

- [ ] 4.1 `pages.yml` publishes the app to `_site/playground/`; base href; link from the docs overview
- [ ] 4.2 Docs page on the playground, listed in `docs/site.json` and `docs/README.md`
- [ ] 4.3 Manual check in a browser: every spec scenario, a 500 000-row file, and that opening a file makes no network
      request (browser developer tools)

## 5. Checks

- [ ] 5.1 `dotnet build Net.Code.Csv.slnx -c Release` (0 warnings), `dotnet test -c Release`, site build,
      `openspec validate --all`
