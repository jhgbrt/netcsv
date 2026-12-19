# Schemas

A schema tells a data reader the name and type of each column. Without one, every field is a string until you call a typed getter such as `GetInt32`. With one, `GetValue`, the indexer and `GetFieldType` return the real types, and an empty field in a column that allows `null` reads as `DBNull`.

You do not need a schema to [read into your own types](TYPED_READING.md): the generic `ReadCsv` methods build one from the type. A schema is for the data reader, and for files with [more than one result set](MULTIPLE_RESULT_SETS.md).

For a file you do not know yet, [inspect it](INSPECTING.md#from-inspection-to-a-record) and take the schema from the inspection with `ToSchema()`, or have it write a record with `ToCSharp`.

## A schema from a type

`Schema.From<T>()` builds the schema from the public properties of `T`, with the same rules as typed reading: the property names (or `[Column]` names), their types, and their `[CsvFormat]` formats.

```csharp
using Net.Code.Csv;

using var reader = ReadCsv.FromString("Name,Age\nJohn,42\nJane,", hasHeaders: true, schema: Schema.From<Person>());
while (reader.Read())
{
    Console.WriteLine($"{reader["Name"]}: {reader.GetFieldType(1).Name} {(reader.IsDBNull(1) ? "null" : reader.GetValue(1))}");
}
// John: Int32 42
// Jane: Int32 null

record Person(string Name, int? Age);
```

When the file has a header line, the schema columns are matched to the file columns by name, so their order does not have to agree.

## A schema built by hand

`CsvSchemaBuilder` builds a schema one column at a time, for when there is no type to describe the file:

```csharp
using System.Globalization;
using Net.Code.Csv;

var schema = new CsvSchemaBuilder(CultureInfo.InvariantCulture)
    .AddString("FirstName")
    .AddString("LastName", allowNull: true)
    .AddDateTime("BirthDate", format: "yyyy-MM-dd")
    .AddBoolean("IsActive", "Y", "N")
    .Schema;

using var reader = ReadCsv.FromString("FirstName,LastName,BirthDate,IsActive\nJohn,Peterson,1980-05-14,Y", hasHeaders: true, schema: schema);
reader.Read();
Console.WriteLine(((DateTime)reader.GetValue(2)).Year); // 1980
Console.WriteLine(reader.GetValue(3)); // True
```

There is an `Add` method for each built-in type: `AddString`, `AddBoolean`, `AddChar`, `AddByte`, `AddSByte`, `AddInt16` to `AddUInt64`, `AddSingle`, `AddDouble`, `AddDecimal`, `AddGuid`, `AddDateTime`, `AddDateTimeOffset` and `AddTimeSpan`. Each takes `allowNull`; the date, time and boolean methods also take a format. The generic `Add<T>` takes your own conversion function, which receives the field as a `ReadOnlySpan<char>`.

## Culture

The culture that converts numbers and dates in schema columns is the one given to `CsvSchemaBuilder`. `Schema.From<T>()` uses the invariant culture. For a file in another culture, build the schema from the type with a builder for that culture:

```csharp
using System.Globalization;
using Net.Code.Csv;

var schema = new CsvSchemaBuilder(CultureInfo.GetCultureInfo("nl-BE")).From<Product>().Schema;

using var reader = ReadCsv.FromString("Name;Price\nCoffee;3,50", delimiter: ';', hasHeaders: true, schema: schema);
reader.Read();
Console.WriteLine(reader.GetValue(1)); // 3.50

record Product(string Name, decimal Price);
```
