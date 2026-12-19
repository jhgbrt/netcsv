## ADDED Requirements

### Requirement: Line numbers are physical lines
Every line number the library reports SHALL be the physical line, counting from 1, where the record starts: header,
empty and comment lines count, and each line break inside a quoted field counts (`\r\n` once, an escaped line break
too). This SHALL hold for `MalformedCsvException.LineNumber` and `MissingFieldCsvException.LineNumber`,
`CsvConversionException.LineNumber`, `GetLineNumber()`, the line numbers of a `CsvReadReport` (across result sets) and
the line numbers of `CsvInspection.Anomalies`. Counting SHALL NOT add work for unquoted fields.

#### Scenario: Conversion error after a quoted line break
- **WHEN** `Id,Note,Age\n1,"x\ny",42\n2,z,abc\n` is read with `hasHeaders: true` into
  `record Row(int Id, string Note, int Age)`
- **THEN** a `CsvConversionException` is thrown with LineNumber 4

#### Scenario: Conversion error in a record with a quoted line break
- **WHEN** `Id,Note,Age\n1,"x\ny",abc\n` is read the same way
- **THEN** a `CsvConversionException` is thrown with LineNumber 2, the line where the record starts

#### Scenario: Malformed quote after a quoted line break
- **WHEN** `a,b\n"x\ny",1\n"bad"q,2\n` is read as an `IDataReader` with `hasHeaders: true` and
  `QuotesInsideQuotedFieldAction.ThrowException`
- **THEN** a `MalformedCsvException` is thrown with LineNumber 4

#### Scenario: Missing field after a quoted line break
- **WHEN** `a,b\n"x\ny",1\n3\n` is read as an `IDataReader` with `hasHeaders: true`
- **THEN** a `MissingFieldCsvException` is thrown with LineNumber 4

#### Scenario: Read report
- **WHEN** `Id,Note,Age\n1,"x\ny",42\n2\n3,"p\nq",abc\n4,z,7\n` is read as an `IDataReader` with `hasHeaders: true`,
  the schema of `Row`, `MissingFieldAction.ParseError`, `InvalidRowAction.Skip` and a report
- **THEN** the missing-field rejection has line 4 and the conversion rejection has line 5

#### Scenario: Second result set
- **WHEN** `a,b\n"1\n1",2\n\nc,d\n3\n` is read with `hasHeaders: true`, `EmptyLineAction.NextResult`,
  `MissingFieldAction.ParseError`, `InvalidRowAction.Skip` and a report
- **THEN** the rejection has line 6

#### Scenario: After a skipped malformed line
- **WHEN** `a,b\n1,"x\ny"q\n2,"p\nq"\n3\n4,5\n` is read with `hasHeaders: true`,
  `QuotesInsideQuotedFieldAction.ThrowException`, `MissingFieldAction.ParseError`, `InvalidRowAction.Skip` and a report
- **THEN** `GetLineNumber()` returns 4 and 7, the malformed-quote rejection has line 2 and the missing-field rejection
  line 6

#### Scenario: After a line skipped with AdvanceToNextLine
- **WHEN** `a,b\n1,"x\ny"q\n2,"p\nq"\n4,5\n` is read with `hasHeaders: true` and
  `QuotesInsideQuotedFieldAction.AdvanceToNextLine`
- **THEN** `GetLineNumber()` returns 4 and 6

#### Scenario: Inspector anomalies
- **WHEN** `Id,Note,Age\n1,"x\ny",42\n2,z\n3,w,abc\n` followed by 40 lines `<i>,n,<i>` is inspected with
  `HasHeaders = true`
- **THEN** the field-count anomaly is on line 4 and the type mismatch on line 5

#### Scenario: Preview and validate
- **WHEN** `Id,Note\n1,"two\nlines"\n2,plain\n` is previewed with `csv_preview`, or `Id,Age\n"1\nb",42\n2,abc\n` is
  validated with `netcsv validate --json`
- **THEN** the preview rows have lines 2 and 4, and the rejection has lines `[4]`

## MODIFIED Requirements

### Requirement: Line number of the current record
`IDataReader.GetLineNumber()` (an extension method in the `Net.Code.Csv` namespace) SHALL return, for a reader
created by `ReadCsv` and positioned on a record, the line number where that record starts, counted like
`CsvConversionException.LineNumber`: from 1, counting header, empty and comment lines and the line breaks inside
quoted fields. For a reader not created by `ReadCsv` it SHALL throw `ArgumentException`.

#### Scenario: Header, empty and comment lines
- **WHEN** `a,b\n1,2\n\n# note\n3,4\n` is read with `hasHeaders: true`
- **THEN** `GetLineNumber()` returns 2 on the first record and 5 on the second

#### Scenario: Quoted line breaks
- **WHEN** `1,x\n2,"two\nlines"\n3,y\n` is read without headers
- **THEN** `GetLineNumber()` returns 1, 2 and 4

#### Scenario: Quoted CRLF and escaped line break
- **WHEN** `1,"a\r\nb"\r\n2,c\r\n` is read, or `1,"a\<LF>b"\n2,c\n` with escape `\`
- **THEN** `GetLineNumber()` returns 1 and 3

#### Scenario: Records across the reader's buffer
- **WHEN** records with quoted line breaks, empty lines and comment lines are read with the quoted line breaks around
  the reader's buffer refills (16384 characters), with `\n` and with `\r\n`
- **THEN** `GetLineNumber()` returns the line each record was written on

#### Scenario: Another reader
- **WHEN** `GetLineNumber()` is called on a `DataTableReader`
- **THEN** an `ArgumentException` is thrown
