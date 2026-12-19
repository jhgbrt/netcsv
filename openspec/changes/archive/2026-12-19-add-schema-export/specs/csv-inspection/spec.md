## MODIFIED Requirements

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
