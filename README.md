[![CI](https://github.com/co-creative/netcsv/actions/workflows/ci.yml/badge.svg)](https://github.com/co-creative/netcsv/actions/workflows/ci.yml)
[![Downloads](https://img.shields.io/nuget/dt/Net.Code.Csv.svg)](https://www.nuget.org/packages/Net.Code.Csv)
[![Docs](https://img.shields.io/badge/docs-co-creative.github.io%2Fnetcsv-blue)](https://co-creative.github.io/netcsv/)

This CSV parser is a from-the-ground-up rewrite of the 
LumenWorks.Framework.IO parser. There were a few itches:

- First of all, I had a buggy CSV with double quotes inside
  double quoted fields. As I had no control over the input and
  it was virtually impossible to sanitize, I tried to modify the
  LumenWorks source code to fix this. However, I ended up rewriting
  the whole thing. The unit tests are actually the only code that
  was (almost) not touched :-)
- I wanted to add a more flexible way to convert string values to
  actual types. 
    
How to use?
===========

Install the [Net.Code.Csv](https://www.nuget.org/packages/Net.Code.Csv) package and add:

```csharp
using Net.Code.Csv;
```

Reading with a DataReader
-------------------------

The static methods on `ReadCsv` return an `IDataReader`:

```csharp
using var reader = ReadCsv.FromFile("path/to/file.csv", hasHeaders: true);
while (reader.Read())
{
    var name = reader.GetString(reader.GetOrdinal("Name"));
    var birthDate = DateTime.Parse(reader.GetString(reader.GetOrdinal("BirthDate")));
}
```

You can also read from a stream (`ReadCsv.FromStream`) or a string (`ReadCsv.FromString`).

Reading typed records
---------------------

The generic overloads map each line to an instance of a type, using the property names
(or constructor parameter names) to find the matching columns:

```csharp
record Person(string Name, [CsvFormat("yyyyMMdd")] DateTime BirthDate, [CsvFormat("yes|no")] bool IsActive);

foreach (var person in ReadCsv.FromFile<Person>("path/to/file.csv", hasHeaders: true))
{
    Console.WriteLine(person);
}
```

`[CsvFormat]` is optional. It sets the format for dates, times and booleans
(for booleans, `"true|false"` form, e.g. `"yes|no"` or `"Y|N"`).

Inspecting an unknown file
--------------------------

`CsvInspector` detects the delimiter, header, encoding, number and date formats and column
types of a file you have not seen before, says how sure it is, and lists the lines that do not fit.
Its dialect reads the file back:

```csharp
var inspection = CsvInspector.InspectFile("path/to/file.csv");
Console.Write(inspection);   // a short text report
foreach (var row in ReadCsv.FromFile<Row>(inspection.Dialect, "path/to/file.csv"))
{
    Console.WriteLine(row);
}
```

Read reports
------------

Pass a `CsvReadReport` to see what a read did: rows read and rejected, why, on which lines,
and the range of each column. With `InvalidRowAction.Skip` the reader leaves out bad rows
instead of throwing, and the report lists them:

```csharp
var report = new CsvReadReport();
var skip = CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip };
var rows = ReadCsv.FromFile<Row>(inspection.Dialect, "path/to/file.csv", report, skip).ToList();
Console.Write(report);   // a short text report
```

From the shell: netcsv
----------------------

The `netcsv` .NET tool runs the inspection from the shell, writes a JSON schema contract or a
C# record for a file, and validates a file against a contract (exit code 1 when rows do not fit).
`--json` gives machine-readable output for scripts and agents:

```sh
dotnet tool install -g Net.Code.Csv.Tool
netcsv inspect path/to/file.csv
netcsv schema path/to/file.csv --out file.schema.json
netcsv schema path/to/file.csv --csharp Row
netcsv validate path/to/file.csv --schema file.schema.json
```

See [The netcsv command](https://co-creative.github.io/netcsv/CLI.html).

For agents in hosts without a shell, `netcsv mcp` runs the same inspection, schema export and validation, plus a
parsed preview of the rows, as read-only MCP tools, limited to the folders given with `--root`. See
[The netcsv MCP server](https://co-creative.github.io/netcsv/MCP.html).

In the browser: the playground
------------------------------

The [playground](https://co-creative.github.io/netcsv/playground/) opens a CSV file in your browser, without uploading it,
and shows it as a sheet: the detected dialect (editable), a type per column, sorting and filters by typed value, the
rows that do not fit, and the schema contract, C# record or filtered rows to take away. See
[The playground](https://co-creative.github.io/netcsv/PLAYGROUND.html).

Writing
-------

```csharp
WriteCsv.ToFile(people, "path/to/output.csv", hasHeaders: true);
var text = WriteCsv.ToString(people, hasHeaders: true);
```

Options
-------

The examples above assume common defaults for the CSV layout and behaviour; all of them
can be changed through optional parameters. Layout parameters include the encoding
(detected automatically when not given), the quote, delimiter, escape and comment characters,
and whether the file has a header line. Behaviour parameters control trimming, missing
fields, empty lines and quotes inside quoted fields. `CsvBehaviour.Strict()` and
`CsvBehaviour.Forgiving()` are ready-made presets.

The full documentation, with installation instructions, is at [co-creative.github.io/netcsv](https://co-creative.github.io/netcsv/).
Background on the design is in [docs/design](docs/design/README.md).
