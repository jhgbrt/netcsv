# Errors

A CSV file that breaks the rules makes the reader throw while it reads the line, not when you open the file. What counts as breaking the rules depends on the [behaviour settings](OPTIONS.md#behaviour).

| Exception | Thrown when |
|---|---|
| `MissingFieldCsvException` | A line has fewer fields than the first line, and `missingFieldAction` is `ParseError` (the default). |
| `MalformedCsvException` | A quoted field contains an unescaped quote, and `quotesInsideQuotedFieldAction` is `ThrowException`, as in `CsvBehaviour.Strict()`. |
| `FormatException` | A field cannot be converted to the type you asked for, such as `abc` for an `int`. |

`MissingFieldCsvException` derives from `MalformedCsvException`, so one `catch` handles both. Both say where the problem is:

| Property | Meaning |
|---|---|
| `LineNumber` | The line in the file, counting from 1. |
| `FieldNumber` | The field in the line, counting from 0. |
| `ColumnNumber` | The character position in the line. |
| `RawData` | The text the parser was working on. |

```csharp
using Net.Code.Csv;

try
{
    using var reader = ReadCsv.FromString("Name,Age\nJohn", hasHeaders: true);
    while (reader.Read()) { }
}
catch (MalformedCsvException e)
{
    Console.WriteLine($"{e.GetType().Name} on line {e.LineNumber}, field {e.FieldNumber}"); // MissingFieldCsvException on line 2, field 1
}
```

## Keep reading past bad lines

To read what you can instead of stopping at the first problem, relax the behaviour:

- `missingFieldAction: MissingFieldAction.ReplaceByNull` (or `ReplaceByEmpty`) fills short lines.
- `quotesInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.Ignore` (the default) keeps stray quotes as text; `AdvanceToNextLine` skips such lines.

A field that does not convert still throws, because the reader cannot invent a value. Read such a column as `string` and convert it yourself.
