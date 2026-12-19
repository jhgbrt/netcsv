# schema-export Specification

## Purpose
TBD - created by archiving change add-schema-export. Update Purpose after archive.
## Requirements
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
namespace when one is given. The source SHALL start with `#nullable enable`, contain only the `using` directives it
needs, compile without warnings in C# 10 or later with and without nullable reference types enabled (except CS8981
for a type name of lower-case ASCII letters only, which is the caller's choice), and end with a comment that names the
dialect (delimiter, header, separators). The declaration SHALL be on one line when no property
has a `// check:` comment and it fits in 120 characters, and otherwise have one parameter per line. A type name that is
not a valid C# identifier or is `record`, `required`, `file` or `scoped`, or a namespace that is not a dotted sequence
of identifiers, SHALL throw `ArgumentException`.

#### Scenario: Generated record
- **WHEN** `ToCSharp("Order")` is called for the inspection of `Id;Amount;Date\n1;1.234,56;25/12/2026\n2;;03/04/2026\n`
- **THEN** the source declares `public record Order(int Id, decimal? Amount, [property: CsvFormat("dd/MM/yyyy")] DateTime Date);`

#### Scenario: Invalid type name
- **WHEN** `ToCSharp("My Row")` is called
- **THEN** an `ArgumentException` is thrown

#### Scenario: Generated record reads like the schema
- **WHEN** the generated record is compiled and the same input is read with `ReadCsv.FromString<Order>` and the
  dialect
- **THEN** every record equals the values read with `ToSchema()`

### Requirement: Identifiers from column names
A column name made of letters and digits only, starting with a letter and not a C# keyword, SHALL be the property name
as it is. Any other column name SHALL become a PascalCase identifier made of its letters and digits, prefixed with `_`
when it starts with a digit; a name without letters or digits, and a column without a header, SHALL be named
`Column<index>`. On a collision with another property, with the record's name or with a member every record has
(`Equals`, `GetHashCode`, `ToString`, `EqualityContract`, `PrintMembers`, `Deconstruct`, `GetType`,
`MemberwiseClone`, `Finalize`), `2`, `3`, ... SHALL be appended; names kept as they are are assigned first. A property
whose name differs from its column name SHALL carry `[property: Column("<original name>")]`, with the name written as
an escaped C# string literal.

#### Scenario: Name with a space
- **WHEN** the input is `Id,Order date\n1,2026-12-25\n2,2026-01-13\n`
- **THEN** the property is `[property: Column("Order date"), CsvFormat("yyyy-MM-dd")] DateTime OrderDate`

#### Scenario: Collision
- **WHEN** two columns are named `a b` and `a_b`
- **THEN** the properties are `AB` and `AB2`, both with a `Column` attribute

#### Scenario: Keyword
- **WHEN** a column of integers is named `class`
- **THEN** the property is `[property: Column("class")] int Class`

#### Scenario: Name of the record
- **WHEN** `ToCSharp("Order")` is called and a column is named `Order`
- **THEN** the property is `Order2` with `[property: Column("Order")]`

### Requirement: Low-confidence choices are marked
The generated source SHALL put a `// check:` comment on a property whose date format was inferred with confidence Low,
naming the format and its alternatives; on a Decimal or Double property when the decimal separator was inferred with
confidence Low, naming both separators; and on a property for which some sampled values did not fit the inferred type,
naming their number and the line of the first (`CsvColumnProfile.FirstNonFittingLine`); and on a column whose name an
earlier column has, naming that column, because reading by name matches the first column with the name. Several
checks on one property SHALL be joined with `; `. `ToSchema()` SHALL use the inferred type regardless.

#### Scenario: Column with an outlier
- **WHEN** a column has 99 integer values and `n/a` on line 57
- **THEN** the property is `int` with the comment `// check: 1 value did not fit (first on line 57)`

#### Scenario: Ambiguous date
- **WHEN** a date column contains only `03/04/2026` and `05/06/2026`
- **THEN** the property has the comment `// check: dd/MM/yyyy or MM/dd/yyyy`

#### Scenario: Duplicate column name
- **WHEN** the input is `A,A\n1,2\n3,4\n`
- **THEN** the second property is `[property: Column("A")] int A2` with the comment
  `// check: duplicate column name; reads the values of column 0`

#### Scenario: Ambiguous decimal separator
- **WHEN** the input is `Name;Amount;Count\nJan;1.234;1\nPiet;5.678;2\n`
- **THEN** `Amount` is `decimal` with the comment `// check: decimal separator '.' or ','` and `Count` has no comment

