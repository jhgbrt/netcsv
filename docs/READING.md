# Reading with a data reader

`ReadCsv.FromFile`, `ReadCsv.FromStream` and `ReadCsv.FromString` return an `IDataReader`: the ADO.NET interface for reading rows forward, one at a time. Use it when you want field-by-field control, when the columns are not known at compile time, or when you pass the data to code that already takes an `IDataReader`, such as `DataTable.Load` or `SqlBulkCopy`.

To map lines straight to your own types instead, see [Reading into your own types](TYPED_READING.md).

## Open a reader

```csharp
using System.Text;
using Net.Code.Csv;

// From a file. The encoding is detected when you do not give one.
using var fromFile = ReadCsv.FromFile("people.csv", hasHeaders: true);

// From a stream. The stream stays open when the reader is disposed.
using var stream = File.OpenRead("people.csv");
using var fromStream = ReadCsv.FromStream(stream, encoding: Encoding.UTF8, hasHeaders: true);

// From a string.
using var fromString = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
```

Dispose of the reader when you are done: for `FromFile` it holds the file open. For `FromStream` it does not close the stream; that remains your job.

### Encoding

When you pass no encoding, `FromFile` and `FromStream` look at the first 16 KB of the data to guess it. A byte order mark always wins. Text that is plain ASCII in that sample is read as UTF-8. A stream that cannot seek is read as UTF-8, because the guess would consume data that cannot be read again. Pass `encoding:` when you know it; that is faster and never wrong.

## Read the fields

`Read` moves to the next line and returns `false` after the last one. Fields are addressed by position or, through `GetOrdinal`, by name:

```csharp
using Net.Code.Csv;

var csv = "Name,Age,City\nJohn,42,Ghent\nJane,37,Leuven";

using var reader = ReadCsv.FromString(csv, hasHeaders: true);
var age = reader.GetOrdinal("Age");
while (reader.Read())
{
    Console.WriteLine($"{reader.GetString(0)} {reader.GetInt32(age)} {reader["City"]}");
}
// John 42 Ghent
// Jane 37 Leuven
```

Every field is text until you ask for something else. `GetInt32`, `GetDecimal`, `GetDateTime`, `GetBoolean`, `GetGuid` and the other typed getters convert the text when you call them, using the culture you pass as `cultureInfo:` (the invariant culture by default). A field that cannot be converted throws a [`CsvConversionException`](ERRORS.md#conversion-errors), a `FormatException` that says which line and column failed.

To get typed values from `GetValue` and the indexer as well, give the reader a [schema](SCHEMAS.md).

`reader.GetLineNumber()` gives the line where the current record starts, counting from 1, the same way the [errors](ERRORS.md) count: every line of the file counts, including the header, empty and comment lines and the line breaks inside quoted fields.

```csharp
using Net.Code.Csv;

using var reader = ReadCsv.FromString("Name,Age\n\nJohn,42", hasHeaders: true);
reader.Read();
Console.WriteLine(reader.GetLineNumber()); // 3
```

## Column names

With `hasHeaders: true`, the first line gives the column names. Without it, the first line is data and the columns are named `Column0`, `Column1` and so on.

```csharp
using Net.Code.Csv;

using var reader = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
Console.WriteLine(string.Join(", ", reader.GetFieldHeaders())); // Name, Age
Console.WriteLine(reader.FieldCount); // 2
```

`GetOrdinal` and the indexer find a column by its exact name first, then ignoring case, and throw an `ArgumentException` for a name that is not there. `GetFieldHeaders` is an extension method on `IDataReader` in the `Net.Code.Csv` namespace.

## Read rows as dynamic objects

`AsEnumerable()` turns the remaining rows into `dynamic` objects with one property per column. The values are strings, unless the reader has a schema:

```csharp
using Net.Code.Csv;

using var reader = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
foreach (var row in reader.AsEnumerable())
{
    Console.WriteLine($"{row.Name} is {row.Age}"); // John is 42
}
```

## Load into a DataTable

The reader works with any API that takes an `IDataReader`:

```csharp
using System.Data;
using Net.Code.Csv;

using var reader = ReadCsv.FromString("Name,Age\nJohn,42\nJane,37", hasHeaders: true);
var table = new DataTable();
table.Load(reader);
Console.WriteLine(table.Rows.Count); // 2
```

## Options

The examples on this page use the defaults: a comma between fields, double quotes around fields that need them, and `#` at the start of a comment line. [Layout and behaviour](OPTIONS.md) lists every option and its default.
