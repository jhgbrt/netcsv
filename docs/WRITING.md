# Writing

`WriteCsv` writes a sequence of objects as CSV: one line per object, one column per public property, in the order the properties are declared.

```csharp
using Net.Code.Csv;

var people = new[]
{
    new Person("John", 42, "Ghent"),
    new Person("Jane", 37, "Leuven"),
};

Console.Write(WriteCsv.ToString(people, hasHeaders: true));
// Name,Age,City
// John,42,Ghent
// Jane,37,Leuven

record Person(string Name, int Age, string City);
```

## Targets

| Method | Writes to |
|---|---|
| `WriteCsv.ToFile(items, path)` | A file. It is replaced, unless you pass `append: true`. |
| `WriteCsv.ToStream(items, stream)` | A stream, which stays open afterwards. |
| `WriteCsv.ToString(items)` | A string that the method returns. |

`ToFile` and `ToStream` write UTF-8 with a byte order mark unless you pass another `encoding:`.

### Appending to a file

With `append: true`, `ToFile` adds lines to the end of an existing file. It writes the header line only when the file is new or empty, so you can append in a loop and keep `hasHeaders: true`:

```csharp
using Net.Code.Csv;

foreach (var batch in new[] { new[] { new Reading("A", 1.5) }, new[] { new Reading("B", 2.25) } })
{
    WriteCsv.ToFile(batch, "readings.csv", hasHeaders: true, append: true);
}

record Reading(string Sensor, double Value);
```

### Asynchronous sources

`ToStream` also accepts an `IAsyncEnumerable<T>`, and then returns a `Task`:

```csharp
using Net.Code.Csv;

await using var stream = File.Create("readings.csv");
await WriteCsv.ToStream(ReadSensors(), stream, hasHeaders: true);

static async IAsyncEnumerable<Reading> ReadSensors()
{
    for (var i = 0; i < 3; i++)
    {
        await Task.Delay(10);
        yield return new Reading($"S{i}", i * 1.5);
    }
}

record Reading(string Sensor, double Value);
```

## Quoting

A field is put between quotes only when it needs to be: when it contains the delimiter, a quote or a line break. A quote inside a quoted field is doubled.

```csharp
using Net.Code.Csv;

var notes = new[] { new Note(1, "Plain"), new Note(2, "Doe, Jane"), new Note(3, "Say \"hi\"") };
Console.Write(WriteCsv.ToString(notes));
// 1,Plain
// 2,"Doe, Jane"
// 3,"Say ""hi"""

record Note(int Id, string Text);
```

Pass `quote:` to use another quote character, and `escape:` to escape quotes with another character instead of doubling them.

## Values

- `null` is written as an empty field.
- Numbers and dates are written in the culture you pass as `cultureInfo:`, or the invariant culture without it.
- Dates are written in the round-trip format `O` and booleans as `True` and `False`, unless `[CsvFormat]` sets another format, as for [reading](TYPED_READING.md#dates-times-and-booleans-in-other-formats).
- `[Column("name")]` sets the header of a column.
- Any other type is written with its `TypeConverter`; see [Custom types](CUSTOM_TYPES.md).

```csharp
using Net.Code.Csv;

var events = new[] { new Event("Start", new DateTime(2024, 3, 15, 9, 30, 0), true, null) };
Console.Write(WriteCsv.ToString(events, hasHeaders: true));
// Name,At,Public,Note
// Start,2024-03-15T09:30:00.0000000,True,

record Event(string Name, DateTime At, bool Public, string? Note);
```

A file that uses a comma as the decimal separator usually uses a semicolon between fields. Change both together:

```csharp
using System.Globalization;
using Net.Code.Csv;

var products = new[] { new Product("Coffee", 3.5m), new Product("Tea", 2.75m) };
Console.Write(WriteCsv.ToString(products, delimiter: ';', hasHeaders: true, cultureInfo: CultureInfo.GetCultureInfo("nl-BE")));
// Name;Price
// Coffee;3,5
// Tea;2,75

record Product(string Name, decimal Price);
```

## Options

| Parameter | Default | Meaning |
|---|---|---|
| `delimiter` | `,` | The character between fields. |
| `quote` | `"` | The character around fields that need quoting. |
| `escape` | `"` | The character written before a quote inside a quoted field. |
| `hasHeaders` | `false` | Write a header line with the column names first. |
| `encoding` | UTF-8 | `ToFile` and `ToStream` only. |
| `append` | `false` | `ToFile` only. Add to the file instead of replacing it. |
| `cultureInfo` | invariant | The culture for numbers and dates. |
