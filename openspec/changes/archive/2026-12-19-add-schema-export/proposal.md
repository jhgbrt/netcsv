## Why

After inspection, someone has to decide what the columns of a file *are*: their names, types, which may be empty and
which date format applies. That decision is the intent a person should review. Today it is buried in mapping code or
in a hand-written `CsvSchemaBuilder` chain. If the inspection can be turned into a schema and into a short C# record,
the person reviews a dozen lines of types instead of the code around them, and the record is compiled and
type-checked.

## What Changes

- `CsvInspection.ToSchema()` returns a `CsvSchema` (the existing type) built from the column profiles, so a file can
  be read with the detected types without writing a record.
- `CsvInspection.ToCSharp(string typeName, string @namespace = null)` returns the source of a C# record with one
  property per column, nullable where empty values occur, `[Column("...")]` where the header is not a valid
  identifier, and `[CsvFormat("...")]` for date columns. Reading the file with `ReadCsv.FromFile<T>` and that record
  gives the same values as reading with `ToSchema()`.
- `CsvColumnProfile.FirstNonFittingLine` gives the line of the first value that does not fit the inferred type, so
  the `// check:` comment can name it; `Anomalies` is capped at 20 and cannot be relied on for this.
- Not breaking: additive members only.

Non-goals:
- No schema file format (JSON or otherwise) in the library; it would need a JSON dependency on netstandard2.1. The CLI
  defines a JSON contract in `add-netcsv-cli`.
- No validation rules beyond type, nullability and format (no ranges, patterns or uniqueness).
- No source generator.

## Capabilities

### New Capabilities
- `schema-export`: turning an inspection into a `CsvSchema` and into C# record source.

### Modified Capabilities
- `csv-inspection`: a column profile also reports the line of the first value that does not fit its type.

## Impact

- Depends on `add-csv-inspect`.
- Public API: two methods on `CsvInspection` and one property on `CsvColumnProfile` (minor version).
- Code: `Net.Code.Csv/Impl/Inspection/SchemaExport.cs`; reuses `CsvSchemaBuilder`, `ColumnAttribute` and
  `CsvFormatAttribute`.
- Docs: a section in `docs/INSPECTING.md` and a link from `docs/SCHEMAS.md`; RELEASE_NOTES.md.
