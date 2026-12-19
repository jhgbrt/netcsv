# Inspecting an unknown file

Before you can read a CSV file, you need to know its delimiter, whether it has a header, its encoding, how it writes numbers and dates, and what is in each column. A wrong guess often fails silently. For example, `Jan;1.234,56` read with the default `,` delimiter gives `Jan;1.234` and `56`, without an error.

`CsvInspector` reads the start of the input and tells you what it found and how sure it is. Detection follows fixed rules, so the same input always gives the same result. Inspection never throws on malformed CSV: it reports the problems it finds.

## Inspect and read back

```csharp
using Net.Code.Csv;

var csv = "Name;Amount;Date\nJan;1.234,56;25/12/2026\nPiet;12,00;03/04/2026\n";

var inspection = CsvInspector.InspectString(csv);
Console.WriteLine(inspection.Dialect.Delimiter); // ;
Console.WriteLine(inspection.DecimalSeparator); // ,
Console.WriteLine(inspection.Columns[2].Format); // dd/MM/yyyy

foreach (var row in ReadCsv.FromString<Row>(inspection.Dialect, csv))
{
    Console.WriteLine($"{row.Name} {row.Amount} {row.Date:yyyy-MM-dd}");
}
// Jan 1234.56 2026-12-25
// Piet 12.00 2026-04-03

record Row(string Name, decimal Amount, DateTime Date);
```

`InspectFile` and `InspectStream` do the same for a file or a stream. `inspection.Dialect` is a `CsvDialect`. It holds the delimiter, quote, header setting, encoding and a culture with the separators and date format that were found. Every `ReadCsv` method has an overload that takes a dialect as its first argument.

## The report

`ToString()` returns a short plain-text report, meant to be read at a glance or pasted into a conversation:

```csharp
using Net.Code.Csv;

Console.Write(CsvInspector.InspectString("Id;Amount\n1;1.234,56\n2;n/a\n3;12,00\n4;7,5\n"));
// rows       4 read, end of input reached
// encoding   n/a (text input)
// delimiter  ';' (high)
// header     yes (high)
// numbers    decimal ',' group '.' (high)
// columns    2
// Id      Int32; e.g. 1 | 2 | 3
// Amount  String; e.g. 1.234,56 | n/a | 12,00
// anomalies  none
```

In this example `Amount` is reported as text because a quarter of its values are not numbers. A column takes a type when at least 95% of its non-empty values fit that type. The values that don't fit are listed as anomalies. In a file with a hundred amounts and one `n/a`, the column is `Decimal` and the report shows the `n/a` and its line number.

## What is detected

| Item | Rule |
|---|---|
| Delimiter | Comma, semicolon, tab or pipe: the one for which the lines agree most on a field count above one, with quoting taken into account. High when all lines agree, medium when 95% do. When two delimiters tie (`Jan;1.234,56` also splits in two on `,`), the one that gives more number- and date-like fields wins, and the confidence is at most medium. |
| Header | The first line is a header when one of its values does not fit its column's type. When all columns are text, it is a header (medium) when its values are distinct and do not occur again below it. |
| Separators | `1.234,56` and `12,00` mean decimal `,`; `1,234.56` and `10.5` mean decimal `.`. A value such as `1.234` fits both and decides nothing; when that is all there is, the confidence is low. |
| Dates | `yyyy-MM-dd`, `dd/MM/yyyy`, `MM/dd/yyyy`, `dd.MM.yyyy` and `dd-MM-yyyy`, with an optional time. Only a day above 12 tells day-first from month-first; without one the confidence is low and both formats are named. |
| Types | Boolean, Int32, Int64, Decimal, Double, DateTime, Guid or String: the narrowest that at least 95% of the non-empty values fit. A number must look like one in the detected culture: `12,00` is not a number when the decimal separator is `.`, and `0123` stays text so the zero is kept. |
| Encoding | A byte order mark, otherwise UTF-8 when the bytes are valid UTF-8, otherwise a guess from the byte patterns (medium). Strings have no encoding. |
| Anomalies | Lines with another field count, the first malformed quoted field, and values that do not fit their column's type. The first 20 are kept; `AnomalyCount` has the total. |

