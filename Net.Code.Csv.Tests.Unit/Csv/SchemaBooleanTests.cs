using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class SchemaBooleanTests
{
    public record Flags(string Name, bool Active, bool? Optional);

    private const string Data = "Name,Active,Optional\nfoo,true,False\nbar,False,\n";

    private static IDataReader Reader(CsvSchema schema)
        => ReadCsv.FromString(Data, hasHeaders: true, schema: schema);

    [Test]
    public async Task AsEnumerable_WithSchemaFromType_BoolWithoutCsvFormat_ParsesTrueFalse()
    {
        using var reader = Reader(Schema.From<Flags>());

        var items = reader.AsEnumerable<Flags>().ToArray();

        await Assert.That(items).IsEquivalentTo([new Flags("foo", true, false), new Flags("bar", false, null)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetBoolean_WithSchemaFromType_BoolWithoutCsvFormat_ParsesTrueFalse()
    {
        using var reader = Reader(Schema.From<Flags>());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetBoolean(1)).IsTrue();
        await Assert.That(reader.GetBoolean(2)).IsFalse();
    }

    [Test]
    public async Task GetValue_WithBuilderAddBooleanNullFormat_ParsesTrueFalse()
    {
        var schema = new CsvSchemaBuilder()
            .AddString("Name")
            .AddBoolean("Active", format: null)
            .AddBoolean("Optional", format: null, allowNull: true)
            .Schema;
        using var reader = Reader(schema);

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetValue(1)).IsTrue();
        await Assert.That(reader.GetValue(2)).IsFalse();
    }
}
