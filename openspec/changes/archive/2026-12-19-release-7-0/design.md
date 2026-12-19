## Context

The maintainer decided on 2026-12-19 that breaking changes ship as a major version rather than behind opt-in switches.
Items collected during the agentic-netcsv work: the parser-kind API kept as an `[Obsolete]` no-op since 6.0; the
read-report open question on overflow; the CLI's refusal of `schema --json`.

## Goals / Non-Goals

**Goals:** remove the listed compromises; one version, 7.0.0, for library and tool; release notes that list every
break.

**Non-Goals:** a general API review.

## Decisions

**Overflow becomes a conversion error.** Every place that turned a `FormatException` into a `CsvConversionException`
now does the same for an `OverflowException` (one predicate, `ConversionError.IsConversionFailure`): typed reading
(`TypedRowEnumerable`, whose `TypedLineReader.Diagnose` re-converts the fields and finds the one that overflows), the
data reader's getters and `GetValue`, and `AsEnumerable(Type)`. The Skip paths then need no change of their own: they
already reject a `CsvConversionException` (`ReaderRowCheck` gets it from `GetValue`). On the Throw path the thrown
exception becomes a `CsvConversionException` with the `OverflowException` as `InnerException`, with line, column, raw
value and target type; it derives from `FormatException`, so a `catch (OverflowException)` no longer catches it. This
is a break, acceptable in a major version, and it changes the `error-diagnostics` requirement that said an overflow is
not wrapped. Alternative: keep throwing; rejected because a validating read that stops on one value is the case Skip
exists for. Alternative: wrap only under Skip; rejected because the same value would then throw two different
exception types depending on a setting. The hints are computed as for a format error; none of the rules matches a
plain number out of range.

**`validate` drops its own overflow handling.** `ValidateCommand` caught `OverflowException` and exited 2 with the
column found by converting the row again. With the library rejecting the row, that code is removed and the value
appears in the report like any other conversion error; the MCP tool `csv_validate` returns it in its result.

**Hot path.** Only `catch` filters change; the success path does no extra work and allocates nothing more. The parser
and its golden file are not touched.

**`schema --json` is a no-op.** Agents pass `--json` to every command; refusing it costs a retry and gains nothing.
It is also accepted together with `--csharp`, where it has no effect either.

**Spec deltas.** `read-report` and `error-diagnostics` are MODIFIED (the existing requirements said an overflow still
throws and is not wrapped). `netcsv-cli` is MODIFIED too, although that spec is still in the open change
`add-netcsv-cli` (only its manual nuget.org task is left): `openspec validate --all` accepts the delta, but
`add-netcsv-cli` must be archived before this change so that the requirements it modifies exist.

**Version 7.0.0 for both packages**, set once in `Version.props`.

## Risks / Trade-offs

- [Callers using `CsvBehaviour(..., Parser: ...)` stop compiling] → named in the Breaking section with the fix
  (remove the argument).
- [Callers that catch `OverflowException` around a read no longer catch it] → named in the Breaking section with the
  fix (catch `CsvConversionException` and inspect `InnerException`).

## Open Questions

None.
