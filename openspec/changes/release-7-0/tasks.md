## 1. Library

- [ ] 1.1 Remove `CsvParserKind` and the `Parser` parameter of `CsvBehaviour`; fix every use in tests and docs
- [ ] 1.2 Reject out-of-range values under Skip (typed reading, data reader with schema, `AsEnumerable`); tests for
      each spec scenario; Throw path gives line and column

## 2. Tool

- [ ] 2.1 Accept `--json` on `schema` as a no-op; test
- [ ] 2.2 `validate` reports overflow as a rejected row (exit 1); update its earlier exit-2 test and docs

## 3. Release

- [ ] 3.1 `Version.props` 7.0.0; release notes heading 7.0.0 with a "Breaking" section; AGENTS.md and
      `openspec/config.yaml` lose the "obsolete until 7.0" note
- [ ] 3.2 `dotnet build Net.Code.Csv.slnx -c Release` (0 warnings), `dotnet test -c Release`, site build,
      `openspec validate --all`
