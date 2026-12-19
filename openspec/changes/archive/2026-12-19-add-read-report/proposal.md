## Why

After a file is read, nobody can check a million rows by eye, and today the reader offers two outcomes: it reads
everything or it throws at the first bad line. A person who asked an agent to load a file needs a short account of
what happened (rows read, rows rejected and why, the range of each column), and a pipeline that must not stop on one
bad row needs to skip it and say so. That account is how a human checks an agent's work without reading the data.

## What Changes

- New `CsvReadReport`, filled while a file is read: rows read, rows rejected, rejections grouped by reason and column
  with the first line numbers, and per-column statistics (non-empty and empty counts, minimum and maximum for numbers
  and dates, maximum length for text). `ToString()` gives a short text report.
- New `ReadCsv.FromFile/FromStream/FromString` overloads (typed and `IDataReader`) that take a `CsvReadReport`, next
  to the `CsvDialect` overloads from `add-csv-inspect`.
- New `CsvBehaviour.InvalidRowAction` (`Throw`, the default, or `Skip`). With `Skip`, a line that fails to parse or a
  row with a field that fails to convert is left out and recorded in the report instead of throwing.
- Not breaking: the default stays `Throw`, and reading without a report works and costs exactly as today.

Non-goals:
- No strict-by-default: the defaults do not change (that would need 7.0).
- No validation rules beyond what the schema already expresses (type, nullability, format).
- No report for writing.
- No storage of rejected rows beyond the first line numbers per reason; callers that need the rows read the lines.

## Capabilities

### New Capabilities
- `read-report`: the account of a read (counts, rejections, column statistics) and skipping invalid rows.

### Modified Capabilities

## Impact

- Depends on `add-csv-inspect` (the `CsvDialect` overloads) and `add-error-diagnostics` (rejection reasons reuse
  its exception context and hints).
- Public API: `CsvReadReport`, `CsvRejection`, `CsvRejectionReason`, `CsvColumnStatistics`, `InvalidRowAction`, the
  `InvalidRowAction` init property on `CsvBehaviour`, new `ReadCsv` overloads (minor version).
- Code: `Impl/CsvStateMachine.cs`, `Impl/CsvLineSliceBuilder.cs` and `Impl/CsvParser.cs` (skipping at the throw
  sites), `Impl/CsvDataReader.cs` (skip loop and per-row hook), typed reading, new `Impl/Reporting/`.
- Docs: new page `docs/REPORTS.md` in the Guide section of `docs/site.json`; `docs/ERRORS.md` links to it;
  RELEASE_NOTES.md.
