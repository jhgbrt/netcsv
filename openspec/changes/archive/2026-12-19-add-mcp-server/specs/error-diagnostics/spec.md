## ADDED Requirements

### Requirement: Line number of the current record
`IDataReader.GetLineNumber()` (an extension method in the `Net.Code.Csv` namespace) SHALL return, for a reader
created by `ReadCsv` and positioned on a record, the line number of that record counted like
`CsvConversionException.LineNumber`: from 1, counting header, empty and comment lines, and not counting line breaks
inside quoted fields. For a reader not created by `ReadCsv` it SHALL throw `ArgumentException`.

#### Scenario: Header, empty and comment lines
- **WHEN** `a,b\n1,2\n\n# note\n3,4\n` is read with `hasHeaders: true`
- **THEN** `GetLineNumber()` returns 2 on the first record and 5 on the second

#### Scenario: Another reader
- **WHEN** `GetLineNumber()` is called on a `DataTableReader`
- **THEN** an `ArgumentException` is thrown
