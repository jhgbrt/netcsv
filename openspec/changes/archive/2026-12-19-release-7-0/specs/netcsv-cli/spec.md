## MODIFIED Requirements

### Requirement: Schema command
`netcsv schema <file>` SHALL write a JSON schema contract for the file; with `--csharp <TypeName>` it SHALL write C#
record source instead. Output SHALL go to standard output, or to the path given with `--out`. It SHALL accept
`--json`, which has no effect, since its default output is already JSON.

#### Scenario: JSON contract
- **WHEN** `netcsv schema orders.csv --out orders.schema.json` runs on the semicolon file
- **THEN** the file contains `"netcsv-schema": 1`, a dialect with delimiter `;` and decimal separator `,`, and two
  columns: `Name` (String) and `Amount` (Decimal)

#### Scenario: C# record
- **WHEN** `netcsv schema orders.csv --csharp Order` runs on the semicolon file
- **THEN** standard output declares `public record Order(string Name, decimal Amount);`

#### Scenario: schema --json
- **WHEN** `netcsv schema data.csv --json` runs
- **THEN** it exits 0 and writes the same output as `netcsv schema data.csv`

### Requirement: Validate command
`netcsv validate <file> --schema <contract>` SHALL read the whole file with the contract's dialect and columns,
skipping and recording invalid rows, print the read report, and exit with code 0 when the file fits the contract and 1
when it does not: when at least one row was rejected, or when a column that is not nullable in the contract had an
empty value (such rows are read, not rejected, and counted per column). With `--json` it SHALL print the result as one
JSON object with `valid`, `rowsRead`, `rowsRejected`, `completed`, `rejections`, `emptyValues` and `columns`, the same
for the same file and contract on every run. Columns SHALL be matched to the header by name; a contract column missing
from the header SHALL exit with code 2. A value out of range for its column type SHALL be reported as a rejected row
(reason conversion, with its column, line and value). The file SHALL be streamed, not loaded.

#### Scenario: Clean file
- **WHEN** a file that matches its contract is validated
- **THEN** the report shows 0 rejected and the exit code is 0

#### Scenario: File with a bad value
- **WHEN** `Id,Age\n1,42\n2,abc\n3,7\n` is validated against a contract with `Age` as Int32
- **THEN** the report shows rows read 2, rejected 1, column `Age`, line 3, value `abc`, and the exit code is 1

#### Scenario: JSON output
- **WHEN** the same file is validated with `--json`
- **THEN** standard output is one JSON object with `valid` false, `rowsRead` 2, `rowsRejected` 1 and one rejection with
  `reason` `conversion`, `column` `Age`, `lines` `[3]` and `value` `abc`, and a second run prints the same text

#### Scenario: Decimal commas
- **WHEN** `Name;Amount\nJan;1.234,56\nPiet;12,00\n` is validated against a contract with delimiter `;`, decimal
  separator `,`, group separator `.` and `Amount` as Decimal
- **THEN** the exit code is 0 and column `Amount` has min `12.00` and max `1234.56`

#### Scenario: Empty value in a column that is not nullable
- **WHEN** `Id,Age\n1,\n2,7\n3,\n` is validated against a contract with `Age` as Int32, not nullable
- **THEN** the report shows rows read 3, rejected 0, and column `Age` with 2 empty values, and the exit code is 1

#### Scenario: Column missing from the header
- **WHEN** `Id,Years\n1,42\n` is validated against a contract with columns `Id` and `Age`
- **THEN** the exit code is 2 and standard error names column `Age`

#### Scenario: Value out of range
- **WHEN** `Id,Age\n1,42\n2,99999999999\n3,7\n` is validated against a contract with `Age` as Int32
- **THEN** the exit code is 1, the report shows rows read 2, rejected 1, and the rejection names column `Age`, line 3
  and value `99999999999`
