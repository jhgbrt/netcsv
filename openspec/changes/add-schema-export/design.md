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

**Positional record with `[property: ...]` attributes.** It is the shortest form to review. Existing typed reading
already supports records with a primary constructor; to confirm in task 1.1.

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
