## Why

Before reading an unknown CSV file, a caller (an agent or a person) has to guess the delimiter, the header, the
encoding, the number and date formats and the column types. Wrong guesses fail silently: a wrong delimiter gives one
column, or worse, `Jan;1.234,56` read with `,` gives `Name = "Jan;1.234"` and `Amount = 56` without an error, a wrong culture turns `1.234,56` into `1234` or a `FormatException`, and `03/04/2026` reads as either 3 April
or 4 March. Agents now make these guesses by reading the first lines of the file, which costs tokens and still goes
wrong. The library already detects the encoding; it should detect the rest and say how sure it is.

## What Changes

- New public API `CsvInspector` with `InspectFile`, `InspectStream` and `InspectString`. It reads a prefix of the
  input and returns a `CsvInspection`: the detected dialect (encoding, delimiter, quote, header, decimal and group
  separators, date format), a confidence for each, a profile per column (inferred type, empty count, examples) and the
  anomalies found (lines with the wrong field count, malformed quotes, values that do not fit the column's type).
- `CsvInspection.ToString()` returns a short, deterministic text report meant to be read by people and agents.
- New public record `CsvDialect` and `ReadCsv.FromFile/FromStream/FromString` overloads that take one, so a detected
  dialect can be used to read the file without copying its values into parameters.
- Not breaking: no existing signature or default changes.

Non-goals:
- No AI or LLM call inside the library; detection is deterministic and rule-based.
- No guessing of a named culture (such as `nl-BE`); the report states the separators and formats it saw.
- No change to the parser, its hot path or the golden file.
- No natural-language querying of CSV data.

## Capabilities

### New Capabilities
- `csv-inspection`: detecting the dialect, column types and anomalies of an unknown CSV input, and reading it with the
  detected dialect.

### Modified Capabilities

## Impact

- Public API: new `CsvInspector`, `CsvInspection`, `CsvDialect`, `CsvColumnProfile`, `CsvAnomaly`, `Confidence`
  types and three `ReadCsv` overloads (additive, minor version: 6.2.0).
- Code: new files under `Net.Code.Csv/` for the public types and `Net.Code.Csv/Impl/Inspection/` for detection. Reuses
  the existing encoding detection (Ude) and the parser; no new package dependency.
- Docs: new page `docs/INSPECTING.md` in the Guide section of `docs/site.json`; RELEASE_NOTES.md; README.
- Later changes build on this one: `add-schema-export`, `add-read-report`, `add-netcsv-cli`, `add-mcp-server`.
