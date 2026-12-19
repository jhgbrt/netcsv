## Context

`CsvSchemaBuilder.From(Type)` already builds a schema from a type, honouring `[Column]` (System.ComponentModel
.DataAnnotations) and `[CsvFormat]`. The inspection from `add-csv-inspect` holds a profile per column. Culture is not
part of a record; it travels in `CsvDialect`.

## Goals / Non-Goals

**Goals:** a reviewable, compiled contract; the same values whether the file is read with the generated record or with
`ToSchema()`.

**Non-Goals:** a serialised schema format in the library; validation rules beyond type, nullability and format.

## Decisions

**`ToSchema()` goes through `CsvSchemaBuilder`.** It calls the existing `AddInt32`, `AddDecimal`, `AddDateTime(name,
format)` ... with the dialect's culture, so conversion is the same code path as hand-built schemas.

**Source is generated as text with a small writer, not Roslyn.** The library must not take a Roslyn dependency. The
output is one declaration; tests compile it with Roslyn in the test project to prove it compiles and round-trips.

**Positional record with `[property: ...]` attributes.** It is the shortest form to review. Typed reading supports
records with a primary constructor and reads `[Column]` and `[CsvFormat]` from the property (confirmed in task 1.1 by
`TypedReadingTests.PositionalRecord_WithPropertyAttributes_Maps`).

**One line when nothing needs checking.** A `// check:` comment needs its property on a line of its own, so the
declaration is on one line only when no property has a comment and it fits in 120 characters; otherwise it has one
parameter per line, with `);` on a line of its own. Generated text uses `\n` line endings, like the text report.

**Only the usings that are needed.** `System` for `DateTime` and `Guid`, `System.ComponentModel.DataAnnotations.Schema`
for `Column`, `Net.Code.Csv` for `CsvFormat`. The tests compile the output in C# 10, with nullable enabled and
disabled, with and without the global usings of a console project, and require zero warnings.

**Identifiers.** A name made of letters and digits that starts with a letter and is not a keyword is kept as it is
(`id` stays `id`). Every other name is rebuilt from its runs of letters and digits, which is why `a_b` becomes `AB`
even though it is a valid identifier: underscores and spaces are treated alike, and the spec's collision example holds.
Kept names are assigned before rebuilt ones, so a column `AB` keeps its name and `a b` becomes `AB2`. The record's own
name and the members every record has (`Equals`, `ToString`, `EqualityContract`, ...) count as taken. Properties
named `DateTime`, `Guid`, `Column`, `CsvFormat` or `System` compile and are not renamed (covered by the hostile-header
test, which also covers contextual keywords such as `file`, `required`, `scoped` and `record` as column names). A name
with no letters or digits, such as `---`, becomes `Column<index>`. The type name must be a valid identifier and not
`record`, `required`, `file` or `scoped`, which current C# rejects as type names; the namespace a dotted list of
identifiers; otherwise `ArgumentException`. A lower-case type name such as `order` is accepted; the compiler warns
about it (CS8981), as it would for hand-written code. The tests compile at warning level 9999 in C# 10 and the latest
version, so new warning waves are seen.

**First non-fitting line: a new `CsvColumnProfile.FirstNonFittingLine`.** The `// check:` comment needs the line of the
first value that does not fit. `Anomalies` is capped at 20 across all columns and kinds, sorted by line, so a column's
first mismatch is often not in it. The inspector already visits every non-fitting value to count it; it now also keeps
the first line. One nullable property, set in the existing loop; it modifies the `csv-inspection` capability (delta in
this change). Alternative: an internal property; rejected because the CLI and the text report need the same fact.

**What `// check:` covers.** A date format with confidence Low (the format and its alternatives); the decimal
separator with confidence Low, on Decimal and Double columns only, because separators do not change how integers,
dates or text are read; and values that do not fit (count and first line). The type itself has no confidence: a
doubtful type shows up as values that did not fit. Several checks on one property are joined with `; `.

**Duplicate column names are marked, not fixed.** With `A,A`, or a blank header cell next to a real `Column2` (the
reader and the inspector both name a blank cell `Column<index>`), two columns share a name. The reader matches a name to
the first column that has it, so the schema and the record both read the first column twice. That is existing reading
behaviour and outside this change; the second property gets `// check: duplicate column name; reads the values of
column <n>`. The round-trip test does not use such input, because both paths agree while both are wrong.

**String columns.** `ToSchema()` sets AllowNull on a string column only when empty values were seen, as for other
types, while the generated record uses `string` or `string?` accordingly. An empty value reads as null either way
(schema `IsDBNull` is true, the record property is null), so the two still agree on later rows
(`ToSchema_StringColumnWithoutEmptiesInTheSample_ReadsALaterEmptyValueAsNull`).

**Dates in two columns with different separators.** The dialect culture takes its date separator from the first
day-first or month-first date column, and `/` in a `ParseExact` format stands for the culture's separator. `dd.MM.yyyy`
in one column and `dd/MM/yyyy` in the next both read through the schema, because .NET also accepts `/` itself there
(`ToSchema_ReadsDateColumnsWithDifferentSeparators`).

**C# nullable annotations on reference types (`string?`).** The generated file starts with `#nullable enable`, so it
compiles the same in projects with and without nullable enabled.

**The culture is not in the record.** The generated source ends with a comment that shows the `CsvDialect` needed to
read the file (delimiter, separators), because a record cannot carry it. Alternative: a `[CsvCulture]` attribute;
rejected for now because it would add public API that only this feature uses.

**No effect on reading.** Export runs after inspection, outside the parser: no change to the hot path, streaming or
the golden file.

## Risks / Trade-offs

- [The record is generated from a sample; later rows may not fit] → the `add-read-report` change validates the whole
  file against the schema; low-confidence choices are marked `// check:`.
- [Identifier rules produce names people dislike] → the `Column` attribute keeps the mapping explicit, so a property can
  be renamed freely after generation.
