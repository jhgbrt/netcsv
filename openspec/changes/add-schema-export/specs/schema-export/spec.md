## ADDED Requirements

### Requirement: Schema from an inspection
`CsvInspection.ToSchema()` SHALL return a `CsvSchema` with one column per inspected column, in file order, using the
inferred type, AllowNull when empty values were seen, the detected date format, and the dialect's culture.

#### Scenario: Read with the inferred schema
- **WHEN** `Id;Amount;Date\n1;1.234,56;25/12/2026\n2;;03/04/2026\n` is inspected and read with
  `inspection.Dialect` and `inspection.ToSchema()`
- **THEN** the first record has `Id` = 1 (Int32), `Amount` = 1234.56m and `Date` = 2026-12-25, and in the second
  record `IsDBNull` is true for `Amount` and `Date` = 2026-04-03

### Requirement: C# record source
`CsvInspection.ToCSharp(typeName, namespace)` SHALL return compilable C# source declaring a `public record` with one
positional property per column, of the inferred type, nullable (`int?`, `string?`) when empty values were seen, and
a `[CsvFormat]` attribute with the detected format on date columns. A namespace SHALL be emitted as a file-scoped
namespace when one is given.

#### Scenario: Generated record
- **WHEN** `ToCSharp("Order")` is called for the inspection of `Id;Amount;Date\n1;1.234,56;25/12/2026\n2;;03/04/2026\n`
- **THEN** the source declares `public record Order(int Id, decimal? Amount, [property: CsvFormat("dd/MM/yyyy")] DateTime Date);`

#### Scenario: Generated record reads like the schema
- **WHEN** the generated record is compiled and the same input is read with `ReadCsv.FromString<Order>` and the
  dialect
- **THEN** every record equals the values read with `ToSchema()`

### Requirement: Identifiers from column names
Column names that are not valid C# identifiers SHALL become PascalCase identifiers made of their letters and digits,
prefixed with `_` when they start with a digit, and suffixed with `2`, `3`, ... on collision; such properties SHALL
carry `[property: Column("<original name>")]`. A column without a header SHALL be named `Column<index>`.

#### Scenario: Name with a space
- **WHEN** a column is named `Order date`
- **THEN** the property is `[property: Column("Order date")] DateTime OrderDate`

#### Scenario: Collision
- **WHEN** two columns are named `a b` and `a_b`
- **THEN** the properties are `AB` and `AB2`, both with a `Column` attribute

### Requirement: Low-confidence choices are marked
The generated source SHALL put a `// check:` comment on a property whose type, format or separator was inferred with
confidence Low, naming the alternatives, or for which some sampled values did not fit the inferred type, naming their
number and the first line. `ToSchema()` SHALL use the inferred type regardless.

#### Scenario: Column with an outlier
- **WHEN** a column has 99 integer values and `n/a` on line 57
- **THEN** the property is `int` with the comment `// check: 1 value did not fit (first on line 57)`

#### Scenario: Ambiguous date
- **WHEN** a date column contains only `03/04/2026` and `05/06/2026`
- **THEN** the property has the comment `// check: dd/MM/yyyy or MM/dd/yyyy`
