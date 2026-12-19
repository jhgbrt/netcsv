## 1. Public types

- [ ] 1.1 Add `CsvDialect`, `Confidence`, `CsvColumnProfile`, `CsvAnomaly`, `CsvInspection` and `InspectOptions`
      (`MaxRows`, `MaxBytes`); tests `CsvDialectTests` for the mapping from `CsvDialect` to the internal `CsvLayout`
- [ ] 1.2 Add the `ReadCsv.FromFile/FromStream/FromString` overloads that take a `CsvDialect`; test
      `ReadCsvDialectTests.FromString_WithSemicolonDecimalCommaDialect_ReadsDecimal`

## 2. Detection (Impl/Inspection)

- [ ] 2.1 Buffered prefix reader with `MaxRows`/`MaxBytes` and rewind for seekable streams; tests
      `InspectorSamplingTests` (large input stops at 10 000 lines, reports truncation; seekable stream is rewound)
- [ ] 2.2 Delimiter detection over the parser; tests `DelimiterDetectionTests` for every scenario in the spec
- [ ] 2.3 Type inference lattice and column profiles; tests `TypeInferenceTests`
- [ ] 2.4 Number-separator and date-format detection; tests `SeparatorDetectionTests`, `DateFormatDetectionTests`
      (decimal comma, ambiguous `1.234`, `25/12/2026`, ambiguous `03/04/2026`)
- [ ] 2.5 Header detection; tests `HeaderDetectionTests`
- [ ] 2.6a Caller overrides (`InspectOptions` delimiter, header, encoding; confidence Given); tests `InspectOverrideTests`
- [ ] 2.6 Anomaly collection (field count, malformed quotes, type outliers, cap at 20 with total); tests
      `AnomalyTests`, including that malformed input never throws

## 3. API and report

- [ ] 3.1 `CsvInspector.InspectFile/InspectStream/InspectString`; test that results are identical across two runs
- [ ] 3.2 `CsvInspection.ToString()` text report; snapshot tests for the spec's report scenario and an 80-line bound
      test with 50 columns
- [ ] 3.3 Round-trip test from the spec (`inspect` then `FromString<Row>(input, inspection.Dialect)`)

## 4. Docs and release

- [ ] 4.1 Add `docs/INSPECTING.md` with runnable examples (checked by `DocumentationSnippetTests`) and list it in the
      Guide section of `docs/site.json`
- [ ] 4.2 Update RELEASE_NOTES.md (6.2.0) and README
- [ ] 4.3 Confirm `ParserV2RegressionTests` pass unchanged
- [ ] 4.4 `dotnet build Net.Code.Csv.slnx -c Release` and `dotnet test -c Release`
