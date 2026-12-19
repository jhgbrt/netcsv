## 1. Tests first

- [x] 1.1 `PhysicalLineNumberTests`: GetLineNumber (quoted `\n`, quoted `\r\n`, several breaks, escaped break, header,
      comments and empty lines, second result set), conversion errors (typed reading, data reader getter, in the
      record itself), `MalformedCsvException`, `MissingFieldCsvException`, read report (data reader, typed reading,
      second result set, after a skipped malformed line), a line skipped with `AdvanceToNextLine`, inspector
      anomalies and malformed quote, and an oracle with records around the 16384-character
      buffer refills (`\n` and `\r\n`); all fail before the fix
- [x] 1.2 Turn the tests that asserted the old count into tests of the new one: `LineNumberTests`,
      `ConversionErrorTests.LineNumber_QuotedLineBreak_IsCounted`
- [x] 1.3 Surfaces built on these: `PreviewToolTests.Preview_QuotedLineBreak_LinesAreWhereTheRowsStart`,
      `ValidateCommandTests.Validate_QuotedLineBreak_RejectionLineIsWhereTheRowStarts`,
      `CsvPlaygroundTests.LineNumbers_AreTheLinesTheLibraryReports`

## 2. Counting

- [x] 2.1 `CsvLineSliceBuilder`: count quoted line breaks, move the line past them in `PrepareNextLine`, record the
      start line in `ToLine`; `CsvStateMachine`: count in quoted runs and escapes, `LineNumber` from the record line
- [x] 2.2 Regenerate the affected `ParserV2Golden.txt` entries (error column only; line counts and hashes asserted
      unchanged); explain them in design.md
- [x] 2.3 XML docs of `MalformedCsvException.LineNumber`, `CsvConversionException.LineNumber`, `GetLineNumber()`

## 3. Docs and release

- [x] 3.1 Remove the caveat from docs/READING.md, docs/MCP.md, docs/ERRORS.md; note in the add-playground design;
      RELEASE_NOTES.md (7.0.0, Changed)
- [x] 3.2 `dotnet build Net.Code.Csv.slnx -c Release`, `dotnet test -c Release`, site build, `openspec validate --all`
- [x] 3.3 Benchmark (`CsvReaderBenchmark`) before and after, run by the coordinator: see below

## Benchmark result (CsvReaderBenchmark, NetCodeCsvV2, 10 000 rows; this change and its two siblings together, 8d91556 against fe78496)

Paired runs, one method at a time, head first; CsvHelper in the same runs as control (Sep varied by 25% between runs).

| Benchmark | Head | Base | Head ÷ CsvHelper | Base ÷ CsvHelper | Allocated base → head |
|---|---|---|---|---|---|
| IDataReader (no schema) | 2.407 ms | 3.196 ms | 0.48 | 0.46 | 214.50 → 214.52 KB |
| Typed records (schema) | 8.531 ms | 8.122 ms | 0.49 | 0.53 | 3.91 → 3.91 MB |
| No headers | 2.409 ms | 2.185 ms | 0.46 | 0.47 | 214.78 → 214.80 KB |

Every row of the benchmark input has a quoted field with a line break, so the extra `IndexOf('\n')` per quoted run is
exercised. Relative to the control, the differences are within the run-to-run noise (about 10%) in both directions.
