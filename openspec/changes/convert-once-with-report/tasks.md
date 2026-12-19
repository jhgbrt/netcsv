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
- [ ] 3.3 Benchmark (`CsvReaderBenchmark`) before and after: done by the maintainer, not in this change
