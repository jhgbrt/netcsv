## 1. Baseline

- [ ] 1.1 Run `dotnet run --project CsvTest -c Release` and save the `CsvReaderBenchmark` table

## 2. Skipping

- [ ] 2.1 Add `InvalidRowAction` and the `CsvBehaviour.InvalidRowAction` init property; test that `Default`, `Strict()`
      and `Forgiving()` keep `Throw`
- [ ] 2.2 Skip malformed lines inside the state machine (at today's throw sites), reporting them through a rejection
      callback; tests `SkipInvalidRowsTests` for missing field and malformed quote, including that reading continues
      with the next line
- [ ] 2.2a Add golden entries for `Skip`; confirm existing entries unchanged
- [ ] 2.3 Skip rows with conversion errors in typed reading and, with a schema, eagerly in `Read()`; tests
      `SkipInvalidRowsTests.OneBadValue_IsSkipped` and `DefaultStillThrows`

## 3. Report

- [ ] 3.1 `CsvReadReport`, `CsvRejection`, `CsvColumnStatistics`; row observer hook in the reader; tests
      `ReadReportTests` for counts, early dispose, grouping (first five lines) and statistics
- [ ] 3.2 Report overloads on `ReadCsv`; tests for file, stream and string, typed and `IDataReader`
- [ ] 3.3 `ToString()`; snapshot test for the spec's report scenario and a determinism test

## 4. Measure

- [ ] 4.1 Re-run the benchmark, compare with 1.1 and record the delta in the PR description
- [ ] 4.2 Confirm `ParserV2RegressionTests` pass unchanged

## 5. Docs and release

- [ ] 5.1 Add `docs/REPORTS.md` (runnable examples), list it in `docs/site.json`, link it from `docs/ERRORS.md`
- [ ] 5.2 Update RELEASE_NOTES.md and README
- [ ] 5.3 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
