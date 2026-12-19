# netcsv-cli Specification

## Purpose
TBD - created by archiving change add-netcsv-cli. Update Purpose after archive.
## Requirements
### Requirement: Inspect command
`netcsv inspect <file>` SHALL print the inspection text report of the file to standard output and exit with code 0.
With `--json` it SHALL print the inspection as one JSON object instead.

#### Scenario: Inspect a semicolon file
- **WHEN** `netcsv inspect orders.csv` runs on a file containing `Name;Amount\nJan;1.234,56\nPiet;12,00\n`
- **THEN** standard output contains the delimiter `;`, decimal `,` and column `Amount` as Decimal, and the exit code is 0

#### Scenario: JSON output
- **WHEN** `netcsv inspect orders.csv --json` runs on the same file
- **THEN** standard output is a single JSON object with `dialect.delimiter` = `";"` and a `columns` array of length 2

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

### Requirement: Schema contract format
The JSON contract SHALL contain `netcsv-schema` (the format version, 1), `dialect` (delimiter, quote, escape, comment,
hasHeaders, encoding, decimalSeparator, groupSeparator) and `columns` (name, type, nullable, format). Reading a
contract with an unknown version, an unknown type or an unknown property SHALL fail with exit code 2 and a message
naming the problem. A dialect property that is left out SHALL take the `CsvDialect` default.

#### Scenario: Unknown type
- **WHEN** a contract has a column `Id` with type `Integer`
- **THEN** reading it fails with a message naming column `Id` and type `Integer`

#### Scenario: Round trip
- **WHEN** a contract with every type name is mapped to a `CsvDialect` and a `CsvSchema` and back
- **THEN** the result serialises to the same JSON

#### Scenario: Unknown version
- **WHEN** `netcsv validate data.csv --schema s.json` runs with a contract whose `netcsv-schema` is 2
- **THEN** the exit code is 2 and standard error names the unsupported version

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

### Requirement: Overrides
`--delimiter`, `--encoding`, `--has-headers` and `--max-rows` SHALL override the detected or contracted values for the
`inspect` and `schema` commands; `validate` SHALL accept `--delimiter` and `--encoding` only to override the contract.

#### Scenario: Forced delimiter
- **WHEN** `netcsv inspect data.csv --delimiter "|"` runs
- **THEN** the report shows delimiter `|` and its confidence as `given`

#### Scenario: Contract delimiter overridden
- **WHEN** `Id;Age\n1;42\n2;7\n` is validated against a contract with delimiter `,` and `--delimiter ";"`
- **THEN** the exit code is 0; without the option the exit code is 2 because the header has no column `Age`

#### Scenario: Detection option on validate
- **WHEN** `netcsv validate data.csv --schema s.json --max-rows 10` runs
- **THEN** the exit code is 2 and standard error names `--max-rows`

### Requirement: Errors and exit codes
Usage errors, unreadable files and invalid contracts SHALL exit with code 2 and write a one-line message to standard
error; standard output SHALL then be empty.

#### Scenario: Usage error
- **WHEN** `netcsv inspect data.csv --colour` runs
- **THEN** the exit code is 2, standard error names `--colour` on one line, and standard output is empty

#### Scenario: Missing file
- **WHEN** `netcsv inspect missing.csv` runs and the file does not exist
- **THEN** the exit code is 2, standard error names the path, and standard output is empty

