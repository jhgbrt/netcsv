## 1. Library

- [x] 1.1 Remove `CsvParserKind` and the `Parser` parameter of `CsvBehaviour`; fix every use in tests and docs
- [x] 1.2 Reject out-of-range values under Skip (typed reading, data reader with schema, `AsEnumerable`); tests for
      each spec scenario; Throw path gives line and column (tests `SkipInvalidRowsTests.Overflow_*`,
      `ConversionErrorTests.Overflow_*`)

## 2. Tool

- [x] 2.1 Accept `--json` on `schema` as a no-op; test (`SchemaCommandTests.Schema_Json_*`; the usage-error test in
      `ErrorExitCodeTests` is removed)
- [x] 2.2 `validate` reports overflow as a rejected row (exit 1); update its earlier exit-2 test and docs
      (`ValidateCommandTests.Validate_ValueOutOfRange_*`, `ValidateToolTests.Validate_OutOfRangeValue_IsARejectedRow`)

## 3. Release

- [x] 3.1 `Version.props` 7.0.0; release notes heading 7.0.0 with a "Breaking" section; AGENTS.md and
      `openspec/config.yaml` lose the "obsolete until 7.0" note
- [x] 3.2 `dotnet build Net.Code.Csv.slnx -c Release` (0 warnings), `dotnet test -c Release`, site build,
      `openspec validate --all`
