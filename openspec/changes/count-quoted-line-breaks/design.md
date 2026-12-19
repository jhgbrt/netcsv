## Context

`CsvLineSliceBuilder` keeps a `Location` (line, column). The line advanced only in `PrepareNextLine`, which runs once
after each record, empty line, comment line or skipped bad line. `LineEnumerator.LineNumber` was `Location.Line - 1`
after the record was emitted, and `MalformedCsvException` and `MissingFieldCsvException` take `Location` when they are
thrown. Every surface (data reader, typed reading, read report, inspector, tool, MCP server, playground) reads one of
these two. They therefore agreed with each other, but counted records and skipped lines, not physical lines.

The state machine never looks at a line break inside a quoted field one by one: `InsideQuotedField` searches for the
next quote (or escape) with `IndexOf`/`IndexOfAny` and passes the run before it to the builder whole, as a direct
slice into the reader buffer when it can. The only other place a quoted line break is seen is `Escaped`, which takes
the character after an escape character (`\` followed by a line break).

## Decisions

**Count line breaks where the quoted runs are handled.** `CsvLineSliceBuilder.CountLineBreaks(run)` counts `\n` in a
quoted run with an `IndexOf('\n')` loop (`MemoryExtensions.Count` is not in netstandard2.1). The state machine calls it
for both quoted-run branches of `InsideQuotedField` (the run up to the next quote or escape, and the rest of the buffer
when there is none) and in the unreachable no-quote branch; `Escaped` adds one when the escaped character is `\n`.
`\r\n` counts once; a lone `\r` is not a line break for the parser and does not count.

Rejected: adding `\n` to the `IndexOfAny` set of `InsideQuotedField`. It would split quoted runs at each line break,
so a field with a line break would lose its direct slice and be copied into the line buffer.

**The line stays at the start of the record.** The count goes into a separate `int` on the builder (not into
`Location`, which `SetCurrent` copies for every character). `PrepareNextLine` moves the line past the record and its
quoted line breaks (`Line + 1 + count`) and resets the count. While a record is parsed, `Location.Line` is therefore
the line where it starts, which is what `MalformedCsvException` and `MissingFieldCsvException` report.

**Record the start line once per record.** `ToLine` stores `Location.Line` in `RecordLine` before it prepares the next
line; `LineEnumerator.LineNumber` returns it. `Location.Line - 1` no longer works once a record spans several lines.
The parsers of later result sets count from 1 and the data reader adds the line of the separating empty line, as
before; since that line is now physical, so is the sum.

**Column numbers do not change.** `MalformedCsvException.ColumnNumber` stays the position from the start of the
record; only the line numbers change.

## Effect on the hot path and streaming

- Unquoted fields, delimiters, line ends, comments: no change.
- Quoted fields: one extra vectorised `IndexOf('\n')` pass over each quoted run, plus one more `IndexOf` per line break
  found. A quoted run is at most the rest of one reader buffer.
- Escaped characters: one comparison each.
- Per record: one `int` store in `ToLine`, and in `PrepareNextLine` an addition and a reset instead of the `with`
  expression. No allocations; `Location` keeps its size; nothing is buffered.

The coordinator benchmarks this change separately; no speed claim is made here. `CsvReaderBenchmark` exercises the new
pass: every generated row has a quoted description with a line break (and 30% of them doubled quotes).

## Effect on the golden file

`ParserV2Golden.txt` holds, per case, the line count, the error (if any) and a hash of the parsed fields. The entries
were regenerated with a throw-away test that wrote the fingerprints of all `fuzz:` and `skip:` cases, and merged by a
script that asserted for every entry that the line count and the hash did not change and replaced only the error
column. 27 of the 120 `fuzz:`/`skip:` entries changed; all 384 `boundary:` entries (no errors) and the other 93 entries
are unchanged. In every changed entry only line numbers moved, to higher values, because the fuzz alphabet holds quotes
and line feeds, so quoted fields with line breaks come before the error. Field and column numbers are unchanged.

| Entry | Before | After |
|---|---|---|
| `fuzz:3` | `MalformedCsvException 10,2,976` | `MalformedCsvException 11,2,976` |
| `fuzz:43` | `MalformedCsvException 24,3,520` | `MalformedCsvException 27,3,520` |
| `skip:0`, `skip:3`, `skip:4`, `skip:6`, `skip:9`, `skip:10`, `skip:12`, `skip:13`, `skip:14`, `skip:17`, `skip:20`, `skip:21`, `skip:23`, `skip:27`, `skip:34`, `skip:36`, `skip:37`, `skip:38`, `skip:40`, `skip:44`, `skip:47`, `skip:48`, `skip:53`, `skip:54`, `skip:55` | the first ten rejected lines as `line:field` | the same rejections, same count and fields, with the physical start lines |

The new line numbers of the `skip:` entries are what the code produces; hand-counted tests cover the same exits from
the skipped states (`ReadReport_AfterASkippedMalformedLine_CountsItsQuotedLineBreaks` for `SkipLine`,
`GetLineNumber_AfterALineSkippedWithAdvanceToNextLine_CountsItsQuotedLineBreaks` for `ParseError`).

For example `skip:0` went from `2:2;4:3;5:4;6:2;...` to `2:2;4:3;7:4;10:2;...`: the third rejected line is preceded by
two quoted line breaks, the fourth by three more. The `skip:` test's own property (up to the first bad line, `Skip`
returns what `Throw` returns) still holds.

## Risks / Trade-offs

- [Code that used `LineNumber` as a record index] → it never was one (comments and empty lines counted); the 7.0.0
  release notes describe the change.
- [Slower quoted fields] → one vectorised pass per quoted run; measured by the maintainer before release.
