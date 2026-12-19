## ADDED Requirements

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

## MODIFIED Requirements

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
