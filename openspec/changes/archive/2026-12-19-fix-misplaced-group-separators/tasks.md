## 1. Baseline

- [x] 1.1 Run `dotnet run --project CsvTest -c Release` and save the `CsvReaderBenchmark` table

## 2. Conversion

- [x] 2.1 Group-shape check honouring the culture's `NumberGroupSizes`; tests `NumberConversionTests` for every spec
      scenario plus `hi-IN` grouping, negative numbers, exponents and a value that is only a group separator
- [x] 2.2 Apply it in `Converter.ToDecimal`, `ToDouble`, `ToSingle`; confirm the decimal-comma hint fires for `12,5`
- [x] 2.3 Review existing tests for reliance on lenient grouping; `ParserV2RegressionTests` unchanged

## 3. Measure

- [x] 3.1 Re-run the benchmark, compare with 1.1, record the delta

## 4. Docs and release

- [x] 4.1 Update `docs/OPTIONS.md` and `docs/ERRORS.md`; RELEASE_NOTES.md with the behaviour change and migration
- [x] 4.2 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`

## Benchmark result (CsvReaderBenchmark, NetCodeCsvV2, 10 000 rows, base ed1f6ed)

Paired runs of one method at a time; CsvHelper and Sep in the same runs as controls. Run-to-run noise on this
machine was about 10%, so results are compared as ratios to the controls.

| Run | IDataReader | Typed records | Typed ÷ CsvHelper | Typed ÷ Sep |
|---|---|---|---|---|
| Base | 4.474 ms | 7.13–7.55 ms | 0.42–0.55 | 1.24–1.46 |
| First version (Check inlined into each converter) | 4.385 ms | 8.67–9.59 ms | 0.50–0.59 | 1.38–1.61 |
| Final (separator char cached, Check not inlined) | – | 7.27–8.16 ms | 0.49 | 1.40–1.47 |

The first version cost typed reading 15–27% (one decimal and one double per record): `Check` was
`AggressiveInlining` and read the culture's number format on every call. The final version caches the separator
character in `Converter` and calls the out-of-line `Check` only when the value contains it; its ratios fall within
the base's range. The data reader (one decimal per row) was not measurably affected. Allocations are unchanged
(214.45 → 214.49 KB; 3.91 MB).
