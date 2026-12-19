## 1. Baseline

- [ ] 1.1 Run `dotnet run --project CsvTest -c Release` and save the `CsvReaderBenchmark` table

## 2. Conversion

- [x] 2.1 Group-shape check honouring the culture's `NumberGroupSizes`; tests `NumberConversionTests` for every spec
      scenario plus `hi-IN` grouping, negative numbers, exponents and a value that is only a group separator
- [x] 2.2 Apply it in `Converter.ToDecimal`, `ToDouble`, `ToSingle`; confirm the decimal-comma hint fires for `12,5`
- [x] 2.3 Review existing tests for reliance on lenient grouping; `ParserV2RegressionTests` unchanged

## 3. Measure

- [ ] 3.1 Re-run the benchmark, compare with 1.1, record the delta

## 4. Docs and release

- [x] 4.1 Update `docs/OPTIONS.md` and `docs/ERRORS.md`; RELEASE_NOTES.md with the behaviour change and migration
- [x] 4.2 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
