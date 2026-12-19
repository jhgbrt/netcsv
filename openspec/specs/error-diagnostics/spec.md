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
and the culture's decimal separator is `.`.

#### Scenario: Decimal comma with the invariant culture
- **WHEN** `Name;Amount\nJan;1.234,56\n` is read with delimiter `;` into `record Row(string Name, decimal Amount)`
  with the invariant culture
- **THEN** the exception's Hint mentions decimal separator `,` and the culture's `.`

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
that character converts to the target type or is empty, with at least one part not empty. The decimal-comma rule is
tried first.

#### Scenario: Semicolon file read with comma
- **WHEN** `a;b\n1;2\n` is read into `record Row(int a, int b)` with the default delimiter `,` and `hasHeaders: true`
- **THEN** a `CsvConversionException` is thrown for raw value `1;2` and its Hint names `;` as the likely delimiter

### Requirement: No cost on the success path
Hint computation SHALL run only after a conversion has failed. Reading valid input SHALL allocate no more and take
no measurably longer than before the change.

#### Scenario: Benchmark
- **WHEN** `CsvReaderBenchmark` runs before and after the change
- **THEN** the mean time of each benchmark differs by less than its reported error margin and allocations are equal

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

