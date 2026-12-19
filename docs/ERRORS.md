# Errors

A CSV file that breaks the rules makes the reader throw while it reads the line, not when you open the file. What counts as breaking the rules depends on the [behaviour settings](OPTIONS.md#behaviour).

| Exception | Thrown when |
|---|---|
| `MissingFieldCsvException` | A line has fewer fields than the first line, and `missingFieldAction` is `ParseError` (the default). |
| `MalformedCsvException` | A quoted field contains an unescaped quote, and `quotesInsideQuotedFieldAction` is `ThrowException`, as in `CsvBehaviour.Strict()`. |
| `CsvConversionException` | A field cannot be converted to the type you asked for, such as `abc` for an `int`, or is a number too large or too small for its type, such as `99999999999` for an `int`. |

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

## Conversion errors

`CsvConversionException` derives from `FormatException`, so existing `catch (FormatException)` blocks still handle it. It is thrown by typed reading (`ReadCsv.FromString<T>` and the other generic methods, `AsEnumerable<T>()`) and by the data reader's typed getters, `GetValue` and indexers. It says where the field is and how it was converted:

| Property | Meaning |
|---|---|
| `LineNumber` | The line of the record in the file, counting from 1, as for `MalformedCsvException`. |
| `FieldNumber` | The position of the field in the line, counting from 0. |
| `ColumnName` | The column the field was read for. |
| `RawValue` | The text of the field. The message shows at most 100 characters of it. |
| `TargetType` | The type the field was converted to. |
| `Format` | The format used, such as `dd/MM/yyyy`, or null. |
| `Culture` | The name of the culture used (empty for the invariant culture), or null for a conversion function you supplied. |
| `Hint` | A likely cause, or null. |

The original exception is the `InnerException`: the `FormatException` of the conversion, or an `OverflowException` for a value out of range.

```csharp
using Net.Code.Csv;

try
{
    var people = ReadCsv.FromString<Person>("Name,Age\nJohn,42\nJane,abc", hasHeaders: true).ToList();
}
catch (CsvConversionException e)
{
    Console.WriteLine($"line {e.LineNumber}, column {e.ColumnName}: '{e.RawValue}'"); // line 3, column Age: 'abc'
    Console.WriteLine(e.Message); // Cannot convert 'abc' to Int32 on line 3, column 'Age' (field 1), invariant culture.
}

record Person(string Name, int Age);
```

The line number is the line where the record starts. It counts every line of the file, including the header, comment lines, skipped empty lines and the line breaks inside quoted fields, so it is the line an editor shows.

### Hints

For a few frequent causes the exception has a `Hint`, which is also at the end of the message. Each hint looks only at the failing value, and is phrased as a suggestion:

| The value | The hint |
|---|---|
| A number grouped in threes, such as `100,000`, read as `decimal`, `double` or `float` with a culture that groups 3 then 2, such as `hi-IN`; or grouped 3 then 2, such as `1,00,000`, with a culture that groups in threes | Read with a culture that groups like the value; the hint names both groupings. |
| A number with a decimal comma, such as `1.234,56`, read as `decimal`, `double` or `float` with a culture whose decimal separator is `.` | Read with a culture that uses `,`. |
| A date such as `25/12/2026` (also with `.` or `-`), whose first number is greater than 12, read as `DateTime` with a month-first format or culture | Use the format `dd/MM/yyyy`, with the separator of the value. |
| `yes`, `no`, `y`, `n`, `ja`, `nee`, `oui`, `non`, `1` or `0`, read as `bool` without a format | Use `[CsvFormat]` with the matching pair, such as `ja` and `nee`. |
| Several values separated by `;`, a tab, a vertical bar or `,` (other than the delimiter) that each convert, such as `1;2` for an `int` | The file probably uses that character as delimiter. |

A decimal comma read with the invariant culture is an error, not a value ten times too large: a group separator is accepted only between groups of digits of the culture's group sizes (see [Culture and numbers](OPTIONS.md#culture-and-numbers)).

```csharp
using Net.Code.Csv;

try
{
    var rows = ReadCsv.FromString<Row>("Name;Amount\nJan;12,5", delimiter: ';', hasHeaders: true).ToList();
}
catch (CsvConversionException e)
{
    Console.WriteLine(e.InnerException.Message); // The group separator ',' is not between groups of digits; the culture's numbers use groups of 3 digits.
    Console.WriteLine(e.Hint); // The value looks like it uses ',' as decimal separator, but the invariant culture uses '.'; read it with a culture that uses ',', such as cultureInfo: new CultureInfo("nl-BE").
}

record Row(string Name, decimal Amount);
```

The last case is what a semicolon-separated file read with the default `,` often looks like:

```csharp
using Net.Code.Csv;

try
{
    var rows = ReadCsv.FromString<Row>("a;b\n1;2", hasHeaders: true).ToList();
}
catch (CsvConversionException e)
{
    Console.WriteLine(e.Hint); // The value splits on ';' into values that each convert to Int32; the file probably uses ';' as delimiter, not ','.
}

record Row(int a, int b);
```

A wrong delimiter does not always cause a conversion error: when the target is text, or the split happens to convert, the read succeeds with wrong values. [Inspecting the file](INSPECTING.md) first finds the delimiter.

## Keep reading past bad lines

To read what you can instead of stopping at the first problem, relax the behaviour:

- `missingFieldAction: MissingFieldAction.ReplaceByNull` (or `ReplaceByEmpty`) fills short lines.
- `quotesInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.Ignore` (the default) keeps stray quotes as text; `AdvanceToNextLine` skips such lines.

- `InvalidRowAction.Skip` leaves out every line that would throw `MalformedCsvException` or `CsvConversionException`, and a [read report](REPORTS.md) says which lines it left out and why.

Without `Skip`, a field that does not convert still throws `CsvConversionException`, because the reader cannot invent a value. To keep such rows, read the column as `string` and convert it yourself.
