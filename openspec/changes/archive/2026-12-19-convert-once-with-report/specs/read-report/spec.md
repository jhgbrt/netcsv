## ADDED Requirements

### Requirement: Convert each field once
A data reader with a schema and a `CsvReadReport` or `InvalidRowAction.Skip` SHALL convert each field of a row once,
in `Read()`, and its typed getters, `GetValue`, `GetValues`, indexers, `IsDBNull` and `AsEnumerable(Type)` SHALL
return the value converted there instead of converting again. A getter for a field that was empty, that did not
convert, or whose converted value is not of the getter's type SHALL behave as without a report. A data reader without
a report and with `InvalidRowAction.Throw` SHALL keep no values and SHALL convert in each getter call, as before.

#### Scenario: Report
- **WHEN** `Id,Name\n1,a\n2,b\n3,c\n` is read with `hasHeaders: true`, a report and a schema whose `Id` column counts
  the calls of its converter, and `GetInt32`, `GetValue`, both indexers, `IsDBNull` and `GetValues` are called on
  every row
- **THEN** the converter is called 3 times and the getters return 1, 2 and 3

#### Scenario: Skip
- **WHEN** the same input is read with `InvalidRowAction.Skip` and no report, with the same getters
- **THEN** the converter is called 3 times

#### Scenario: Default path
- **WHEN** the same input is read without a report and with `InvalidRowAction.Throw`, with the same getters
- **THEN** the converter is called 18 times, once per getter call

#### Scenario: AsEnumerable of a type
- **WHEN** the same input is read with a report and `AsEnumerable(typeof(Item))` for `record Item(int Id, string Name)`
- **THEN** three items are returned and the converter is called 3 times

#### Scenario: Row after a skipped row
- **WHEN** `Id,Name\n1,a\nx,b\n3,c\n` is read with `Skip`
- **THEN** `GetInt32(0)` returns 1 and 3, and the converter is called 3 times

#### Scenario: Field that does not convert, with Throw
- **WHEN** `Id,Name\nx,a\n` is read with a report and `InvalidRowAction.Throw`
- **THEN** `GetInt32(0)` and `GetValue(0)` each throw `CsvConversionException`

#### Scenario: Empty field
- **WHEN** `Id,Name\n,a\n` is read with a report
- **THEN** `GetValue(0)` is null, `IsDBNull(0)` is true, `GetInt32(0)` is 0, and the converter is not called

#### Scenario: Text column read as a number
- **WHEN** `Id,Name\n12,a\n` is read with a report and a schema where `Id` is a string column
- **THEN** `GetInt32(0)` returns 12 and `GetString(0)` and `GetValue(0)` return `12`

#### Scenario: Several result sets
- **WHEN** `Id,Name\n1,a\n\nId,Name\n7,b\n8,c\n` is read with `EmptyLineAction.NextResult`, a report and a counting
  schema per result set
- **THEN** `GetValue(0)` returns 1, 7 and 8, and the converters are called 1 and 2 times
