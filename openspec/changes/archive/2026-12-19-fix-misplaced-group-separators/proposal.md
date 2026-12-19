## Why

Reading numbers silently corrupts values whose separators do not match the culture. With the invariant culture (the
default), `12,5` read as a decimal is 125 and `1,5` is 15, because `decimal.Parse` with `NumberStyles.Number` (and
`double`/`float` with `AllowThousands`) accept a group separator in any position. A Belgian or German file read
without a culture therefore produces values ten or a hundred times too large, with no error. This is in 6.1.0 and was
found while building error diagnostics; `CsvInspector` already guards against it, but plain reading does not.

## What Changes

- Decimal, Double and Single conversions accept a group separator only between groups of digits of the culture's
  group sizes in the integer part (`1,234,567.5`; `1,00,000` with `hi-IN`), and reject it anywhere else (`12,5`,
  `1,5`, `1,23,4`, `0,125`). A rejected value throws `CsvConversionException`, whose decimal-comma hint then names
  the likely cause.
- Applies to typed reading, schema columns and the data reader's getters, which share `Converter`.
- **Behaviour change**: values that used to be read (wrongly) now throw. Code reading such files without the right
  culture will see errors instead of wrong numbers; with `InvalidRowAction.Skip` such rows are skipped and reported.
  Ships in 7.0.0.

Non-goals:
- No change to integer conversions (`NumberStyles.Integer` already rejects group separators).
- No change to which culture is used by default.
- No change to writing.

## Capabilities

### New Capabilities
- `number-conversion`: how text is converted to Decimal, Double and Single, in particular group separators.

### Modified Capabilities

## Impact

- Code: `Impl/Converter.cs` (ToDecimal, ToDouble, ToSingle); a shape check on the conversion path.
- Hot path: one `IndexOf` for the group separator over each numeric field; the shape check runs only when it is
  found. Must be measured (benchmark gate).
- Tests: new conversion tests; existing tests that rely on lenient grouping (if any) are reviewed.
- Docs: `docs/OPTIONS.md` (culture section), `docs/ERRORS.md`, RELEASE_NOTES.md with a migration note.
