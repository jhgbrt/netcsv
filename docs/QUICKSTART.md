# Quickstart

This page reads a small CSV file in the two ways the library offers, then writes it back. It assumes you have [installed the package](INSTALL.md).

The examples read this file, `people.csv`:

```csv
FirstName,LastName,BirthDate
John,Peterson,1980-05-14
Jane,Doe,1975-03-15
```

The first line holds the column names, so every example passes `hasHeaders: true`. Without it, the library treats the first line as data.

## Read into a record

Describe a line with a record or class, then ask for a sequence of it. Each column is matched to the constructor parameter or property with the same name:

```csharp
using Net.Code.Csv;

foreach (var person in ReadCsv.FromFile<Person>("people.csv", hasHeaders: true))
{
    Console.WriteLine($"{person.FirstName} {person.LastName} was born on {person.BirthDate:d}");
}

record Person(string FirstName, string LastName, DateTime BirthDate);
```

The file is read lazily, one line per iteration, so a large file does not have to fit in memory. Call `ToList()` on the result to read it all at once.

[Reading into your own types](TYPED_READING.md) explains how columns are matched, how to read dates and booleans in other formats, and how empty fields become `null`.

## Read with a data reader

`ReadCsv.FromFile` without a type argument returns an `IDataReader`. Step through it with `Read`, as with any ADO.NET reader, and dispose of it when you are done:

```csharp
using Net.Code.Csv;

using var reader = ReadCsv.FromFile("people.csv", hasHeaders: true);
while (reader.Read())
{
    var firstName = reader.GetString(reader.GetOrdinal("FirstName"));
    var birthDate = reader.GetDateTime(reader.GetOrdinal("BirthDate"));
    Console.WriteLine($"{firstName}: {birthDate:d}");
}
```

Every field is read as text; `GetDateTime`, `GetInt32` and the other typed getters convert it when you ask. [Reading with a data reader](READING.md) covers the rest of the reader.

## Write

`WriteCsv.ToFile` writes a sequence of objects, one line per object and one column per public property:

```csharp
using Net.Code.Csv;

var people = new[]
{
    new Person("John", "Peterson", new DateTime(1980, 5, 14)),
    new Person("Jane", "Doe", new DateTime(1975, 3, 15)),
};

WriteCsv.ToFile(people, "people.csv", hasHeaders: true);

record Person(string FirstName, string LastName, [CsvFormat("yyyy-MM-dd")] DateTime BirthDate);
```

`[CsvFormat]` sets the format of the date, so the file matches the one at the top of this page. [Writing](WRITING.md) covers streams, strings, appending and asynchronous sources.

## Other sources

Every method above has a variant for a `Stream` and one for a `string`: `ReadCsv.FromStream`, `ReadCsv.FromString`, `WriteCsv.ToStream` and `WriteCsv.ToString`. They take the same options.

## Where to go next

Most real files differ from the defaults somewhere: a semicolon as the delimiter, no header line, quotes inside quoted fields. [Layout and behaviour](OPTIONS.md) lists every option.
