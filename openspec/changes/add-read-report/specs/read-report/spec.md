## ADDED Requirements

### Requirement: Count rows
A `CsvReadReport` passed to a read SHALL hold, once the reader is exhausted or disposed, the number of data rows read
successfully, the number rejected, and whether the input was read to the end.

#### Scenario: Clean file
- **WHEN** `Id,Amount\n1,10.5\n2,11.0\n` is read to the end with `hasHeaders: true` and a report
- **THEN** the report has RowsRead 2, RowsRejected 0 and Completed true

#### Scenario: Reader disposed early
- **WHEN** the same input is read with a report and the reader is disposed after the first row
- **THEN** the report has RowsRead 1 and Completed false

### Requirement: Skip invalid rows
With `CsvBehaviour.InvalidRowAction` set to `Skip`, the reader SHALL leave out a line that raises
`MalformedCsvException` or a row that raises `CsvConversionException`, continue with the next line, and record the
rejection when a report is given. With `Throw` (the default) the reader SHALL behave as before this change.

#### Scenario: One bad value
- **WHEN** `Id,Age\n1,42\n2,abc\n3,7\n` is read into `record Row(int Id, int Age)` with `Skip` and a report
- **THEN** the rows with Id 1 and 3 are returned, and the report has RowsRead 2, RowsRejected 1

#### Scenario: Default still throws
- **WHEN** the same input is read without setting `InvalidRowAction`
- **THEN** a `CsvConversionException` is thrown on line 3

### Requirement: Group rejections
The report SHALL group rejections by reason (missing field, malformed quote, conversion) and column, and for each
group keep the count, the first five line numbers, the first raw value and the hint, if any.

#### Scenario: Repeated conversion failures
- **WHEN** a file has the value `n/a` in column `Age` on lines 3, 8 and 12, read with `Skip` and a report
- **THEN** the report has one group for column `Age` with count 3, lines 3, 8, 12 and raw value `n/a`

### Requirement: Column statistics
For each column the report SHALL keep the counts of non-empty and empty values over the rows read, the minimum and
maximum for numeric, date and time columns, and the maximum length for text columns. Rejected rows SHALL NOT count.

#### Scenario: Decimal column
- **WHEN** a column `Amount` of type decimal with values `-12.50`, empty, `8431.00` is read with a report
- **THEN** its statistics are NonEmpty 2, Empty 1, Min -12.50, Max 8431.00

### Requirement: Text report
`CsvReadReport.ToString()` SHALL return a plain-text report with the counts, one line per rejection group and one line
per column. With the same input and options it SHALL be identical across runs.

#### Scenario: Report content
- **WHEN** the "One bad value" input has been read with `Skip` and a report
- **THEN** the text contains `rows read 2`, `rejected 1`, and a line naming column `Age`, line 3 and value `abc`

### Requirement: No cost without a report
Reading without a report and with `InvalidRowAction.Throw` SHALL allocate no more and take no measurably longer than
before the change.

#### Scenario: Benchmark
- **WHEN** `CsvReaderBenchmark` runs before and after the change
- **THEN** the mean time of each benchmark differs by less than its reported error margin and allocations are equal
