## Context

Conversions run through `CsvSpanConverter<T>` delegates stored on `CsvColumn` and called from
`CsvDataReader.GetSchemaRaw<T>`/`GetSchemaNullableRaw<T>` (typed reading) and the `IDataReader` getters. A failure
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

**Catch at the reader, not in each converter.** `GetSchemaRaw<T>` and the getters wrap the converter call in
`try/catch (FormatException)` and rethrow `CsvConversionException` with the reader's location and the column. A
`try` block is expected to cost little when nothing throws, but it may stop the JIT from inlining `GetSchemaRaw<T>`;
the benchmark requirement and task 4.1 measure this before the change is accepted. If it costs, the fallback is to
move the `try` into a non-inlined wrapper used only for typed reading. Alternative:
make each converter return a result type; rejected as a larger change to the hot path and to the public delegate.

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
- [Lost inlining of `GetSchemaRaw<T>` slows typed reading] → measured in task 4.1; fallback described above.
- [A hint is wrong for an unusual file] → hints are phrased as "looks like", and the raw value is always included so
  the caller can judge.
- [Raw values in exception messages may contain personal data that ends up in logs] → same as `MalformedCsvException`
  `RawData` today; values longer than 100 characters are truncated in the message (the property keeps the full value).

## Open Questions

- 7.0: a common base type for all CSV errors, and `OverflowException` wrapped too?
