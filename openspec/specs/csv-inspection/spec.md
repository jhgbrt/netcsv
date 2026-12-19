# csv-inspection Specification

## Purpose
TBD - created by archiving change add-csv-inspect. Update Purpose after archive.
## Requirements
### Requirement: Detect the delimiter
The inspector SHALL choose the delimiter from comma, semicolon, tab and pipe as the candidate for which the sampled
lines, parsed with quoting, have the most consistent field count greater than one. On a tie it SHALL prefer the
candidate that yields more number- or date-like fields, then the one that occurs fewer times between two digits, then
the one with more fields. It SHALL report the confidence as High when every sampled line has the same field count,
Medium when at least 95% do or when a tie had to be broken, and Low otherwise.

#### Scenario: Semicolon-separated file
- **WHEN** the input is `Name;Amount\nJan;1.234,56\nPiet;12,00\n`
- **THEN** the detected delimiter is `;` with confidence High

#### Scenario: Decimal comma without a header
- **WHEN** the input is `Jan;1.234,56\nPiet;12,00\n`, which also splits into two fields on `,`
- **THEN** the detected delimiter is `;` with confidence Medium

#### Scenario: Delimiter inside quoted fields is ignored
- **WHEN** the input is `a,b\n"x;y",1\n"z;w",2\n`
- **THEN** the detected delimiter is `,`

#### Scenario: Single-column input
- **WHEN** the input is `Name\nJan\nPiet\n`
- **THEN** the inspection reports one column, delimiter `,` (the default) and delimiter confidence Low

### Requirement: Detect the header
The inspector SHALL report that the first line is a header when, for at least one column, the first-line value does
not match the type inferred from the other sampled lines, or when all sampled columns are text and the first-line
values are distinct and none of them repeats in the column's later values.

#### Scenario: Header above numeric data
- **WHEN** the input is `Id,Amount\n1,10.5\n2,11.0\n`
- **THEN** HasHeaders is true and the columns are named `Id` and `Amount`

#### Scenario: No header
- **WHEN** the input is `1,10.5\n2,11.0\n`
- **THEN** HasHeaders is false and the columns are named `Column0` and `Column1`

### Requirement: Detect number separators
The inspector SHALL report the decimal and group separators used by numeric columns. A value such as `1.234,56`
SHALL be evidence for decimal `,` and group `.`. A value that fits both readings, such as `1.234`, SHALL NOT decide
the separators on its own. When the evidence conflicts or is only ambiguous, the inspector SHALL report confidence Low
and keep the invariant separators.

#### Scenario: Decimal comma
- **WHEN** the input is `Name;Amount\nJan;1.234,56\nPiet;12,00\n`
- **THEN** the decimal separator is `,`, the group separator is `.`, and column `Amount` is inferred as decimal

#### Scenario: Ambiguous values only
- **WHEN** the input is `Amount\n1.234\n5.678\n`
- **THEN** the number-separator confidence is Low and the report names the values as ambiguous

### Requirement: Detect date formats
The inspector SHALL infer a date format per column from the patterns `yyyy-MM-dd`, `dd/MM/yyyy`, `MM/dd/yyyy`,
`dd.MM.yyyy` and `dd-MM-yyyy`, with an optional time part. Day-first and month-first SHALL be decided only by a value
whose first or second component is greater than 12. When no value decides it, the format SHALL be reported with
confidence Low and both readings named.

#### Scenario: Unambiguous day-first dates
- **WHEN** a column contains `03/04/2026` and `25/12/2026`
- **THEN** the column is inferred as DateTime with format `dd/MM/yyyy` and confidence High

#### Scenario: Ambiguous dates
- **WHEN** a column contains only `03/04/2026` and `05/06/2026`
- **THEN** the format confidence is Low and the report names both `dd/MM/yyyy` and `MM/dd/yyyy`

### Requirement: Profile each column
For each column the inspector SHALL report the name, the inferred type, the number of values that do not fit it,
the line of the first value that does not fit, whether empty values occur, the number of empty values, and up to three
distinct example values. The type SHALL be Boolean when at least 95% of the non-empty sampled values are `true` or
`false`; otherwise the narrowest of Int32, Int64, Decimal and Double among those that fit the most values, when that
is at least 95%; otherwise DateTime, then Guid, on the same 95% rule; otherwise String. A value SHALL fit a numeric
type only when it has the shape of a number in the detected culture: no leading zero before other digits, and group
separators only between groups of three digits.

