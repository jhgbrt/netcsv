## Context

`Converter.ToDecimal` uses `NumberStyles.Number`; `ToDouble` and `ToSingle` use `Float | AllowThousands`. .NET's
`AllowThousands` does not check group sizes: it skips group separators anywhere in the integer part. In the invariant
culture `,` is the group separator, so a decimal comma is silently dropped. Found by the add-error-diagnostics work;
`CsvInspector` already applies the stricter rule when inferring types (csv-inspection spec, "Profile each column").

## Goals / Non-Goals

**Goals:** no silent ×10/×100 values; correct grouping keeps working; no hot-path cost worth measuring.

**Non-Goals:** culture detection at read time; integers; writing.

## Decisions

**Validate the shape, then parse with the existing styles.** `Impl/NumberGroups.Check` runs before `Parse` in
`Converter.ToDecimal`, `ToDouble` and `ToSingle`. It first looks for the group separator (`IndexOf(char)`, vectorised;
`IndexOfAny(' ', U+00A0, U+202F)` when the separator is a no-break space, because .NET then also accepts a space; a
span `IndexOf` for a separator of more than one character). Without a hit it returns and the value is parsed as today.
With a hit, two passes over the integer part (from the first digit to the first character that is neither a digit
nor a separator followed by a digit) count the separators and then check each group against `NumberGroupSizes`. A
failure throws `FormatException`, which the existing read paths wrap in `CsvConversionException` with the hints.
Signs, white space, the fraction and the exponent are left to `Parse`. No regex, no allocation on success:
`Converter` reads `NumberGroupSizes` once, because the property returns a new copy on every call.
Alternative: drop `AllowThousands`; rejected because `1,234.5` is valid and common.

**The rule.** Groups are counted from the decimal separator; the last size repeats; a final 0 means no more
separators (`en-US-POSIX` has `[0]`, so any separator is rejected). The first group has one digit up to its size and
does not start with 0: `0,125` read with the invariant culture is a decimal comma, not 125, and the inspector already
rejects a leading zero. A separator at the end of the digits (`1,234,`) or doubled (`1,,234`) is rejected; .NET
accepted both. A space after the digits in a no-break-space culture stays trailing white space. `1,234` stays valid
in the invariant culture: it is the one shape that cannot be told apart from a decimal comma.

**Hot path.** For a numeric field without a group separator, the added work is one read of the culture's
`NumberFormat` and `NumberGroupSeparator`, a length test and one `IndexOf` over the field's characters. The parser,
streaming and buffering are unchanged, and so is `Csv/ParserV2Golden.txt` (parsing is not touched, only conversion).

**Release: strict by default in 7.0.0.** The maintainer accepts breaking changes in a major version (decided
2026-12-19), so there is no opt-in switch. Every value this rejects was read wrongly before. The check uses the
culture's own `NumberGroupSizes`, so cultures with other grouping (such as `hi-IN`, `1,00,000`) keep working.

## Risks / Trade-offs

- [Files that read "fine" today start throwing] → the exception names the value, line and likely cause; release note
  explains `cultureInfo:`.
- [Cost on numeric-heavy files] → scan only when the group separator occurs; benchmark gate.

## Open Questions

None.
