## 1. Tests first

- [x] 1.1 `ConvertOnceTests` with a schema column whose converter counts its calls: report, Skip, default path,
      statistics still right, `AsEnumerable(Type)`, row after a skipped row, a field that does not convert under Throw,
      an empty field, a text column read as a number, several result sets; the count tests fail before the fix
      (21 instead of 3 calls with a report, 6 instead of 3 for `AsEnumerable(Type)`)

## 2. Keep the converted values

- [x] 2.1 `CsvDataReader`: `_rowValues`, `NotConverted`, `KeepConvertedValues`; the kept value in `GetValue`, and
      `TryGetConverted<T>` in `GetValueCore<T>`, `GetSchemaRaw<T>`, `GetSchemaNullableRaw<T>`
- [x] 2.2 `ReaderRowCheck`: hand the array to the reader per result set, fill it with the sentinel at the start of each
      row (and on a rejected row), convert with `GetValue`
- [x] 2.3 Existing read-report and skip tests unchanged (`ReadReportTests`, `SkipInvalidRowsTests`)

## 3. Docs and release

- [x] 3.1 docs/REPORTS.md (cost), RELEASE_NOTES.md (7.0.0, read reports)
- [x] 3.2 `dotnet build Net.Code.Csv.slnx -c Release`, `dotnet test -c Release`, site build, `openspec validate --all`
- [x] 3.3 Benchmark (`CsvReaderBenchmark`) before and after, run by the coordinator: see below

## Benchmark result (CsvReaderBenchmark, NetCodeCsvV2, 10 000 rows; this change and its two siblings together, 8d91556 against fe78496)

Paired runs, one method at a time, head first; CsvHelper in the same runs as control (Sep varied by 25% between runs).

| Benchmark | Head | Base | Head ÷ CsvHelper | Base ÷ CsvHelper | Allocated base → head |
|---|---|---|---|---|---|
| IDataReader (no schema) | 2.407 ms | 3.196 ms | 0.48 | 0.46 | 214.50 → 214.52 KB |
| Typed records (schema) | 8.531 ms | 8.122 ms | 0.49 | 0.53 | 3.91 → 3.91 MB |
| No headers | 2.409 ms | 2.185 ms | 0.46 | 0.47 | 214.78 → 214.80 KB |

Every row of the benchmark input has a quoted field with a line break, so the extra `IndexOf('\n')` per quoted run is
exercised. Relative to the control, the differences are within the run-to-run noise (about 10%) in both directions.
