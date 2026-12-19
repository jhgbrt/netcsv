## ADDED Requirements

### Requirement: Out-of-range values are rejected under Skip
With `InvalidRowAction.Skip`, a value that does not fit the range of its column type SHALL reject its row with reason
`Conversion`, its column name, line number and raw value, instead of ending the read with an `OverflowException`.

#### Scenario: Int32 overflow skipped
- **WHEN** `A;B\n1;x\n99999999999;y\n3;z\n` is read with delimiter `;` into `record Row(int A, string B)` with Skip and
  a report
- **THEN** two rows are returned, `RowsRejected` is 1, and the rejection has column `A`, line 3 and raw value
  `99999999999`

#### Scenario: Overflow still throws by default
- **WHEN** the same input is read with `InvalidRowAction.Throw`
- **THEN** reading the second data row throws
