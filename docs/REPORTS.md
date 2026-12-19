# Read reports

Nobody checks a million rows by eye. A `CsvReadReport` gives a short account of a read instead: how many rows were read and rejected, why rows were rejected and on which lines, and the range of each column. With `InvalidRowAction.Skip`, the reader leaves out rows it cannot read and goes on, and the report says what it left out.

## Read with a report

Create a report, pass it to a `ReadCsv` overload that takes one, read, and look at the report afterwards:

```csharp
using Net.Code.Csv;
using Net.Code.Csv.Impl;

var csv = "Name,Age\nJohn,42\nJane,abc\nPete,7\n";
var report = new CsvReadReport();
var skip = CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip };

var people = ReadCsv.FromString<Person>(new CsvDialect(HasHeaders: true), csv, report, skip).ToList();

Console.WriteLine(people.Count); // 2
Console.Write(report);
// rows read 2, rejected 1, end of input reached
// rejections
//   conversion error, column 'Age': 1 row, line 3, value 'abc'
// columns
//   Name  String, 2 non-empty, 0 empty, max length 4
//   Age   Int32, 2 non-empty, 0 empty, min 7, max 42

record Person(string Name, int Age);
```

`ToString()` writes numbers and dates in the invariant culture, rejection groups in the order they were first seen and columns in column order, so the same input and options give the same text on any machine.

The report overloads take the [dialect](INSPECTING.md) first, then the input and the report:

| Method | Returns |
|---|---|
| `ReadCsv.FromFile(dialect, path, report, schema, behaviour)` | `IDataReader` |
| `ReadCsv.FromStream(dialect, stream, report, schema, behaviour)` | `IDataReader` |
| `ReadCsv.FromString(dialect, input, report, schema, behaviour)` | `IDataReader` |
| `ReadCsv.FromFile<T>(dialect, path, report, behaviour)` | `IEnumerable<T>` |
| `ReadCsv.FromStream<T>(dialect, stream, report, behaviour)` | `IEnumerable<T>` |
| `ReadCsv.FromString<T>(dialect, input, report, behaviour)` | `IEnumerable<T>` |

`schema` and `behaviour` are optional. Use a new report for each read.

## What is in a report

| Property | Meaning |
|---|---|
| `RowsRead` | The data rows read successfully, the header not included. |
| `RowsRejected` | The rows left out with `InvalidRowAction.Skip`. |
| `Completed` | True when the read reached the end of the input. False when the reader was disposed, or the enumeration stopped, before that, or when the read threw. |
| `Rejections` | The rejected rows, one `CsvRejection` per reason and column. |
| `Columns` | One `CsvColumnStatistics` per column. |

The report is filled while the rows are read, so it also describes a read that stopped early:

```csharp
using Net.Code.Csv;

var report = new CsvReadReport();
var first = ReadCsv.FromString<Person>(new CsvDialect(HasHeaders: true), "Name,Age\nJohn,42\nJane,7\n", report).First();

Console.WriteLine($"{report.RowsRead} {report.Completed}"); // 1 False

record Person(string Name, int Age);
```

A `CsvRejection` groups the rows rejected for the same reason in the same column:

