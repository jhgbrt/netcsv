# For agents

How to read, inspect and write CSV with Net.Code.Csv {{version}}: the call for each task, the rules to follow, and the fix for each error.

This page is for coding agents, and for people who review their code. The tests of the library compile every C# example on it and run them. The other pages of this site give the details; the links lead to them.

## The call for each task

| Task | Call |
|---|---|
| Read rows into a record or class | `ReadCsv.FromFile<T>(path, hasHeaders: true)`, `FromStream<T>` or `FromString<T>`: a lazy `IEnumerable<T>`. See [Reading into your own types](TYPED_READING.md). |
| Read field by field | `ReadCsv.FromFile(path, hasHeaders: true)`: an `IDataReader`; dispose of it. See [Reading with a data reader](READING.md). |
| Read typed values from the data reader | Pass a `schema`: `Schema.From<T>()`, or `new CsvSchemaBuilder().AddString("Name").AddDecimal("Amount").Schema`. See [Schemas](SCHEMAS.md). |
| Read a file you know nothing about | `CsvInspector.InspectFile(path)`, then read with `inspection.Dialect` as the first argument of any `ReadCsv` method. See [Inspecting an unknown file](INSPECTING.md). |
| Write a record type for a file | `inspection.ToCSharp("Order", "MyNamespace")`; review it and add it to the project. |
| Set the delimiter, quote, header line, comments or culture | The parameters `delimiter`, `quote`, `hasHeaders`, `comment` and `cultureInfo`. See [Layout and behaviour](OPTIONS.md). |
| Read dates, booleans or numbers in another format | `[CsvFormat("dd/MM/yyyy")]` on the property or parameter, or `cultureInfo`. See [Reading into your own types](TYPED_READING.md). |
| Keep reading past bad rows, and know which | `CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip }` and a `CsvReadReport`. See [Read reports](REPORTS.md). |
| Read several tables from one file | `emptyLineAction: EmptyLineAction.NextResult`, then `NextResult()`. See [Multiple result sets](MULTIPLE_RESULT_SETS.md). |
| Write objects | `WriteCsv.ToFile(items, path, hasHeaders: true)`, `ToStream` or `ToString`. See [Writing](WRITING.md). |
| Inspect or validate a file from a shell, or give an agent a CSV tool | The `netcsv` tool (package `Net.Code.Csv.Tool`): `netcsv inspect`, `netcsv schema`, `netcsv validate`, `netcsv mcp`. See [The netcsv command](CLI.md) and [The netcsv MCP server](MCP.md). |

`ReadCsv`, `WriteCsv`, `CsvInspector`, `CsvDialect`, `CsvReadReport` and the attributes are in the namespace `Net.Code.Csv`; `CsvBehaviour` and the option enums are in `Net.Code.Csv.Impl`.

This program inspects a file it knows nothing about, reads it into a record, and writes it with ISO dates (`[CsvFormat]` applies to reading and writing, so the record that writes is another one):

```csharp
using Net.Code.Csv;

var csv = "Name;Amount;Date\nJan;1.234,56;25/12/2026\nPiet;12,00;03/04/2026\n";

var inspection = CsvInspector.InspectString(csv);
Console.WriteLine(inspection.Dialect.Delimiter); // ;
Console.WriteLine(inspection.Columns[2].Format); // dd/MM/yyyy

var rows = ReadCsv.FromString<Row>(inspection.Dialect, csv).ToList();
Console.WriteLine($"{rows[0].Name} {rows[0].Amount} {rows[0].Date:yyyy-MM-dd}"); // Jan 1234.56 2026-12-25

var output = rows.Select(r => new IsoRow(r.Name, r.Amount, r.Date));
Console.Write(WriteCsv.ToString(output, hasHeaders: true));
// Name,Amount,Date
// Jan,1234.56,2026-12-25
// Piet,12.00,2026-04-03

record Row(string Name, decimal Amount, DateTime Date);
record IsoRow(string Name, decimal Amount, [CsvFormat("yyyy-MM-dd")] DateTime Date);
```

A file with rows that do not fit is read to the end, and the report says what was left out:

```csharp
using Net.Code.Csv;
using Net.Code.Csv.Impl;

var csv = "Name,Age\nJohn,42\nJane,abc\nPete,7\n";
var report = new CsvReadReport();
var skip = CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip };

var people = ReadCsv.FromString<Person>(new CsvDialect(HasHeaders: true), csv, report, skip).ToList();
Console.WriteLine(people.Count); // 2
Console.WriteLine(report.RowsRejected); // 1

record Person(string Name, int Age);
```

## Rules

1. **Pass `hasHeaders: true` when the first line holds the column names.** The default is `false`: the names are then read as a row of data, and typed reading fails on them.
2. **Pass `comment: null` when data can start with `#`.** A line that starts with the comment character, `#` by default, is skipped without an error.
3. **Read an unknown file with its inspected dialect.** The defaults are a comma, a double quote and the invariant culture. `Jan;1.234,56` read with them gives `Jan;1.234` and `56`, without an error. `CsvInspector` finds the delimiter, the header line, the encoding and the number and date formats; pass `inspection.Dialect` to `ReadCsv`.
4. **Give a culture or a format for numbers and dates.** Values are converted with the invariant culture unless you pass `cultureInfo` or use `[CsvFormat]`, never with the culture of the machine.
5. **Dispose of the data reader**, with `using`. The typed methods read lazily, one line per item: enumerate the result once, or call `ToList()` to read everything at once.
6. **A `behaviour` replaces the separate options.** When you pass `behaviour`, the parameters `trimmingOptions`, `missingFieldAction`, `emptyLineAction` and `quotesInsideQuotedFieldAction` are ignored: set them on the `CsvBehaviour` instead, as in `CsvBehaviour.Strict() with { ... }`.
7. **Use a new `CsvReadReport` for each read.**
8. **Columns match by name.** A column is matched to the constructor parameter or property with the same name; use `[Column("Order date")]` (System.ComponentModel.DataAnnotations.Schema) for a name that is not a C# identifier. Empty fields become `null` for nullable types.

## Errors and their fixes

| Exception | Cause | Fix |
|---|---|---|
| `MissingFieldCsvException` | A line has fewer fields than the first line. | Fix the input, or pass `missingFieldAction: MissingFieldAction.ReplaceByNull` (or `ReplaceByEmpty`), or skip the row with `InvalidRowAction.Skip`. |
| `MalformedCsvException` | A quoted field contains an unescaped quote, with `QuotesInsideQuotedFieldAction.ThrowException` (as in `CsvBehaviour.Strict()`). | Check `quote` and `escape` (`\` for files that write `\"`), or skip the row with `InvalidRowAction.Skip`. |
| `CsvConversionException` | A field does not convert to the type asked for, such as `abc` for an `int`, or is out of range. Its `Hint` names a likely cause, such as a decimal comma or a day-first date. | Pass the right `cultureInfo` or `[CsvFormat]`, read the column as `string`, or skip the row with `InvalidRowAction.Skip`. |

Each of them has the `LineNumber` of the line in the file, counting from 1. See [Errors](ERRORS.md).
