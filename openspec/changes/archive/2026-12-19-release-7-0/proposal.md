## Why

The maintainer accepts breaking changes in a major version (decided 2026-12-19). The work on `feature/agentic-netcsv`
left a few compromises that existed only to avoid a break: an `[Obsolete]` no-op API, values out of range that stop a
read even when invalid rows are skipped, and `netcsv schema --json` refused although agents pass `--json` to every
command. With 7.0.0 these go.

## What Changes

- **BREAKING** Remove `CsvParserKind` and the `Parser` parameter of `CsvBehaviour` (no effect since 6.0).
- **BREAKING** Under `InvalidRowAction.Skip`, a value out of range for its type (`OverflowException`) rejects the row
  like any other conversion error, with reason `Conversion` and the column, line and raw value. `netcsv validate`
  then reports it as a rejected row (exit 1) instead of exit 2.
- **BREAKING** With `InvalidRowAction.Throw`, such a value throws `CsvConversionException` (line, column, raw value,
  target type; the `OverflowException` as `InnerException`) instead of a bare `OverflowException`, in typed reading,
  `AsEnumerable` and the data reader's getters.
- `netcsv schema --json` is accepted and has no effect, since `schema` writes JSON by default.
- Version 7.0.0 in `Version.props`; the release notes' "6.2.0 (not yet released)" becomes "7.0.0 (not yet released)"
  with a "Breaking" section listing every break in the release, including `fix-misplaced-group-separators`.

Non-goals: other API clean-ups not listed here.

## Capabilities

### New Capabilities

### Modified Capabilities
- `read-report`: out-of-range values are rejected under Skip.
- `error-diagnostics`: an `OverflowException` during conversion is wrapped in `CsvConversionException`.
- `netcsv-cli`: `schema` accepts `--json`; `validate` reports out-of-range values as rejected rows. The spec is still
  in the open change `add-netcsv-cli`; archive that change before this one.

## Impact

- Code: `Impl/CsvParserKind.cs` (removed), `Impl/CsvBehaviour.cs`, the conversion catch blocks (`TypedRowEnumerable`,
  `TypedLineActivator.Diagnose`, `CsvDataReader` getters, `Extensions.AsEnumerable(Type)`; `ReaderRowCheck` follows
  from the getters), `Net.Code.Csv.Tool` (`SchemaCli`, `ValidateCommand`), `Version.props`.
- Public API: `CsvParserKind` removed; `CsvBehaviour`'s constructor and `Deconstruct` lose the `Parser` parameter;
  `CsvBehaviour.Parser` removed. No API added.
- Docs: RELEASE_NOTES.md, ERRORS.md, REPORTS.md, CLI.md, MCP.md where they mention these points; AGENTS.md and
  `openspec/config.yaml` lose the "obsolete until 7.0" note. No new pages.