Confidence is `High`, `Medium`, `Low`, or `Given` for a value you fixed yourself. Check anything that is low before you rely on it.

## Options

`InspectOptions` limits how much is read and lets you fix what you already know:

```csharp
using Net.Code.Csv;

var options = new InspectOptions { MaxRows = 1000, Delimiter = '|', HasHeaders = true };
var inspection = CsvInspector.InspectString("a|b\n1|2\n", options);
Console.WriteLine(inspection.DelimiterConfidence); // Given
Console.WriteLine(inspection.Columns[1].Type.Name); // Int32
```

By default the inspector reads at most 10 000 data lines and 4 MiB. `RowsSampled` and `ReachedEnd` say how much it read. For a file that is not read to the end, `EstimatedRows` estimates the total from the file length.

A seekable stream is returned to its position after inspection. A non-seekable stream is consumed as far as the sample reaches, so open it again before you read it.

## From inspection to a record

Once the columns are known, someone has to decide what they are: their names, types, which may be empty and which date format applies. `ToCSharp` writes that decision as a C# record, short enough to review and compiled with your project:

```csharp
using Net.Code.Csv;

var csv = "Id;Amount;Order date\n1;1.234,56;25/12/2026\n2;;03/04/2026\n";
var inspection = CsvInspector.InspectString(csv);

Console.Write(inspection.ToCSharp("Order", "Shop"));
// #nullable enable
//
// using System;
// using System.ComponentModel.DataAnnotations.Schema;
// using Net.Code.Csv;
//
// namespace Shop;
//
// public record Order(
//     int Id,
//     decimal? Amount,
//     [property: Column("Order date"), CsvFormat("dd/MM/yyyy")] DateTime OrderDate
// );
//
// // Read with the inspected dialect: delimiter ';', header line, decimal separator ',', group separator '.'.
```

A property is nullable when the column has empty values. A column name that is not a plain identifier becomes PascalCase, with `[Column]` keeping the original name, so you can rename the property freely. Date columns get `[CsvFormat]`. The culture is not part of the record: read the file with `inspection.Dialect`, or a `CsvDialect` with the separators named in the last comment.

Choices the inspector was not sure of are marked `// check:`: an ambiguous date format, an ambiguous decimal separator on a decimal column, values that did not fit the type, with their number and the line of the first (`CsvColumnProfile.FirstNonFittingLine`), and a column name that an earlier column already has (reading by name takes the first):

```csharp
using Net.Code.Csv;

var csv = "Id,Age,Joined\n" + string.Join("\n", Enumerable.Range(1, 100).Select(i => $"{i},{(i == 56 ? "n/a" : (20 + i % 50).ToString())},{(i % 12) + 1:00}/01/2026"));

Console.Write(CsvInspector.InspectString(csv).ToCSharp("Member"));
// #nullable enable
//
// using System;
// using Net.Code.Csv;
//
// public record Member(
//     int Id,
//     int Age, // check: 1 value did not fit (first on line 57)
//     [property: CsvFormat("dd/MM/yyyy")] DateTime Joined // check: dd/MM/yyyy or MM/dd/yyyy
// );
//
// // Read with the inspected dialect: delimiter ',', header line, decimal separator '.', group separator ','.
```

Without a record, `ToSchema()` gives a [schema](SCHEMAS.md) with the same types, nullability and formats, in the dialect's culture, for the data reader. Reading with either gives the same values:

```csharp
using Net.Code.Csv;

var csv = "Id;Amount;Date\n1;1.234,56;25/12/2026\n2;;03/04/2026\n";
var inspection = CsvInspector.InspectString(csv);

using var reader = ReadCsv.FromString(inspection.Dialect, csv, inspection.ToSchema());
while (reader.Read())
{
    Console.WriteLine($"{reader.GetValue(0)} {(reader.IsDBNull(1) ? "null" : reader.GetValue(1))} {reader.GetDateTime(2):yyyy-MM-dd}");
}
// 1 1234.56 2026-12-25
// 2 null 2026-04-03
```

Both use the type the inspector chose, even when some sampled values did not fit it: reading such a value fails, so check the marked properties before you rely on them.
