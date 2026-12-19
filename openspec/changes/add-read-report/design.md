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
line and pass the exception (built as before, with its line, field and raw data) to a callback, the same way
`AdvanceToNextLine` drops a line now. The builder holds the callback; it is null with `Throw`, and a throw site
throws when it is null. Only error branches test it.

- A malformed quote moves the state machine to a new state `SkipLine`, which ignores everything up to the next line
  break like `ParseError` does. The line break is the next `\n`, even inside a quoted field later on the bad line; the
  rest of that field then reads as a line of its own, as with `AdvanceToNextLine`. At the end of the input in
  `SkipLine` the partial line is dropped (in `ParseError` it is still emitted, as before; that path is golden-recorded
  and unchanged).
- A missing field is found in `ToLine`, which has five callers. Under `Skip` it returns an empty line and sets a flag
  on the builder. An empty line alone cannot be the signal: with `EmptyLineAction.None` it is emitted, with
  `NextResult` it starts a result set. The callers' existing emit test is reordered so the flag is read only for empty
  lines: `!line.IsEmpty || (EmptyLineAction != Skip && !LineRejected)`. A non-empty line passes after one test, as
  before (it took two with the default `EmptyLineAction.Skip`).
- The header is read in the `CsvParser` constructor; the callback is set only after it, so a bad header line always
  throws (this was the open question). Without a header the first line is data and can be skipped.
- The parser passes the column name (from the header, else `Column<n>`) with the exception. `CsvDataReader` adds the
  line offset of the result set, since parser line numbers restart in each.

Effect on the default path (`Throw`, no report): no per-character work; per line, the reordered emit test above and
nothing else. Golden file: the existing entries are unchanged. New `skip:<seed>` entries run the fuzz cases with
`MissingFieldAction.ParseError` and `Skip`. They were recorded from this implementation, so the test also checks the
property that makes them right: up to the first bad line, `Skip` returns exactly what `Throw` returns, and with no bad
line it returns the same lines.

**Skipping in typed reading converts the whole row before yielding it.** The typed enumerator already builds the object
before `yield return`; with `Skip` it handles the `CsvConversionException` from the existing catch block (after
`Diagnose`) and moves on. When `Diagnose` finds no failing field (the error came from elsewhere, such as a
constructor), the error is rethrown as before; an `OverflowException` is not a conversion error and also still throws.
For `IDataReader` consumers, conversion happens when they call a getter, after `Read()` returned; the reader cannot
skip a row it has already handed out. With a schema and `Skip` or a report, `Read()` therefore converts every schema
column up front and skips the row on failure (`Skip`) or keeps it (`Throw`; the getter throws later, as before, and
the value counts as non-empty without a minimum or maximum). The values are not cached for the getters, which convert
again: a cache would add a test to every getter on the default path. Without a schema, `Read()` converts nothing and
the getters convert lazily, as today, also with `Skip` or a report: a getter that fails throws, because the row was
already returned.

**One place counts a row.** `AsEnumerable<T>()` over a `CsvDataReader` converts after `Read()`. It therefore reads
with an internal `ReadRow(record: false)` and then records the row, or rejects it under `Skip`, so a row is counted
once, as read or as rejected.

**Statistics are computed from converted values.** With a schema, the report updates min/max from the values converted
in `Read()` (above). Without a schema, every column is text and only counts and maximum length are kept. In typed
reading, empty or not comes from the field's text (an empty `int` field reads as 0), and min/max/length from the
properties of the built object, read through getters compiled once per read. The per-field work runs only when a
report is present: the reader holds a nullable row check (`ReaderRowCheck`) and the typed loop a nullable
`TypedRowStatistics<T>`, each tested for null once per row.

**Each result set has its own columns.** Columns differ between result sets, so `CsvColumnStatistics.ResultSet` says
which one a column belongs to; the text report groups them. Typed reading reads only the first result set and calls
the end of it the end of the read (`Completed` true).

**The reason is an enum.** `CsvRejectionReason` (`MissingField`, `MalformedQuote`, `Conversion`) keys the groups. For
a parse error the group's raw value is the bad line up to where the parser stopped (the tail of
`MalformedCsvException.RawData` after its last line break), and there is no hint.

**The text report** is written with the invariant culture (dates as `yyyy-MM-dd`), groups in the order first seen and
columns in column order, so the same input gives the same text on any machine.

## Risks / Trade-offs

- [`Skip` hides data loss] → the report makes it visible; the docs show `Skip` only together with a report.
- [Eager conversion with `Skip` changes when getters fail for `IDataReader` users] → only under `Skip`, which is new.
- [Memory for many distinct rejection reasons] → groups are keyed by reason and column, so bounded by columns × 3.
- [A report or `Skip` with a schema converts each value twice in the data reader: in `Read()` and in the getter] →
  accepted; only on the new paths, and caching would cost the default path.
- [Recovery after a malformed quote is line-based] → a quoted field with line breaks later on the bad line is split;
  documented, same as `AdvanceToNextLine`.

## Open Questions

- Resolved: a header line that fails always throws, also with `Skip` (see Decisions).
- Should `Skip` also leave out rows whose value is out of range (`OverflowException`, not wrapped by
  `add-error-diagnostics`)? Not now: the spec names `CsvConversionException`.
