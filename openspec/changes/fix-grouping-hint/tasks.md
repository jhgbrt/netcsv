## 1. Evidence

- [x] 1.1 `GroupingHintTests` (typed reading, data reader getter, read report; delimiter `,` and `;`): record what the
      hint says before the fix (decimal comma, wrong delimiter or none; see proposal.md)

## 2. Hint rule

- [x] 2.1 `ErrorHints.DigitGrouping`, first in `ErrorHints.For`; `NumberGroups.Describe` shared with the conversion
      error message; tests `GroupingHintTests` (all spec scenarios, including "Not a grouping", integer targets,
      double and float)
- [x] 2.2 Existing hint tests unchanged: `ErrorHintsTests`, `NumberConversionTests`, `ConversionErrorTests`

## 3. Docs and release

- [x] 3.1 `docs/ERRORS.md` (hint table), `docs/OPTIONS.md` (culture and numbers), RELEASE_NOTES.md (7.0.0, the
      misplaced group separators entry)
- [x] 3.2 `dotnet build Net.Code.Csv.slnx -c Release`, `dotnet test -c Release`, site build, `openspec validate --all`
