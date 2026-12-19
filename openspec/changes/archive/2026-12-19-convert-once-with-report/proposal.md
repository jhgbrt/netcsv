## Why

With a schema and a `CsvReadReport` or `InvalidRowAction.Skip`, `CsvDataReader.Read()` converts every schema column of
the row (`Impl/Reporting/ReaderRowCheck.cs`): to skip a row that does not convert, and to take the report's minimum and
maximum. The getters then convert again; the add-read-report design accepted this ("Values are not cached, so getters
convert again") because a cache would cost the default path a test in every getter. A test with a converter that
counts its calls (`ConvertOnceTests`, run before the fix) shows the cost: three rows read with a report and six getter
calls per row convert the `Id` field 21 times instead of 3, and `AsEnumerable(Type)` converts it 6 times instead of 3.
Conversion (numbers, dates) is the most expensive per-field work after parsing.

## What Changes

- The row check keeps the values it converted for the current row; the data reader's typed getters, `GetValue`,
  `GetValues`, indexers, `IsDBNull` and the internal getters behind `AsEnumerable(Type)` return them.
- A field that was empty, did not convert (`Throw`: the getter still throws), or whose kept value is not of the
  getter's type (a text column read with `GetInt32`) is handled as before.
- Without a report and with `Throw`, nothing is kept and the getters convert as before.

Non-goals:
- `AsEnumerable<T>()` over a data reader with a report: it builds the object from the line with the typed activator
  and still converts each mapped field a second time (design.md).
- No cache of converted values on the default path.
- No change to typed reading with a report (`FromString<T>(dialect, input, report)`), which already converts once.

## Capabilities

### New Capabilities

### Modified Capabilities
- `read-report`: the data reader converts each field once when it checks rows.

## Impact

- Public API: none. A custom converter in a schema is called fewer times with a report or `Skip`; `GetValue` returns
  the same boxed object on each call for a row. Not breaking.
- Code: `Impl/CsvDataReader.cs` (kept values read by the getters), `Impl/Reporting/ReaderRowCheck.cs`.
- Hot path: no per-character change. Default path with a schema: one field test per getter call (design.md). Without
  a schema: nothing.
- Docs: docs/REPORTS.md (cost), RELEASE_NOTES.md (7.0.0, read reports entry).
