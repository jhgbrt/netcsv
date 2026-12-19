## 1. Baseline

- [x] 1.1 Run `dotnet run --project CsvTest -c Release` and save the `CsvReaderBenchmark` table

## 2. Conversion errors

- [x] 2.1 Add `CsvConversionException`; tests `CsvConversionExceptionTests` (properties, message, inner exception,
      message truncation over 100 characters)
- [x] 2.2 Wrap the converter calls in `CsvDataReader` schema getters and typed reading; tests
      `ConversionErrorTests.IntegerColumnWithText_ThrowsWithLocation` and `..._IsCaughtAsFormatException`
- [x] 2.3 Update `WriteCsvTests.cs:127` to the new type

## 3. Hints

- [x] 3.1 `ErrorHints` rules for decimal comma, day-first dates and Boolean words; tests `ErrorHintsTests`, one per
      spec scenario plus a non-matching value for each rule
- [x] 3.2 Wrong-delimiter rule on the failing value; test `ErrorHintsTests.SemicolonFileReadWithComma_HintsSemicolon`
      and a negative test where the parts do not convert
- [x] 3.3 Confirm `ParserV2RegressionTests` pass unchanged

## 4. Measure

- [x] 4.1 Re-run the benchmark, compare with 1.1 and record the delta in the PR description

## 5. Docs and release

- [x] 5.1 Update `docs/ERRORS.md` (new exception, hints, runnable example); RELEASE_NOTES.md with the migration note
- [x] 5.2 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`

## Benchmark result (CsvReaderBenchmark, NetCodeCsvV2, 10 000 rows)

| Benchmark | Before (f8d487a) | After | Allocated before → after |
|---|---|---|---|
| IDataReader (no schema) | 3.907 ms ±0.10 | 3.581 ms ±0.18 | 214.38 → 214.40 KB |
| Typed records (schema) | 8.667 ms ±0.15 | 8.362 ms ±0.12 | 4003.59 → 4003.62 KB |
| No headers / layout detection | 3.427 ms ±0.09 | 3.167 ms ±0.09 | 214.66 → 214.68 KB |

No slowdown: every mean is equal or lower, within the noise of a machine under memory pressure. Allocations differ by
about 30 bytes per run, independent of the row count.
