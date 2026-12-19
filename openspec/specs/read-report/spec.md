# read-report Specification

## Purpose
TBD - created by archiving change add-read-report. Update Purpose after archive.
## Requirements
### Requirement: Count rows
A `CsvReadReport` passed to a read SHALL hold, once the reader is exhausted or disposed, the number of data rows read
successfully, the number rejected, and whether the input was read to the end. For typed reading, which reads only the
first result set, the end of that result set counts as the end. A read that throws SHALL leave Completed false.

#### Scenario: Clean file
- **WHEN** `Id,Amount\n1,10.5\n2,11.0\n` is read to the end with `hasHeaders: true` and a report
- **THEN** the report has RowsRead 2, RowsRejected 0 and Completed true

#### Scenario: Reader disposed early
- **WHEN** the same input is read with a report and the reader is disposed after the first row
- **THEN** the report has RowsRead 1 and Completed false

#### Scenario: Typed reading with several result sets
- **WHEN** `Id,Amount
1,2

X
y
` is read into `record Payment(int Id, decimal? Amount)` with
  `EmptyLineAction.NextResult` and a report, to the end of the enumeration
- **THEN** one record is returned and the report has RowsRead 1 and Completed true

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

### Requirement: Group rejections
The report SHALL group rejections by reason (missing field, malformed quote, conversion) and column, in the order the
groups are first seen, and for each group keep the count, the first five line numbers, the first raw value and the
hint, if any. Line numbers SHALL count across result sets. For a parse error the raw value SHALL be the bad line up to
where the parser stopped.

#### Scenario: Repeated conversion failures
- **WHEN** a file has the value `n/a` in column `Age` on lines 3, 8 and 12, read with `Skip` and a report
- **THEN** the report has one group for column `Age` with count 3, lines 3, 8, 12 and raw value `n/a`

### Requirement: Column statistics
For each column the report SHALL keep the counts of non-empty and empty values over the rows read, the minimum and
maximum for numeric, date and time columns, and the maximum length for text columns. Rejected rows SHALL NOT count.
Without a schema every column SHALL be text. Each result set SHALL have its own columns, marked with its index.

#### Scenario: Decimal column
- **WHEN** a column `Amount` of type decimal with values `-12.50`, empty, `8431.00` is read with a report
- **THEN** its statistics are NonEmpty 2, Empty 1, Min -12.50, Max 8431.00

#### Scenario: No schema
- **WHEN** the same column is read as an `IDataReader` without a schema
- **THEN** its type is `string`, NonEmpty 2, Empty 1, MaxLength 7, and Min is null

#### Scenario: Several result sets
- **WHEN** `a,b\n1,2\n\nc\nxyz\n` is read with `hasHeaders: true`, `EmptyLineAction.NextResult` and a report
- **THEN** the report has columns `a` and `b` in result set 0 and `c` in result set 1

### Requirement: Text report
`CsvReadReport.ToString()` SHALL return a plain-text report with the counts, one line per rejection group and one line
per column. With the same input and options it SHALL be identical across runs.

#### Scenario: Report content
- **WHEN** the "One bad value" input has been read with `Skip` and a report
- **THEN** the text contains `rows read 2`, `rejected 1`, and a line naming column `Age`, line 3 and value `abc`

### Requirement: No cost without a report
Reading without a report and with `InvalidRowAction.Throw` SHALL take no measurably longer than before the change,
and SHALL allocate no more per row; a fixed cost per reader, independent of the row count, is allowed.

#### Scenario: Benchmark
- **WHEN** `CsvReaderBenchmark` runs before and after the change
- **THEN** the mean time of each benchmark differs by less than its reported error margin, and allocations differ by
  no more than a fixed amount that does not depend on the number of rows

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

