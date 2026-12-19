## Context

The maintainer decided on 2026-12-19 that breaking changes ship as a major version rather than behind opt-in switches.
Items collected during the agentic-netcsv work: the parser-kind API kept as an `[Obsolete]` no-op since 6.0; the
read-report open question on overflow; the CLI's refusal of `schema --json`.

## Goals / Non-Goals

**Goals:** remove the listed compromises; one version, 7.0.0, for library and tool; release notes that list every
break.

**Non-Goals:** a general API review.

## Decisions

**Overflow becomes a conversion rejection.** The typed path already diagnoses the failing field after an exception;
`OverflowException` is caught next to `FormatException` on the Skip path and reported through the same
`CsvConversionException` context. On the Throw path nothing changes except that the thrown exception may become a
`CsvConversionException` wrapping the overflow, which is acceptable in a major version and gives line and column.
Alternative: keep throwing; rejected because a validating read that stops on one value is the case Skip exists for.

**`schema --json` is a no-op.** Agents pass `--json` to every command; refusing it costs a retry and gains nothing.

**Version 7.0.0 for both packages**, set once in `Version.props`.

## Risks / Trade-offs

- [Callers using `CsvBehaviour(..., Parser: ...)` stop compiling] → named in the Breaking section with the fix
  (remove the argument).

## Open Questions

None.
