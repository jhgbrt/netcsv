## MODIFIED Requirements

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
