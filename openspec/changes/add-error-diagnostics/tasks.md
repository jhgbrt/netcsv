## 1. Baseline

- [ ] 1.1 Run `dotnet run --project CsvTest -c Release` and save the `CsvReaderBenchmark` table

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

- [ ] 4.1 Re-run the benchmark, compare with 1.1 and record the delta in the PR description

## 5. Docs and release

- [x] 5.1 Update `docs/ERRORS.md` (new exception, hints, runnable example); RELEASE_NOTES.md with the migration note
- [x] 5.2 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
