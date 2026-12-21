using System.ComponentModel.DataAnnotations.Schema;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class TypedReadingTests
{
    private record Order(
        int Id,
        [property: Column("Order date"), CsvFormat("dd/MM/yyyy")] DateTime OrderDate,
        decimal? Amount);

    [Test]
    public async Task PositionalRecord_WithPropertyAttributes_Maps()
    {
        var input = "Amount,Order date,Id\n12.5,25/12/2026,1\n,03/04/2026,2\n";

        var orders = ReadCsv.FromString<Order>(input, hasHeaders: true).ToList();

        await Assert.That(orders).IsEquivalentTo([new Order(1, new DateTime(2026, 12, 25), 12.5m), new Order(2, new DateTime(2026, 4, 3), null)], CollectionOrdering.Matching);
    }
}
