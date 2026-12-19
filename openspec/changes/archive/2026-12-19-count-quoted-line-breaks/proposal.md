## Why

Line numbers ignore line breaks inside quoted fields. `IDataReader.GetLineNumber()`, `CsvConversionException.LineNumber`,
`MalformedCsvException.LineNumber` (and `MissingFieldCsvException`), the line numbers of a read report, the inspector's
anomalies, `netcsv validate`, the MCP server's `csv_preview` and the playground all come from one counter in the parser,
which advances once per record, comment line or empty line. After a record with a quoted line break every line number
is too low: in `1,x\n2,"two\nlines"\n3,y\n` the third record is reported on line 3, but an editor shows it on line 4.
The caveat is documented (docs/READING.md, docs/MCP.md, docs/ERRORS.md, the error-diagnostics spec, the mcp-server
design), but a line number that does not match the file is of little use for finding the row, which is what it is for.
Tests written before the fix (`PhysicalLineNumberTests`) confirm that every surface, including the malformed-CSV
exceptions, counts the same (wrong) way.

## What Changes

- Every reported line number is the physical line, from 1, where the record starts: header, empty and comment lines
  count, and so does each line break (`\n`; `\r\n` counts once) inside a quoted field, also an escaped one.
- Applies to `GetLineNumber()`, `CsvConversionException.LineNumber`, `MalformedCsvException.LineNumber` and
  `MissingFieldCsvException.LineNumber`, read-report rejection lines (across result sets), the inspector's
  `CsvInspection.Anomalies` and `FirstNonFittingLine`, and through these `netcsv validate`, `csv_preview` and the
  playground.
- `MalformedCsvException.ColumnNumber` stays the position from the start of the record.
- **Behaviour change** (no API change): line numbers after a quoted line break are higher than before. 7.0.0 is not
  released; noted under "Changed" in its release notes.

Non-goals:
- No column number per physical line.
- A lone `\r` (classic Mac OS) is not a line break for the parser, and does not count.
- No change to which records are read or to their values.

## Capabilities

### New Capabilities

### Modified Capabilities
- `error-diagnostics`: line numbers are the physical line where the record starts, on every surface.

## Impact

- Public API: none; values of `LineNumber` properties and `GetLineNumber()` change for input with quoted line breaks.
- Code: `Impl/CsvLineSliceBuilder.cs` (count, record start line), `Impl/CsvStateMachine.cs` (count in quoted runs and
  escapes; `LineNumber`), XML docs of the line number properties.
- Hot path: no change for unquoted fields; one vectorised `IndexOf('\n')` over each quoted run (design.md). To be
  benchmarked by the maintainer.
- Golden file: 27 entries change their error line numbers only (design.md).
- Docs: docs/READING.md, docs/MCP.md, docs/ERRORS.md, RELEASE_NOTES.md.
