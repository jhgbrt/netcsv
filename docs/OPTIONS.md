# Layout and behaviour

CSV has a standard, [RFC 4180](https://www.rfc-editor.org/rfc/rfc4180), but many files do not follow it. Every `ReadCsv` method takes the same optional parameters to describe the file you have. They fall into two groups: the layout says how the file is written, the behaviour says what to do when a line does not fit.

## Layout

| Parameter | Default | Meaning |
|---|---|---|
| `delimiter` | `,` | The character between fields. |
| `quote` | `"` | The character around a field that contains a delimiter, quote or line break. `null` turns quoting off: quotes are then ordinary text. |
| `escape` | `"` | The character before a quote inside a quoted field. The default doubles quotes, as in `"Say ""hi"""`. Use `\` for files that write `"Say \"hi\""`. |
| `comment` | `#` | A line that starts with this character is skipped. `null` turns comments off. |
| `hasHeaders` | `false` | The first line holds the column names. |
| `encoding` | detected | `FromFile` and `FromStream` only. See [Encoding](READING.md#encoding). |
| `cultureInfo` | invariant | The culture for numbers and dates. |
| `schema` | none | Column names and types for the data reader. See [Schemas](SCHEMAS.md). |

A semicolon-separated file with a header line and no comments:

```csharp
using Net.Code.Csv;

var csv = "#;Name\n1;John\n2;Jane";

using var reader = ReadCsv.FromString(csv, delimiter: ';', comment: null, hasHeaders: true);
while (reader.Read())
{
    Console.WriteLine($"{reader.GetString(0)} {reader.GetString(1)}");
}
// 1 John
// 2 Jane
```

> The default comment character catches people out. A line that starts with `#` is skipped, even when it is data. Pass `comment: null` when your data can start with `#`.

### Culture and numbers

`cultureInfo` sets the decimal separator and the group (thousands) separator of `decimal`, `double` and `float` values. The default, the invariant culture, uses `.` for decimals and `,` for groups. A file written with decimal commas, such as `1.234,5`, needs a culture that uses them, such as `nl-BE` or `de-DE`:

```csharp
using System.Globalization;
using Net.Code.Csv;

var csv = "Name;Amount\nJan;1.234,5";

var rows = ReadCsv.FromString<Row>(csv, delimiter: ';', hasHeaders: true, cultureInfo: new CultureInfo("nl-BE")).ToList();
Console.WriteLine(rows[0].Amount); // 1234.5

record Row(string Name, decimal Amount);
```

A group separator is accepted only between groups of digits, with the group sizes of the culture: `1,234,567.5` in the invariant culture, `1,00,000` in `hi-IN`. A value such as `12,5`, `1,5` or `0,125` read with the invariant culture throws a [`CsvConversionException`](ERRORS.md#conversion-errors) whose hint suggests a culture with a decimal comma. In the same way `100,000` read with `hi-IN`, or `1,00,000` with the invariant culture, throws with a hint that names both groupings. `1,234` is a valid number in the invariant culture (one thousand two hundred thirty-four), so a file with decimal commas and exactly three decimals reads without error but wrongly: choose the culture from where the file comes from, or [inspect it](INSPECTING.md) first.

## Behaviour

| Parameter | Default | Meaning |
|---|---|---|
| `trimmingOptions` | `UnquotedOnly`, but `None` for the untyped `FromString` | Which fields lose the white space around them: `None`, `UnquotedOnly`, `QuotedOnly` or `All`. |
| `missingFieldAction` | `ParseError` | A line with fewer fields than the first line: throw a `MissingFieldCsvException` (`ParseError`), or fill the missing fields with `""` (`ReplaceByEmpty`) or `null` (`ReplaceByNull`). |
| `emptyLineAction` | `Skip` | An empty line: skip it (`Skip`), treat it as a line with missing fields (`None`), or start the [next result set](MULTIPLE_RESULT_SETS.md) (`NextResult`). |
| `quotesInsideQuotedFieldAction` | `Ignore` | A quote inside a quoted field that is not escaped, as in `"a "b" c"`: keep it as text (`Ignore`), skip the line (`AdvanceToNextLine`), or throw a `MalformedCsvException` (`ThrowException`). |

Short lines filled with `null`:

```csharp
using Net.Code.Csv;

var csv = "Name,Age,City\nJohn,42\nJane,37,Leuven";

using var reader = ReadCsv.FromString(csv, hasHeaders: true, missingFieldAction: MissingFieldAction.ReplaceByNull);
while (reader.Read())
{
    Console.WriteLine($"{reader.GetString(0)}: {(reader.IsDBNull(2) ? "no city" : reader.GetString(2))}");
}
// John: no city
// Jane: Leuven
```

### Presets

`CsvBehaviour` bundles the four behaviour settings. Pass one as `behaviour:`; it then replaces the four separate parameters. Two presets cover the common cases:

- `CsvBehaviour.Strict()` fails fast: no trimming, and a missing field or a stray quote throws.
- `CsvBehaviour.Forgiving()` accepts what it can: no trimming, and a stray quote is kept as text.

`CsvBehaviour` also has `InvalidRowAction`, which has no separate parameter: `Throw` (the default) stops at the first line that fails to parse or row that fails to convert, `Skip` leaves it out and goes on. See [Read reports](REPORTS.md#skip-invalid-rows).

`CsvBehaviour` is a record, so you can start from a preset and change one setting with `with`:

```csharp
using Net.Code.Csv;
using Net.Code.Csv.Impl;

var strict = CsvBehaviour.Strict() with { MissingFieldAction = MissingFieldAction.ReplaceByEmpty };

using var reader = ReadCsv.FromString("a,b\nc", behaviour: strict);
while (reader.Read())
{
    Console.WriteLine($"[{reader.GetString(0)}][{reader.GetString(1)}]");
}
// [a][b]
// [c][]
```

`CsvBehaviour` lives in the `Net.Code.Csv.Impl` namespace.

## Trimming

White space around a field is kept or removed according to `trimmingOptions`. White space inside quotes counts as part of the field for `UnquotedOnly`:

```csharp
using Net.Code.Csv;

using var reader = ReadCsv.FromString(" a , \" b \"", trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
reader.Read();
Console.WriteLine($"[{reader.GetString(0)}][{reader.GetString(1)}]"); // [a][ b ]
```

The untyped `ReadCsv.FromString` does not trim by default, while every other method trims unquoted fields. Pass `trimmingOptions:` when the difference matters to you.
