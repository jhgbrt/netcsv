## 1. Baseline

- [ ] 1.1 Run `dotnet run --project CsvTest -c Release` and save the `CsvReaderBenchmark` table

## 2. Skipping

- [x] 2.1 Add `InvalidRowAction` and the `CsvBehaviour.InvalidRowAction` init property; test that `Default`, `Strict()`
      and `Forgiving()` keep `Throw`
- [x] 2.2 Skip malformed lines inside the state machine (at today's throw sites), reporting them through a rejection
      callback; tests `SkipInvalidRowsTests` for missing field and malformed quote, including that reading continues
      with the next line
- [x] 2.2a Add golden entries for `Skip`; confirm existing entries unchanged (`skip:<seed>` entries, recorded from the
      implementation and checked against the `Throw` run of the same input; see design.md)
- [x] 2.3 Skip rows with conversion errors in typed reading and, with a schema, eagerly in `Read()`; tests
      `SkipInvalidRowsTests.OneBadValue_IsSkipped` and `DefaultStillThrows`

## 3. Report

- [x] 3.1 `CsvReadReport`, `CsvRejection`, `CsvColumnStatistics`; row observer hook in the reader; tests
      `ReadReportTests` for counts, early dispose, grouping (first five lines) and statistics
- [x] 3.2 Report overloads on `ReadCsv`; tests for file, stream and string, typed and `IDataReader`
- [x] 3.3 `ToString()`; snapshot test for the spec's report scenario and a determinism test

## 4. Measure

- [ ] 4.1 Re-run the benchmark, compare with 1.1 and record the delta in the PR description
- [x] 4.2 Confirm `ParserV2RegressionTests` pass unchanged

## 5. Docs and release

- [x] 5.1 Add `docs/REPORTS.md` (runnable examples), list it in `docs/site.json`, link it from `docs/ERRORS.md`
- [x] 5.2 Update RELEASE_NOTES.md and README
- [x] 5.3 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
