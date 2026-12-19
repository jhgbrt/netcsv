## Context

`Converter.ToDecimal` uses `NumberStyles.Number`; `ToDouble` and `ToSingle` use `Float | AllowThousands`. .NET's
`AllowThousands` does not check group sizes: it skips group separators anywhere in the integer part. In the invariant
culture `,` is the group separator, so a decimal comma is silently dropped. Found by the add-error-diagnostics work;
`CsvInspector` already applies the stricter rule when inferring types (csv-inspection spec, "Profile each column").

## Goals / Non-Goals

**Goals:** no silent ×10/×100 values; correct grouping keeps working; no hot-path cost worth measuring.

**Non-Goals:** culture detection at read time; integers; writing.

## Decisions

**Validate the shape, then parse with the existing styles.** A span scan checks that group separators sit only at
positions that leave groups of three digits before the decimal separator (or end, or exponent). The value is then
parsed as today. The scan runs only when the field contains the group separator, so most fields pay one `IndexOf`.
Alternative: drop `AllowThousands`; rejected because `1,234.5` is valid and common.

**Release: 6.2.0 with a release note, or opt-in until 7.0 — maintainer decides.** It changes behaviour for input that
is read wrongly today. Arguments for 6.2.0: it fixes silent data corruption, and every affected value was wrong.
Arguments for opt-in: semantic versioning promises that a minor version does not break code that works; someone may
depend on lenient grouping such as `1,00,000` (Indian grouping, which is valid in `hi-IN` but has groups of two).
Proposed: strict by default in 6.2.0 for cultures whose `NumberGroupSizes` is `[3]`, and the culture's own group sizes
otherwise, so `hi-IN` keeps working.

## Risks / Trade-offs

- [Files that read "fine" today start throwing] → the exception names the value, line and likely cause; release note
  explains `cultureInfo:`.
- [Cost on numeric-heavy files] → scan only when the group separator occurs; benchmark gate.

## Open Questions

- Ship in 6.2.0 (proposed) or opt-in until 7.0?
