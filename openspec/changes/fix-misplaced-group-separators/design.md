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

**Release: strict by default in 7.0.0.** The maintainer accepts breaking changes in a major version (decided
2026-12-19), so there is no opt-in switch. Every value this rejects was read wrongly before. The check uses the
culture's own `NumberGroupSizes`, so cultures with other grouping (such as `hi-IN`, `1,00,000`) keep working.

## Risks / Trade-offs

- [Files that read "fine" today start throwing] → the exception names the value, line and likely cause; release note
  explains `cultureInfo:`.
- [Cost on numeric-heavy files] → scan only when the group separator occurs; benchmark gate.

## Open Questions

None.
