## Context

`CsvDataReader` holds a `ReaderRowCheck` only with a report or `Skip`. With a schema, `ReaderRowCheck.Convert` runs in
`Read()` (and in `ReadRow` for `AsEnumerable<T>()`), converts every schema column through `reader.GetValue(i)` and
keeps the results in `_values` and a state per field (`Empty`, `Value`, `Unconverted`) for the report. The getters did
not see `_values` and converted again.

## Decisions

**The reader points at the check's array.** `ReaderRowCheck.BeginResultSet` hands its `_values` array to the reader
(`KeepConvertedValues`), or null when the result set has no schema. The reader stores it in `_rowValues`; on the
default path (no report, `Throw`) the check does not exist and `_rowValues` stays null.

**A sentinel marks what was not converted.** `Convert` first fills the array with `CsvDataReader.NotConverted`, then
stores each value it converts. Empty fields and fields that did not convert under `Throw` keep the sentinel, so their
getters take today's path: empty gives null or default, a bad value throws `CsvConversionException` in the getter, as
before. Because the fill comes first, nothing of the previous row survives, also when this row is rejected under
`Skip` or an exception leaves `Read()` part-way. `BeginResultSet` fills it too, so a new result set or a larger earlier
schema leaves nothing behind. The report's statistics still read the states, not the sentinel.

**The check converts through `GetValue`.** While `Convert` converts field `i`, its entry is the sentinel, so
`GetValue(i)` converts it; no second conversion method is needed.

**Getters serve only exact matches.**
- `GetValue(i)` (and through it `GetValues`, the indexers, `IsDBNull`): with a schema, returns the kept entry unless it
  is the sentinel, else converts as before, in the same method (no extra call).
- Typed getters (`GetValueCore<T>`) and `GetSchemaRaw<T>`/`GetSchemaNullableRaw<T>` (used by `AsEnumerable(Type)`):
  after the existing empty-field test, return the kept entry when it `is T`. A text column read with `GetInt32` keeps a
  string, which is not an `int`, so the getter converts the text as before; the sentinel is never a `T`.

**Cost on the default path.** Without a schema: none; the new tests sit inside the `_schema is not null` branches.
With a schema and no report: one test of the `_rowValues` field for null per getter call (`TryGetConverted<T>` is
aggressively inlined, so it is that test and a branch). It cannot be avoided without a second reader type or virtual
getters, which would cost more: the getters are not virtual, and a subclass would need a type test or a virtual call
on every getter. With a report or `Skip`: per getter, an array bounds test and a type test instead of a conversion.

**Per row.** `Convert` fills the array with the sentinel once per row (it wrote null into each entry before) and
stores the values; no allocation is added. `Array.Fill` also runs once per result set and once per rejected row.

**`AsEnumerable<T>()` over such a reader still converts twice** (measured: 6 calls for 3 rows). It reads with
`ReadRow(record: false)`, so the check converts, and then builds the object from the line with the typed activator,
which converts the mapped fields again. Building from the kept values would need a second activator kind (from
values instead of a line), with its own mapping and error path; the double work is limited to this combination (a
data reader with a schema and a report, read as objects), and typed reading with a report (`ReadCsv.FromString<T>`
with a report) already converts once. Left for a later change.

## Effect on the parser and the golden file

None: the parser is not touched; `ParserV2Golden.txt` is unchanged. The data reader does not buffer more than the
current row.

## Risks / Trade-offs

- [A converter with side effects is called fewer times] → only with a report or `Skip`; conversion is meant to be
  pure.
- [`GetValue` returns the same boxed object for a field on every call of a row] → equal to what it returned before;
  boxed values are immutable.
- [The null test on the default path with a schema] → measured by the maintainer with `CsvReaderBenchmark`.
