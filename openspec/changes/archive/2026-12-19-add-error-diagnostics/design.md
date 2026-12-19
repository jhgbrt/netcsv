## Context

Conversions run in three places. Typed reading (`ReadCsv.FromX<T>`, and `AsEnumerable<T>()` over a data reader) uses a
compiled activator per record (`Impl/TypedLineActivator.cs`) that calls `TypedLineValueAccessor` (the reader's
`Converter` and culture) or, for `AsEnumerable<T>()` over a reader with a schema, the schema columns'
`CsvSpanConverter` delegates; it sees only the line, not the line number. `AsEnumerable(Type)` uses the activator in
`Extensions.cs`, which calls `CsvDataReader.GetSchemaRaw<T>`/`GetSchemaNullableRaw<T>` (its only caller). The
`IDataReader` getters, `GetValue` and the indexers convert in `CsvDataReader`. A failure
surfaces as whatever the BCL parse method throws, mostly `FormatException`, sometimes `OverflowException`. The reader
knows the current line (`Location`) and the schema, but not at the point the delegate throws, because nothing catches
there. `MalformedCsvException` is thrown by the state machine with raw data, line, column and field number; this
change leaves it alone.

Checked against 6.1.0: `a;b\n1;2\n` read into `record Row(int a, int b)` throws `FormatException` for `'1;2'`; the
same input through `IDataReader` silently gives one field per line; `Name;Amount\nJan;1.234,56` read with `,`
silently gives `Name = "Jan;1.234"`, `Amount = 56`. Only the first case reaches this change.

## Goals / Non-Goals

**Goals:** every conversion error says where and what; frequent causes come with a hint; no cost when nothing fails.

**Non-Goals:** collecting errors instead of throwing (that is `add-read-report`); changing defaults.

## Decisions

**Catch once per record in typed reading, once per call in the getters.** (Changed during implementation: the first
version wrapped the converter call in `GetSchemaRaw<T>`, but typed reading does not go through it.) The loops that run
the activators (`TypedRowEnumerable` for `ReadCsv.FromX<T>` and `AsEnumerable<T>()`, `Extensions.AsEnumerable(Type)`)
put one `try/catch (FormatException e) when (e is not CsvConversionException)` around the activator call. Only after
a failure do they find the field: they convert the mapped fields of the same line again, one by one in the activator's
order, and describe the first that fails, with the original exception as inner exception. If none fails the same way
(the constructor threw, for example), the original exception is rethrown. The accessors, the compiled activators and
`GetSchemaRaw<T>` do not change, so their inlining does not change; the success path gains one `try` region per
record. The data reader's `GetValue(int)` wraps the column's conversion, and the typed getters call a wrapper around
the old `GetValue<T>` body (now `GetValueCore<T>`), adding one call per getter. Alternative: make each converter
return a result type; rejected as a larger change to the hot path and to the public delegate.

**Line numbers come from the parser's line enumerator.** `CsvStateMachine.LineEnumerator.LineNumber` (added by
`add-csv-inspect`) is exposed read-only through `CsvParser`/`ICsvParser`; nothing new is tracked. It counts like
`MalformedCsvException`: the header, comment lines and skipped empty lines count, a line break inside a quoted field
does not. A new result set (`EmptyLineAction.NextResult`) starts a new parser that counts from 1, so the data reader
adds the lines of the earlier result sets.

**Culture is the one the failing conversion used.** The reader's culture for typed reading and the getters; for a
schema column, the culture of the `CsvSchemaBuilder` that made it (kept on the internal `TypedSpanConverter`); null
for a conversion function supplied by the caller, in which case the culture-dependent hints are skipped.

**Derive from `FormatException`.** Callers that catch `FormatException` keep working. Alternative: derive from
`MalformedCsvException` so one catch covers all CSV errors; rejected because it would break existing
`catch (FormatException)` code, which is worse.

**`OverflowException` stays as it is.** Wrapping it in a `FormatException`-derived type would break
`catch (OverflowException)`. Proposal for 7.0: one `CsvConversionException` for both, deriving from a common CSV error
base. Recorded under Open Questions.

**Hints are rules in one internal class (`Impl/ErrorHints.cs`).** Each rule takes the raw value, target type, format and
culture (or, for parse errors, the raw line) and returns a hint or null. Rules are ordered; the first match wins. They
are pure functions, unit-tested one by one. No hint is better than a wrong hint, so each rule has a narrow pattern.

**The wrong-delimiter hint looks only at the failing value.** An earlier idea was to hint on
`MissingFieldCsvException`, but a wrong delimiter gives one field on every line, so that exception is never thrown.
Splitting the failing value on the other candidates and checking that the parts convert needs no parser state, so the
parser, its hot path and the golden file do not change.

## Risks / Trade-offs

- [Code asserting the exact `FormatException` type or message breaks] → release note with the migration
  (`Assert.ThrowsAny<FormatException>`), and the repository's own test is updated.
- [The `try` region per record or the extra call per getter slows reading] → measured in task 4.1.
- [A hint is wrong for an unusual file] → hints are phrased as "looks like", and the raw value is always included so
  the caller can judge.
- [Raw values in exception messages may contain personal data that ends up in logs] → same as `MalformedCsvException`
  `RawData` today; values longer than 100 characters are truncated in the message (the property keeps the full value).

## Open Questions

- 7.0: a common base type for all CSV errors, and `OverflowException` wrapped too?