| Property | Meaning |
|---|---|
| `Reason` | `MissingField`, `MalformedQuote` or `Conversion`. |
| `ColumnName` | For a conversion error the column read; for a missing field the first missing column; for a malformed quote the column where the parser stopped. |
| `Count` | The number of rows in the group. |
| `Lines` | The line numbers of the first five rows, counted as in [errors](ERRORS.md). |
| `RawValue` | For the first row: the value that did not convert, or, for a parse error, the line up to where the parser stopped. |
| `Hint` | The [hint](ERRORS.md#hints) of the first conversion error, if any. |

A `CsvColumnStatistics` describes one column over the rows read. Rejected rows do not count.

| Property | Meaning |
|---|---|
| `Name`, `Type` | The column and the type it is read as. Without a schema every column is a `string`. |
| `NonEmpty`, `Empty` | The number of rows with and without a value in the column. |
| `Min`, `Max` | The smallest and largest value of a numeric, date or time column; otherwise null. |
| `MaxLength` | The length of the longest value of a text column; otherwise null. |
| `ResultSet` | The [result set](MULTIPLE_RESULT_SETS.md) of the column, counting from 0. Each result set has its own columns. |

With the data reader, the statistics come from the schema: without one, every column is text.

```csharp
using Net.Code.Csv;

var csv = "Name,Amount\nRent,-12.50\nGift,\nSalary,8431.00\n";
var schema = new CsvSchemaBuilder().AddString("Name").AddDecimal("Amount", allowNull: true).Schema;
var report = new CsvReadReport();

using (var reader = ReadCsv.FromString(new CsvDialect(HasHeaders: true), csv, report, schema))
{
    while (reader.Read()) { }
}

var amount = report.Columns[1];
Console.WriteLine($"{amount.NonEmpty} values, {amount.Empty} empty, from {amount.Min} to {amount.Max}"); // 2 values, 1 empty, from -12.50 to 8431.00
```

## Skip invalid rows

By default the reader throws at the first row it cannot read and stops. With `InvalidRowAction.Skip` it leaves the row out and goes on with the next line. `InvalidRowAction` is a property of `CsvBehaviour`, so it works with every preset:

```csharp fragment
var skip = CsvBehaviour.Strict() with { InvalidRowAction = InvalidRowAction.Skip };
```

`Skip` leaves out:

- a line with fewer fields than the first line (what throws `MissingFieldCsvException` with `MissingFieldAction.ParseError`);
- a line with a quote in the wrong place (what throws `MalformedCsvException`, for example with `QuotesInsideQuotedFieldAction.ThrowException`);
- a row with a field that does not convert (what throws `CsvConversionException`), including a value out of range for its type, such as `99999999999` for an `int`.

```csharp
using Net.Code.Csv;
using Net.Code.Csv.Impl;

var csv = "Name,Amount\nRent,-12.50\nRefund\nGift,abc\nSalary,8431.00\n";
var schema = new CsvSchemaBuilder().AddString("Name").AddDecimal("Amount").Schema;
var report = new CsvReadReport();
var skip = CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip };

using (var reader = ReadCsv.FromString(new CsvDialect(HasHeaders: true), csv, report, schema, skip))
{
    while (reader.Read())
    {
        Console.WriteLine(reader.GetString(0));
    }
}
// Rent
// Salary

foreach (var rejection in report.Rejections)
{
    Console.WriteLine($"{rejection.Reason} in {rejection.ColumnName} on line {rejection.Lines[0]}: '{rejection.RawValue}'");
}
// MissingField in Amount on line 3: 'Refund'
// Conversion in Amount on line 4: 'abc'
```

With a schema, a data reader that skips converts every column in `Read()`, because it cannot take back a row it has already returned. Without a schema, the data reader cannot know a value is wrong; typed reading (`FromString<T>` and the other generic methods, and `AsEnumerable<T>()`) converts the row before returning it, with or without a schema.

`Skip` does not leave out:

- a bad header line: it still throws, because the reader cannot know the columns without it;
- a failure that does not come from one field, such as an exception in a record's constructor.

After a malformed quote the reader goes on after the next line break, even one inside a quoted field further on the bad line. The rest of that field is then read as a line of its own, as with `QuotesInsideQuotedFieldAction.AdvanceToNextLine`.

Use `Skip` together with a report. Without one, rows are left out silently and nothing tells you how many.

## Cost

Without a report and with `InvalidRowAction.Throw`, the default, reading does the same work as before. With a report, each row is counted and each field is looked at for the statistics. With a schema and a report or `Skip`, the data reader converts each field once, in `Read()`, and keeps the values of the current row: the getters, `GetValue`, `GetValues`, the indexers, `IsDBNull` and `AsEnumerable(Type)` return them without converting again. `AsEnumerable<T>()` over such a reader converts the row a second time to build the object; typed reading with a report (`FromString<T>(dialect, input, report)` and the other generic methods) converts once.
