## Context

`ErrorHints.For` tries its rules in order and returns the first hint. Before this change the order was decimal comma,
day-first date, Boolean word, wrong delimiter. `fix-misplaced-group-separators` made `100,000` fail with `hi-IN`
(groups 3 then 2) and `1,00,000` fail with the invariant culture (groups of 3). For those values:

- `^-?\d+,\d+$` (decimal-comma rule) matches `100,000`, and `hi-IN` has a decimal point: the hint says decimal comma.
- With a delimiter other than `,`, the wrong-delimiter rule splits `1,000,000` or `12,34,567` on `,` into parts that
  each convert, and says the file probably uses `,` as delimiter.
- With delimiter `,` (the value quoted) neither rule matches values with two or more separators: no hint.

## Decisions

**A digit-grouping rule, tried first.** It matches when all of these hold:

1. The target is `decimal`, `double` or `float` (the types whose conversion checks grouping).
2. The culture's group separator is `,` and its decimal separator is `.`, so the suggested culture reads the rest of
   the value the same way.
3. The value contains `,`, and its grouping is not valid for the culture's sizes (`NumberGroups.IsValid`); otherwise
   the conversion failed for another reason.
4. For one of the groupings `[3]` and `[3, 2]` that differs from the culture's sizes, the grouping is valid
   (`NumberGroups.IsValid` with those sizes) and the value parses as a number with a copy of the culture's number
   format that has those sizes.

The hint names both groupings with the words of the conversion error (`NumberGroups.Describe`, now shared):
"The value has groups of 3 digits, but culture 'hi-IN' uses groups of 3, then 2 digits; read it with a culture that
uses groups of 3 digits, such as cultureInfo: CultureInfo.InvariantCulture."

**Why before the decimal-comma rule.** A value that matches rule 4 is a well-formed number in a common grouping; the
decimal-comma reading of `100,000` (one hundred, with three decimals) is the less likely one in a culture that groups
3 then 2. Values that are not a grouping (`12,5`, `0,125`, `1,2345`) do not match rule 4 and still get the
decimal-comma hint.

**Why before the wrong-delimiter rule.** `12,34,567` read with `;` could be three fields of a comma-separated file or
one number grouped 3 then 2. The grouping is certain from the value; the delimiter is a guess, and a file that really
used `,` would show it in the header as well. Values that are no grouping (`1,2,3`) still get the delimiter hint.

**Only `,`-grouping cultures.** The task is about the confusion between the two common groupings with `,`. A rule
for other separators (`.` with groups 3-then-2) would suggest a culture that reads the decimal separator differently.

## Effect on the hot path and the golden file

None. Hints run only after a conversion has failed. The parser is not touched; `ParserV2Golden.txt` is unchanged.

## Risks / Trade-offs

- [A value grouped in threes really meant as a decimal comma in a `hi-IN` file] → unlikely (`hi-IN` uses a decimal
  point); the inner exception still says that the group separator is misplaced.