#### Scenario: Nullable integer column
- **WHEN** a column contains `1`, empty, `3`
- **THEN** the inferred type is Int32, AllowNull is true, the empty count is 1 and the non-fitting count is 0

#### Scenario: Integers with one decimal
- **WHEN** a column contains 99 integers and `2.5`
- **THEN** the inferred type is Decimal and the non-fitting count is 0

#### Scenario: Codes with leading zeros
- **WHEN** a column contains `0123` and `0456`
- **THEN** the inferred type is String

#### Scenario: Conflicting separators
- **WHEN** the input is `A;B\n1,5;2.5\n12,00;3.5\n`
- **THEN** column `A` is String, not a number read as 15 or 1200

#### Scenario: Too many outliers
- **WHEN** a column contains 90 integers and 10 values `n/a`
- **THEN** the inferred type is String

#### Scenario: First non-fitting line beyond the anomaly limit
- **WHEN** column `A` has non-integer values on lines 2 to 31 and column `B` has 999 integers and `y` on line 901
- **THEN** `Anomalies` holds 20 entries, none for `B`, and `FirstNonFittingLine` is 2 for `A` and 901 for `B`

### Requirement: Report anomalies
The inspector SHALL report, with the line number, each sampled line whose field count differs from the most common
count, the first malformed quoted field, and each value that does not fit a type that at least 95% of the column's values
fit. It SHALL report at most 20 anomalies and the total count found. Inspection SHALL NOT throw on malformed input.

#### Scenario: Line with an extra field
- **WHEN** the input is `a;b\n1;2\n3;4;5\n6;7\n`
- **THEN** the inspection reports one anomaly on line 3: 3 fields, expected 2

#### Scenario: One value breaks a numeric column
- **WHEN** a column has 99 integer values and the value `n/a` on line 57
- **THEN** the column is inferred as Int32 and an anomaly is reported on line 57 for value `n/a`

### Requirement: Caller overrides
`InspectOptions` SHALL let the caller fix the delimiter, the header setting and the encoding. A fixed value SHALL be
used as given, reported with confidence Given, and the rest SHALL be detected with that value in place.

#### Scenario: Fixed delimiter
- **WHEN** `a|b\n1|2\n` is inspected with the delimiter fixed to `|`
- **THEN** the delimiter is `|` with confidence Given, and two Int32 columns are reported

### Requirement: Bounded, deterministic sampling
The inspector SHALL read at most `MaxRows` data lines (default 10 000) from the start of the input and SHALL report
how many it read and whether it stopped before the end. The same input and options SHALL always give the same result
and the same text report.

#### Scenario: Large file
- **WHEN** a file with 1 000 000 lines is inspected with default options
- **THEN** 10 000 lines are sampled and the inspection reports that it did not reach the end of the file

### Requirement: Text report
`CsvInspection.ToString()` SHALL return a plain-text report with the dialect and confidences, one line per column and
the anomalies, without the sampled data beyond the example values. For a file with 50 columns or fewer it SHALL be
at most 80 lines.

#### Scenario: Report content
- **WHEN** `Name;Amount\nJan;1.234,56\nPiet;12,00\n` is inspected
- **THEN** the report contains the delimiter `;`, decimal `,`, column `Amount` with type Decimal, and no anomalies

### Requirement: Read with a detected dialect
`ReadCsv.FromFile`, `FromStream` and `FromString` SHALL have overloads that take a `CsvDialect` as the first
parameter and read the input with its delimiter, quote, escape, comment, header setting, encoding and number and date
culture. Existing calls SHALL compile and behave as before.

#### Scenario: Round trip
- **WHEN** `Name;Amount\nJan;1.234,56\n` is inspected and read with `ReadCsv.FromString<Row>(inspection.Dialect, input)`,
  where `Row` is `record Row(string Name, decimal Amount)`
- **THEN** the first record has `Name` = `Jan` and `Amount` = 1234.56m

