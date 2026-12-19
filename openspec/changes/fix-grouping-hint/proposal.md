## Why

Since `fix-misplaced-group-separators`, a number grouped in threes read with a culture that groups 3 then 2 (`100,000`
with `hi-IN`) is rejected, and so is the reverse (`1,00,000` with the invariant culture). The rejection is right, but
the hint is wrong or missing. A test of what the hint actually says (`GroupingHintTests`, run before the fix) showed:

| Value, culture | Delimiter `,` (value quoted) | Delimiter `;` |
|---|---|---|
| `100,000`, `hi-IN` | decimal comma (`^-?\d+,\d+$` matches) | decimal comma |
| `1,000,000`, `hi-IN` | no hint | wrong delimiter: the file probably uses `,` |
| `-123,456.5`, `hi-IN` | no hint | wrong delimiter: `,` |
| `1,00,000`, invariant | no hint | wrong delimiter: `,` |
| `12,34,567`, invariant | no hint | wrong delimiter: `,` |

`100,000` is not a decimal comma in a file from India, and a single value grouped 3 then 2 says nothing about the
delimiter. The same happens in typed reading, the data reader's getters and the rejections of a read report, which all
build the hint with `ErrorHints.For`.

## What Changes

- A new hint rule, tried before the decimal-comma and wrong-delimiter rules: when a `decimal`, `double` or `float`
  conversion fails with a culture whose group separator is `,` and decimal separator is `.`, the value's grouping is
  not the culture's, and the value is a number grouped in threes (or 3 then 2, whichever the culture does not use),
  the hint says which grouping the value has, which the culture uses, and suggests a culture that groups like the
  value (`CultureInfo.InvariantCulture` or `new CultureInfo("hi-IN")`).
- The decimal-comma and wrong-delimiter hints no longer fire for those values.
- **Behaviour change**: `CsvConversionException.Hint` (and the message, which ends with it) changes for these values.
  Hints are new in 7.0.0, which is not released; the 7.0.0 entry "Misplaced group separators are rejected" (under
  "Breaking") now names this hint next to the decimal-comma hint.

Non-goals:
- No change to which values convert: the number-conversion rules stay as they are.
- No hint for integer targets: integers accept no group separator in any culture.
- No other groupings than 3 and 3-then-2, and no culture whose group separator is not `,`.

## Capabilities

### New Capabilities

### Modified Capabilities
- `error-diagnostics`: a hint for a number grouped another way than the culture; the decimal-comma and wrong-delimiter
  rules come after it.

## Impact

- Public API: none (the hint text only). Not breaking.
- Code: `Impl/ErrorHints.cs` (new rule `DigitGrouping`, first in `For`); `Impl/NumberGroups.cs` (`Describe`, shared
  with the exception message).
- Hot path: none; hints run only after a conversion failed.
- Docs: `docs/ERRORS.md` (hint table), `docs/OPTIONS.md` (culture and numbers).
