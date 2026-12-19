## Context

`CsvDataReader.Read()` pulls the next line from the parser; the parser throws `MalformedCsvException` for bad lines.
After `add-error-diagnostics`, conversions throw `CsvConversionException` from the schema getters. Checked against
6.1.0: once the parser has thrown `MissingFieldCsvException`, the reader is finished (`Read()` returns false), because
the line enumerator is an iterator that cannot resume after an exception. `QuotesInsideQuotedFieldAction
.AdvanceToNextLine` already skips a bad line inside the state machine without throwing. Typed reading
converts every column of a row in the generated activator, so a conversion failure happens after `Read()` returned.
`CsvBehaviour` is a public positional record; `ReadCsv` methods take long lists of optional parameters.

## Goals / Non-Goals

**Goals:** an exact account of a full read; continue past bad rows when asked; zero cost when not asked.

**Non-Goals:** sampling (inspection does that); stored copies of bad rows; changing defaults.

## Decisions

**The report is passed in, not returned.** A read is lazy (`IEnumerable<T>`, `IDataReader`), so there is nothing to
return until it is exhausted. The caller creates `new CsvReadReport()`, passes it, and reads it after the loop. The
report is filled incrementally, so it is also meaningful after an early `Dispose` (Completed false).

**New overloads, not a new optional parameter.** Adding an optional parameter to the existing `FromFile` signatures
breaks binary compatibility for callers compiled against 6.x. The report overloads take
`(CsvDialect dialect, input, CsvReadReport report, schema = default, CsvBehaviour behaviour = null)`, dialect first like
the overloads from `add-csv-inspect`.

**`InvalidRowAction` is an init property on `CsvBehaviour`, not a constructor parameter.** Adding a positional
parameter would change the record's constructor and `Deconstruct`, a binary break. `CsvBehaviour.Default with
{ InvalidRowAction = InvalidRowAction.Skip }` reads well and is additive. It is independent of the report: `Skip`
without a report skips silently, which is documented as a footgun in `docs/REPORTS.md`.

**Parse errors are skipped inside the parser, not by catching.** Catching `MalformedCsvException` outside cannot work
(see Context). With `Skip`, the places in `CsvStateMachine`/`CsvLineSliceBuilder` that throw today instead drop the
line and pass a rejection to the report, the same way `AdvanceToNextLine` drops a line now. These are error branches
and the end-of-line field-count check, which runs once per line; no per-character work is added. With `Throw` the code
path is unchanged, so the golden file stays as it is; new golden entries are added for `Skip` only.

**Skipping in typed reading converts the whole row before yielding it.** The typed enumerator already builds the object
before `yield return`; with `Skip` it catches `CsvConversionException` around that call and moves on. For `IDataReader`
consumers, conversion happens when they call a getter, after `Read()` returned; the reader cannot skip a row it has
already handed out. With `Skip` and a schema, `Read()` therefore converts every schema column up front once (the
values are cached for the getters) and skips the row on failure. Without `Skip`, getters convert lazily as today.

**Statistics are computed from converted values.** With a schema, the report updates min/max from the typed values the
reader produced anyway. Without a schema, every column is text and only counts and maximum length are kept. The per-
field work runs only when a report is present: the reader holds a nullable `IRowObserver` and calls it once per row,
not per character.

## Risks / Trade-offs

- [`Skip` hides data loss] → the report makes it visible; the docs show `Skip` only together with a report.
- [Eager conversion with `Skip` changes when getters fail for `IDataReader` users] → only under `Skip`, which is new.
- [Memory for many distinct rejection reasons] → groups are keyed by reason and column, so bounded by columns × 3.

## Open Questions

- Should `Skip` also apply to a header line that fails? Proposed: no, a bad header always throws.
