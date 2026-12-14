# Custom types

A property does not have to be one of the built-in types. For any other type, Net.Code.Csv asks .NET for the type's [`TypeConverter`](https://learn.microsoft.com/dotnet/api/system.componentmodel.typeconverter) and uses it to convert between the field text and the value, in both directions. Enums work this way without any extra code.

## Enums

An enum field is read by name, ignoring case, and written by name:

```csharp
using Net.Code.Csv;

var csv = "Id,Status\n1,Open\n2,closed";

var tickets = ReadCsv.FromString<Ticket>(csv, hasHeaders: true).ToList();
Console.WriteLine(tickets[1].Status); // Closed
Console.Write(WriteCsv.ToString(tickets));
// 1,Open
// 2,Closed

record Ticket(int Id, Status Status);
enum Status { Open, Closed }
```

## Your own type

Suppose a column holds an amount with its currency, such as `EUR 12.50`. Write a `TypeConverter` that converts from and to `string`, and attach it to the type with `[TypeConverter]`:

```csharp
using System.ComponentModel;
using System.Globalization;
using Net.Code.Csv;

var csv = "Id,Amount\n1,EUR 12.50\n2,USD 3.10";

foreach (var payment in ReadCsv.FromString<Payment>(csv, hasHeaders: true))
{
    Console.WriteLine($"{payment.Id}: {payment.Amount.Value} in {payment.Amount.Currency}");
}
// 1: 12.50 in EUR
// 2: 3.10 in USD

record Payment(int Id, Amount Amount);

[TypeConverter(typeof(AmountConverter))]
record struct Amount(string Currency, decimal Value);

class AmountConverter : TypeConverter
{
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
        => sourceType == typeof(string);

    public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType)
        => destinationType == typeof(string);

    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    {
        var parts = ((string)value).Split(' ');
        return new Amount(parts[0], decimal.Parse(parts[1], culture));
    }

    public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
        => value is Amount amount && destinationType == typeof(string)
            ? $"{amount.Currency} {amount.Value.ToString(culture)}"
            : base.ConvertTo(context, culture, value, destinationType);
}
```

`ConvertFrom` reads a field and `ConvertTo` writes one. Both receive the culture you pass to `ReadCsv` or `WriteCsv` as `cultureInfo:`, or the invariant culture without it.

When you cannot change the type, register the converter at startup instead:

```csharp fragment
TypeDescriptor.AddAttributes(typeof(Amount), new TypeConverterAttribute(typeof(AmountConverter)));
```
