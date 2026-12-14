# Multiple result sets

Some files hold more than one table, separated by an empty line. Each table has its own header line:

```csv
Id;Customer;OrderDate
1;John Doe;2023-01-01
2;Jane Doe;2023-01-02

OrderId;Item;Quantity;Price
1;Item 1;2;50
2;Item 1;1;50
2;Item 2;1;10
```

Read such a file with `emptyLineAction: EmptyLineAction.NextResult`. An empty line then ends the current result set, and `NextResult()` moves the data reader to the next one, as with a database query that returns several tables.

## Field by field

```csharp
using Net.Code.Csv;

var csv = "Id;Customer\n1;John Doe\n2;Jane Doe\n\nOrderId;Item\n1;Item 1\n2;Item 2";

using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult);
while (reader.Read())
{
    Console.WriteLine($"order {reader.GetString(0)} for {reader.GetString(1)}");
}

reader.NextResult();
while (reader.Read())
{
    Console.WriteLine($"line of order {reader.GetString(0)}: {reader.GetString(1)}");
}
// order 1 for John Doe
// order 2 for Jane Doe
// line of order 1: Item 1
// line of order 2: Item 2
```

With `hasHeaders: true`, the first line of each result set is its header line. Several empty lines in a row separate two result sets just like one, and a line break at the end of the file does not start another result set.

## Into your own types

Give the reader one schema per result set, in order, with `Schema.From<T1, T2>()` (or `Schema.From<T1, T2, T3>()`), then read each set with `AsEnumerable<T>()`:

```csharp
using Net.Code.Csv;

var csv = "Id;Customer\n1;John Doe\n2;Jane Doe\n\nOrderId;Item;Quantity\n1;Item 1;2\n2;Item 2;1";

using var reader = ReadCsv.FromString(csv, delimiter: ';', hasHeaders: true,
    emptyLineAction: EmptyLineAction.NextResult, schema: Schema.From<Order, OrderLine>());

var orders = reader.AsEnumerable<Order>().ToList();
reader.NextResult();
var lines = reader.AsEnumerable<OrderLine>().ToList();

Console.WriteLine($"{orders.Count} orders, {lines.Sum(line => line.Quantity)} items"); // 2 orders, 3 items

record Order(int Id, string Customer);
record OrderLine(int OrderId, string Item, int Quantity);
```

For more than three result sets, pass an array of schemas: `schema: new[] { Schema.From<A>(), Schema.From<B>(), Schema.From<C>(), Schema.From<D>() }`.

The generic `ReadCsv.FromFile<T>` and friends read only the first result set. Use the data reader for the others.
