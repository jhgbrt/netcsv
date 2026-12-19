## MODIFIED Requirements

### Requirement: Skip invalid rows
With `CsvBehaviour.InvalidRowAction` set to `Skip`, the reader SHALL leave out a line that raises
`MalformedCsvException` or a row that raises `CsvConversionException`, continue with the next line, and record the
rejection when a report is given. A value out of range for its column type is a conversion error: its row SHALL be
rejected with reason `Conversion`, its column name, line number and raw value, instead of ending the read with an
`OverflowException`. With `Throw` (the default) the reader SHALL throw at the first such line or row. A malformed
header line SHALL still throw. After a malformed quote the reader SHALL resume after the next line break, even one
inside a quoted field later on the bad line. A data reader without a schema cannot know a value is wrong before it
returns the row: its getters SHALL throw `CsvConversionException` as with `Throw`.

#### Scenario: One bad value
- **WHEN** `Id,Age\n1,42\n2,abc\n3,7\n` is read into `record Row(int Id, int Age)` with `Skip` and a report
- **THEN** the rows with Id 1 and 3 are returned, and the report has RowsRead 2, RowsRejected 1

#### Scenario: Default still throws
- **WHEN** the same input is read without setting `InvalidRowAction`
- **THEN** a `CsvConversionException` is thrown on line 3

#### Scenario: Missing field
- **WHEN** `a,b\n1,2\n3\n4,5\n` is read as an `IDataReader` with `hasHeaders: true`, `Skip` and a report
- **THEN** the rows `1,2` and `4,5` are returned, and the report has one rejection with reason MissingField, column
  `b`, line 3

#### Scenario: Malformed last line without a line break
- **WHEN** `a,b\n1,2\n"x"y,3` is read with `hasHeaders: true`, `QuotesInsideQuotedFieldAction.ThrowException`, `Skip`
  and a report
- **THEN** only the row `1,2` is returned, and the report has RowsRejected 1 and Completed true

#### Scenario: Bad header
- **WHEN** `"a"x,b\n1,2\n` is read with `hasHeaders: true`, `QuotesInsideQuotedFieldAction.ThrowException` and `Skip`
- **THEN** a `MalformedCsvException` is thrown

#### Scenario: Int32 overflow skipped
- **WHEN** `A;B\n1;x\n99999999999;y\n3;z\n` is read with delimiter `;` into `record Row(int A, string B)` with Skip and
  a report
- **THEN** two rows are returned, `RowsRejected` is 1, and the rejection has reason `Conversion`, column `A`, line 3
  and raw value `99999999999`

#### Scenario: Int32 overflow skipped by a data reader with a schema
- **WHEN** the same input is read as an `IDataReader` with the schema of `Row`, Skip and a report
- **THEN** the rows `1,x` and `3,z` are returned and the report has the same rejection

#### Scenario: Overflow still throws by default
- **WHEN** the same input is read with `InvalidRowAction.Throw`
- **THEN** reading the second data row throws a `CsvConversionException` with line 3 and column `A`, whose
  `InnerException` is the `OverflowException`
