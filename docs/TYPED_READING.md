# Reading into your own types

The generic overloads `ReadCsv.FromFile<T>`, `ReadCsv.FromStream<T>` and `ReadCsv.FromString<T>` turn each line into an instance of `T` and return them as an `IEnumerable<T>`. `T` can be a record, a class with settable properties, or any type whose constructor parameters are named after the columns.

```csharp
using Net.Code.Csv;

var csv = "Name,Age,City\nJohn,42,Ghent\nJane,37,Leuven";

foreach (var person in ReadCsv.FromString<Person>(csv, hasHeaders: true))
{
    Console.WriteLine(person); // Person { Name = John, Age = 42, City = Ghent }
    break;
}

record Person(string Name, int Age, string City);
```

The sequence is lazy: each line is read and converted when the loop asks for it. Call `ToList()` to read everything at once.

## How columns are matched

With `hasHeaders: true`, each property is matched to the column with the same name, ignoring case. The order of the columns does not matter, and columns that `T` does not mention are skipped:

```csharp
using Net.Code.Csv;

var csv = "city,notes,name,age\nGhent,x,John,42";

var person = ReadCsv.FromString<Person>(csv, hasHeaders: true).Single();
Console.WriteLine(person); // Person { Name = John, Age = 42, City = Ghent }

record Person(string Name, int Age, string City);
```

A column whose name matches exactly wins over one that differs only in case. A property without a column of its name takes the column at its own position instead, which is rarely what you want: when a read fails with a [`CsvConversionException`](ERRORS.md#conversion-errors), check the header names first.

Without a header line, the columns are matched by position: the first column to the first property, and so on.

### Columns with other names

When a column name is not a valid C# name, or you want a different property name, put `[Column]` from `System.ComponentModel.DataAnnotations.Schema` on the property:

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using Net.Code.Csv;

var csv = "Full Name,Order Total\nJohn Peterson,120.50";

var order = ReadCsv.FromString<Order>(csv, hasHeaders: true).Single();
Console.WriteLine(order.Customer); // John Peterson

record Order([property: Column("Full Name")] string Customer, [property: Column("Order Total")] decimal Total);
```

On a positional record, the attribute needs the `property:` target, as above, so that it lands on the property rather than the constructor parameter. The same name is used as the header when you [write](WRITING.md) the type.

## Types

These property types are converted without any help: `string`, `bool`, `char`, every integer type, `float`, `double`, `decimal`, `Guid`, `DateTime`, `DateTimeOffset` and `TimeSpan`, and the nullable form of each. Any other type is converted with its `TypeConverter`; this covers enums and [your own types](CUSTOM_TYPES.md).

Numbers and dates are read in the culture you pass as `cultureInfo:`. Without it, the invariant culture is used: a dot as the decimal separator and dates such as `2024-03-15`.

```csharp
using System.Globalization;
using Net.Code.Csv;

var csv = "Name;Price\nCoffee;3,50";

var product = ReadCsv.FromString<Product>(csv, delimiter: ';', hasHeaders: true, cultureInfo: CultureInfo.GetCultureInfo("nl-BE")).Single();
Console.WriteLine(product.Price); // 3.50

record Product(string Name, decimal Price);
```

## Empty fields and null

An empty field becomes `null` when the property can hold `null`: a reference type such as `string`, or a nullable value type such as `int?`. For a non-nullable value type such as `int`, an empty field cannot be converted and the read throws.

```csharp
using Net.Code.Csv;

var csv = "Name,Age\nJohn,\nJane,37";

foreach (var person in ReadCsv.FromString<Person>(csv, hasHeaders: true))
{
    Console.WriteLine($"{person.Name}: {person.Age?.ToString() ?? "unknown"}");
}
// John: unknown
// Jane: 37

record Person(string Name, int? Age);
```

## Dates, times and booleans in other formats

`[CsvFormat]` sets the format of one property:

- For `DateTime`, `DateTimeOffset` and `TimeSpan`, the value is a .NET [format string](https://learn.microsoft.com/dotnet/standard/base-types/custom-date-and-time-format-strings), such as `yyyyMMdd` or `dd/MM/yyyy HH:mm`.
- For `bool`, the value is the text for `true` and the text for `false`, separated by `|`, such as `yes|no` or `Y|N`.

```csharp
using Net.Code.Csv;

var csv = "Name;IsActive;BirthDate\nJohn;Y;19801105\nJake;N;19750315";

foreach (var user in ReadCsv.FromString<User>(csv, delimiter: ';', hasHeaders: true))
{
    Console.WriteLine($"{user.Name} {user.IsActive} {user.BirthDate:yyyy-MM-dd}");
}
// John True 1980-11-05
// Jake False 1975-03-15

class User
{
    public string Name { get; set; } = "";
    [CsvFormat("Y|N")] public bool IsActive { get; set; }
    [CsvFormat("yyyyMMdd")] public DateTime BirthDate { get; set; }
}
```

The format applies in both directions: [writing](WRITING.md) the same type produces `Y`, `N` and `19801105` again.

## From a data reader

To read typed rows from a data reader you already have, call `AsEnumerable<T>()` on it. This is how you read a file with [more than one result set](MULTIPLE_RESULT_SETS.md):

```csharp
using Net.Code.Csv;

using var reader = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
foreach (var person in reader.AsEnumerable<Person>())
{
    Console.WriteLine(person.Name); // John
}

record Person(string Name, int Age);
```
