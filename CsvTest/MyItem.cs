using System;

namespace CsvTest
{
    // CsvHelper generates its mapping code at compile time, for partial types with this attribute.
    [CsvHelper.CsvRecord]
    public partial record MyItem(
        string First,
        string Last,
        DateTime BirthDate,
        int Quantity,
        decimal Price,
        string Description,
        int IntValue,
        double DoubleValue,
        TimeSpan Duration);
}
