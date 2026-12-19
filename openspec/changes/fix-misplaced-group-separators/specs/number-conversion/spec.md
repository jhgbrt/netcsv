## ADDED Requirements

### Requirement: Group separators only between groups of three digits
A Decimal, Double or Single conversion SHALL accept the culture's group separator only between groups of exactly three
digits in the integer part, after a first group of one to three digits, and SHALL throw `CsvConversionException`
otherwise.

#### Scenario: Comma decimal read with the invariant culture
- **WHEN** `Name;Amount\nJan;12,5\n` is read with delimiter `;` into `record Row(string Name, decimal Amount)` with the
  invariant culture
- **THEN** a `CsvConversionException` is thrown for raw value `12,5`, and its Hint names the decimal separator `,`

#### Scenario: Correct grouping still reads
- **WHEN** the value `"1,234,567.5"` is read as decimal with the invariant culture
- **THEN** the value is 1234567.5

#### Scenario: Value without separators
- **WHEN** the value `1234.5` is read as double with the invariant culture
- **THEN** the value is 1234.5

#### Scenario: Grouping in another culture
- **WHEN** the value `1.234,5` is read as decimal with culture `nl-BE`
- **THEN** the value is 1234.5

### Requirement: No measurable cost for well-formed numbers
The shape check SHALL NOT allocate, and reading numeric columns SHALL take no measurably longer than before the change.

#### Scenario: Benchmark
- **WHEN** `CsvReaderBenchmark` runs before and after the change
- **THEN** the typed-records mean differs by less than its reported error margin and allocations are equal
