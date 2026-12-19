## 1. Baseline

- [x] 1.1 Run `dotnet run --project CsvTest -c Release` and save the `CsvReaderBenchmark` table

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

- [x] 4.1 Re-run the benchmark, compare with 1.1 and record the delta in the PR description
- [x] 4.2 Confirm `ParserV2RegressionTests` pass unchanged

## 5. Docs and release

- [x] 5.1 Add `docs/REPORTS.md` (runnable examples), list it in `docs/site.json`, link it from `docs/ERRORS.md`
- [x] 5.2 Update RELEASE_NOTES.md and README
- [x] 5.3 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`

## Benchmark result (CsvReaderBenchmark, NetCodeCsvV2, 10 000 rows)

Paired runs, one method at a time, base 5e055fa and head 7d97c51 back to back, CsvHelper and Sep as controls:

| Benchmark | Base | Head | Allocated base → head |
|---|---|---|---|
| IDataReader (no schema) | 3.556 ms ±0.031 | 3.587 ms ±0.039 | 214.40 → 214.45 KB |
| Typed records (schema) | 7.225 ms ±0.093 | 6.973 ms ±0.038 | 3.91 → 3.91 MB |

The controls moved by the same few percent between runs (CsvHelper 6.554 → 6.559 ms and 14.77 → 14.05 ms), so
neither difference is the change. Allocations grow by about 50 bytes per read (new fields in the data reader and
the parser), independent of the row count; the requirement was corrected to allow such a fixed cost.

Full runs of all nine cases first suggested a 25–40% slowdown in both orders. Those runs had five to ten times the
error margin (the machine was short of memory), and putting the three original `throw` statements back in the scan
loop changed nothing (3.474 ms against 3.587 ms, controls 2–4% apart in the same direction), so the paired runs
above are the result.
