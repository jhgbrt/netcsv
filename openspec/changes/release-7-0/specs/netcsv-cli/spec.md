## ADDED Requirements

### Requirement: Every command accepts --json
`inspect`, `schema` and `validate` SHALL accept `--json`; on `schema`, whose default output is already JSON, it SHALL
have no effect.

#### Scenario: schema --json
- **WHEN** `netcsv schema data.csv --json` runs
- **THEN** it exits 0 and writes the same output as `netcsv schema data.csv`

### Requirement: validate reports out-of-range values as rejected rows
`netcsv validate` SHALL report a value out of range for its contract type as a rejected row and exit 1.

#### Scenario: Overflow in validate
- **WHEN** a file has `99999999999` in a column whose contract type is Int32
- **THEN** `netcsv validate` exits 1 and the rejection names the column and the line
