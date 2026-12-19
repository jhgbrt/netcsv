## Why

When a field does not convert to the requested type, the reader throws the bare `FormatException` from the .NET
parse method, for example `The input string '1.234,56' was not in a correct format.` It does not say which line, which
column or which culture was used, so the caller has to search the file for the value and guess the cause. A file read with the wrong delimiter
often surfaces the same way: `a;b\n1;2` read into `record Row(int a, int b)` with the default `,` fails with
`The input string '1;2' was not in a correct format.`, which does not mention the delimiter at all. An agent fixing
such an error needs three or four tries; with the location and a likely cause it needs one.

## What Changes

- New `CsvConversionException`, derived from `FormatException`, thrown when a field fails to convert during typed
  reading or a schema getter. It carries `LineNumber`, `FieldNumber`, `ColumnName`, `RawValue`, `TargetType`,
  `Format`, `Culture` and `Hint`, and keeps the original exception as `InnerException`.
- Hints come from fixed rules: a decimal comma read with a `.` culture, a day greater than 12 read with a month-first
  format, a yes/no word read as Boolean, a value that contains another common delimiter.
- Behaviour visible but not breaking at the API level: `catch (FormatException)` still catches conversion errors.
  Code that checks the exact type (`e.GetType() == typeof(FormatException)`, `Assert.Throws<FormatException>`) or the
  message text will see the new type and message. Noted in the release notes.

Non-goals:
- No change to *when* the reader throws; strict-by-default would change defaults and needs 7.0.
- `OverflowException` (a value out of range for `int` and similar) is not wrapped in this change; see design.
- No hints that need the whole file; hints use the failing value only.
- No change to the parser or to `MalformedCsvException`. A wrong delimiter that splits fields without a conversion
  error (`Jan;1.234,56` read with `,` gives `Jan;1.234` and `56`) cannot be caught here; `add-csv-inspect` addresses it.

## Capabilities

### New Capabilities
- `error-diagnostics`: the location, context and likely cause that conversion and parse errors carry.

### Modified Capabilities

## Impact

- Public API: new `CsvConversionException` (minor version).
- Code: `Net.Code.Csv/Exceptions/`, the schema getters in `Impl/CsvDataReader.cs`, typed reading in
  `Impl/TypedLineActivator.cs`/`Extensions.cs`, new `Impl/ErrorHints.cs`. The parser does not change.
- Tests: `WriteCsvTests.cs:127` asserts the exact type `FormatException` and must change to `CsvConversionException`
  or `Assert.ThrowsAny<FormatException>`.
- Parser golden file: unaffected (it records exception type and location, not messages).
- Docs: `docs/ERRORS.md`; RELEASE_NOTES.md.
