## Context

`ReadCsv` takes the dialect as separate parameters (`delimiter`, `quote`, `hasHeaders`, `cultureInfo`, ...).
`CsvLayout`, which groups them, is internal. Encoding detection already exists (`ReadCsv.DetectEncoding`, Ude). There
is no detection of the delimiter, header, separators or types. The parser (`CsvParser` + `CsvStateMachine`) is the
only parser and is covered by the golden-file tests.

## Goals / Non-Goals

**Goals:**
- Detect the dialect and the column types of the first `MaxRows` lines, with a confidence the caller can act on.
- Never throw on malformed input during inspection; report it.
- Produce a small text report that fits in an agent's context and that a person can check in seconds.
- Let the detected dialect be passed straight back to `ReadCsv`.

**Non-Goals:**
- Full-file statistics (that is `add-read-report`).
- Schema generation (that is `add-schema-export`).
- Any change to the parser or to reading without inspection.

## Decisions

**Detection runs the real parser on a buffered prefix.** Inspection reads up to `MaxRows` lines (and at most
`MaxBytes`, default 4 MiB) into memory once, then parses that buffer with each delimiter candidate. Reusing the parser
keeps quoting rules identical to reading. Alternative: a separate character-counting heuristic, as Python's `csv.Sniffer`
does; rejected because it disagrees with the parser on quoted fields, which is exactly where guessing goes wrong.

**Parsing for detection uses `MissingFieldAction.ReplaceByNull` and `QuotesInsideQuotedFieldAction.Ignore`, and
records errors instead of throwing.** Field-count differences and quote problems become anomalies. Strict mode is
run as a second pass over the same buffer only to locate malformed quotes.

**Type inference is a fixed lattice with a 95% threshold.** Boolean < Int32 < Int64 < Decimal < Double, and DateTime,
Guid, String; a column takes the narrowest type that at least 95% of its non-empty values fit, String if none. The
values that do not fit are counted and reported as anomalies, so one `n/a` among numbers is shown as a problem in the
data instead of turning the column into text. Requiring 100% was rejected for that reason. Double is chosen over Decimal only for exponent
notation or values beyond decimal's range. Boolean accepts `true/false` (any case) only; `0/1` stays Int32, because
guessing yes/no/ja/nee vocabularies is out of scope.

**Separators are evidence-based, not culture-based.** The result carries a `CultureInfo` built by cloning the invariant
culture and setting the detected decimal and group separators and date pattern. Mapping evidence to a named culture
would be a guess presented as a fact.

**Confidence is three levels (High, Medium, Low), plus Given for values the caller fixed, not a number.** A float
invites false precision; the levels have fixed, documented rules in the spec.

**`CsvDialect` is a new public record, not a public `CsvLayout`.** `CsvLayout` also carries the schema and would expose
`OneOf`; `CsvDialect` holds only what detection finds (encoding, delimiter, quote, escape, comment, header, culture)
and maps to a `CsvLayout` internally. The new `ReadCsv` overloads take `(input, CsvDialect, CsvSchema schema = null,
CsvBehaviour behaviour = null)`.

**Streams.** `InspectStream` consumes the prefix it reads; the caller must reopen or rewind the stream before reading.
For seekable streams the inspector rewinds to the start position itself. `InspectFile` opens its own stream.

**Row count.** When sampling stops early on a file, the report gives an estimate from the file length and the average
sampled line length, labelled as an estimate. Counting exactly is left to the read report.

## Risks / Trade-offs

- [A file whose first 10 000 lines differ from the rest (late anomalies, type changes)] → the report always states how
  much was sampled; `MaxRows` is configurable; the read report covers the full file.
- [Header detection is wrong for all-text files with a header-like first row] → the rule is documented and the
  confidence is Medium in that case; callers can override `HasHeaders` on the dialect (`with { HasHeaders = false }`).
- [Memory: the prefix is buffered] → capped by `MaxBytes`.
- [Inspection on an untrusted, huge single line] → `MaxBytes` caps it; the report says the cap was hit.

## Open Questions

- Should tab be preferred over comma on a tie (TSV files with commas in text)? Proposed: tie goes to the candidate with
  the higher field count, then the order comma, semicolon, tab, pipe.
