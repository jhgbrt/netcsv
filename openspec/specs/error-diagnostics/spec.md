# error-diagnostics Specification

## Purpose
TBD - created by archiving change add-error-diagnostics. Update Purpose after archive.
## Requirements
### Requirement: Conversion errors carry their context
The reader SHALL throw `CsvConversionException`, which derives from `FormatException`, when a field cannot be
converted to its target type with a `FormatException`, or with an `OverflowException` because the value is out of
range for the type, during typed reading (the generic `ReadCsv` methods, `AsEnumerable<T>()` and
`AsEnumerable(Type)` over a data reader) or through the data reader's typed getters, `GetValue`, `GetValues` or
indexers (with or without a schema). It carries the line number (from 1, counted like
`MalformedCsvException.LineNumber`), the field number (the field's position in the line, from 0), the column name, the
raw value, the target type, the format (if any), the culture name (null when the conversion is a function supplied by
the caller), and the original exception as `InnerException`. The message SHALL contain the line, the column name, the
raw value and the target type.

#### Scenario: Integer column with text
- **WHEN** `Id,Age\n1,42\n2,abc\n` is read with `hasHeaders: true` into `record Row(int Id, int Age)`
- **THEN** a `CsvConversionException` is thrown with LineNumber 3, FieldNumber 1, ColumnName `Age`, RawValue `abc`
  and TargetType `Int32`

#### Scenario: Existing catch blocks keep working
- **WHEN** the same input is read inside `try { ... } catch (FormatException) { ... }`
- **THEN** the catch block handles the exception

#### Scenario: Data reader getter
- **WHEN** `Id,Age\n1,42\n2,abc\n` is read with `hasHeaders: true` as an `IDataReader`, and `GetInt32(1)` is called on the
  second record
- **THEN** a `CsvConversionException` is thrown with LineNumber 3, FieldNumber 1, ColumnName `Age` and RawValue `abc`

#### Scenario: Value out of range
- **WHEN** `Id,Age\n1,99999999999\n` is read with `hasHeaders: true` into `record Row(int Id, int Age)`
- **THEN** a `CsvConversionException` is thrown with LineNumber 2, FieldNumber 1, ColumnName `Age`, RawValue
  `99999999999` and TargetType `Int32`, and its `InnerException` is an `OverflowException`

#### Scenario: Value out of range in a data reader getter
- **WHEN** the same input is read as an `IDataReader`, with or without the schema of `Row`, and `GetInt32(1)` is called
  on the first record
- **THEN** a `CsvConversionException` is thrown with LineNumber 2 and ColumnName `Age`, whose `InnerException` is an
  `OverflowException`

### Requirement: Hint for a decimal comma
The exception SHALL have a hint saying that the value uses `,` as decimal separator and the culture uses `.`, when a
decimal, double or single conversion fails, the raw value matches `^-?\d{1,3}(\.\d{3})*,\d+$` or `^-?\d+,\d+$`,
the culture's decimal separator is `.`, and the digit-grouping rule gives no hint.

#### Scenario: Decimal comma with the invariant culture
- **WHEN** `Name;Amount\nJan;1.234,56\n` is read with delimiter `;` into `record Row(string Name, decimal Amount)`
  with the invariant culture
- **THEN** the exception's Hint mentions decimal separator `,` and the culture's `.`

#### Scenario: Decimal comma with hi-IN
- **WHEN** `12,5` is read as decimal with culture `hi-IN`
- **THEN** the Hint mentions decimal separator `,`

### Requirement: Hint for day-first dates
The exception SHALL have a hint that the value looks day-first, naming the format `dd/MM/yyyy` (with the separator
used), when a DateTime conversion fails, the raw value has the form `a/b/yyyy` (or with `.` or `-`), the first number
is greater than 12 and at most 31, the second number is from 1 to 12, and the format (or, without a format, the
culture's short date pattern) is month-first: the month comes before both the day and the year.

#### Scenario: 25/12/2026 with a US-style format
- **WHEN** `25/12/2026` is converted with `[CsvFormat("MM/dd/yyyy")]`
- **THEN** the Hint names `dd/MM/yyyy`

### Requirement: Hint for Boolean words
The exception SHALL have a hint suggesting a `[CsvFormat("<true>|<false>")]` attribute with the matching pair, when
a Boolean conversion without a format fails on one of `yes`, `no`, `y`, `n`, `ja`, `nee`, `oui`, `non`, `0`, `1`
(any case).

#### Scenario: ja/nee
- **WHEN** the value `ja` is converted to Boolean without a format
- **THEN** the Hint suggests `[CsvFormat("ja|nee")]`

### Requirement: Hint for a wrong delimiter
The exception SHALL have a hint naming the likely delimiter when a conversion to a non-string type fails and the
raw value contains `;`, a tab, `|` or `,` other than the configured delimiter, and every part of the value split on
that character converts to the target type or is empty, with at least one part not empty. The digit-grouping and
decimal-comma rules are tried first.

#### Scenario: Semicolon file read with comma
- **WHEN** `a;b\n1;2\n` is read into `record Row(int a, int b)` with the default delimiter `,` and `hasHeaders: true`
- **THEN** a `CsvConversionException` is thrown for raw value `1;2` and its Hint names `;` as the likely delimiter

#### Scenario: Comma-separated values that are no grouping
- **WHEN** the value `1,2,3` is read as decimal with the invariant culture and delimiter `;`
- **THEN** the Hint names `,` as the likely delimiter

### Requirement: No cost on the success path
Hint computation SHALL run only after a conversion has failed. Reading valid input SHALL allocate no more and take
no measurably longer than before the change.

#### Scenario: Benchmark
- **WHEN** `CsvReaderBenchmark` runs before and after the change
- **THEN** the mean time of each benchmark differs by less than its reported error margin and allocations are equal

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

### Requirement: Hint for another digit grouping
The exception SHALL have a hint naming the value's grouping and the culture's grouping, and suggesting a culture that
groups like the value, when a decimal, double or single conversion fails, the culture's group separator is `,` and its
decimal separator is `.`, the value contains `,` in a grouping that is not valid for the culture's group sizes, and
the value is a number whose grouping is valid for groups of 3 (suggesting the invariant culture) or for groups of 3
then 2 (suggesting `hi-IN`), whichever differs from the culture's sizes. This rule SHALL be tried before the
decimal-comma and wrong-delimiter rules.

#### Scenario: Western grouping read with hi-IN
- **WHEN** `Name;Amount\nJan;100,000\n` is read with delimiter `;` into `record Row(string Name, decimal Amount)` with
  culture `hi-IN`, or the same input with delimiter `,` and the value quoted
- **THEN** the exception's Hint is `The value has groups of 3 digits, but culture 'hi-IN' uses groups of 3, then 2
  digits; read it with a culture that uses groups of 3 digits, such as cultureInfo: CultureInfo.InvariantCulture.`

#### Scenario: Several western groups read with hi-IN
- **WHEN** the values `1,000,000` and `-123,456.5` are read the same way with culture `hi-IN`, with delimiter `;` or
  `,`
- **THEN** each exception has the same Hint, not a wrong-delimiter hint

#### Scenario: Indian grouping read with the invariant culture
- **WHEN** the values `1,00,000` and `12,34,567` are read the same way with the invariant culture, with delimiter `;`
  or `,`
- **THEN** each exception's Hint is `The value has groups of 3, then 2 digits, but the invariant culture uses groups of
  3 digits; read it with a culture that uses groups of 3, then 2 digits, such as cultureInfo: new
  CultureInfo("hi-IN").`

#### Scenario: Data reader and read report
- **WHEN** the same inputs are read as an `IDataReader` with a schema and `GetDecimal` is called, or read with
  `InvalidRowAction.Skip` and a report
- **THEN** the exception's Hint, or the rejection's Hint, is the same

#### Scenario: Not a grouping
- **WHEN** `12,5` or `0,125` is read as decimal with `hi-IN`, or `1,2,3`, `1,234`, `1.234,56` or `1,00,000x` with the
  invariant culture, or `100,000` as `int` with `hi-IN`
- **THEN** the digit-grouping rule gives no hint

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

