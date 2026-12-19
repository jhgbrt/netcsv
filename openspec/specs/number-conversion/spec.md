# number-conversion Specification

## Purpose
TBD - created by archiving change fix-misplaced-group-separators. Update Purpose after archive.
## Requirements
### Requirement: Group separators only between groups of the culture's sizes
A Decimal, Double or Single conversion SHALL accept the culture's group separator only between digits in the integer
part, where the groups follow the culture's `NumberGroupSizes` (counted from the decimal separator, the last size
repeating, a final 0 meaning no more separators) and the first group has one digit up to its size and does not start
with 0, and SHALL throw `CsvConversionException` otherwise. When the group separator is a no-break space, a space
between digits counts as a group separator, as it does for .NET.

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

#### Scenario: Groups of three then two
- **WHEN** the values `1,00,000` and `12,34,567.5` are read as decimal with culture `hi-IN`
- **THEN** the values are 100000 and 1234567.5

#### Scenario: Western grouping in a culture that groups three then two
- **WHEN** the value `100,000` is read as decimal with culture `hi-IN`
- **THEN** a `FormatException` is thrown by the conversion (a `CsvConversionException` when read from a file)

#### Scenario: Misplaced separators with the invariant culture
- **WHEN** each of the values `1,5`, `1,2345`, `12,34,567`, `1,234,` and `1,,234` is read as decimal, double and
  single with the invariant culture
- **THEN** each conversion throws

#### Scenario: Leading zero before a group separator
- **WHEN** the value `0,125` is read as decimal with the invariant culture
- **THEN** the conversion throws (it is a decimal comma, not 125)

#### Scenario: Ambiguous grouping still reads
- **WHEN** the value `1,234` is read as decimal with the invariant culture
- **THEN** the value is 1234

### Requirement: No measurable cost for well-formed numbers
The shape check SHALL NOT allocate for a value it accepts, and reading numeric columns SHALL take no measurably longer
than before the change.

#### Scenario: Benchmark
- **WHEN** `CsvReaderBenchmark` runs before and after the change
- **THEN** the typed-records mean differs by less than its reported error margin and allocations are equal

