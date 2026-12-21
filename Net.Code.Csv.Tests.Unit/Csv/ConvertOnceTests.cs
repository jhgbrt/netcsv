using System.Data;
using System.Threading.Tasks;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// With a schema and a read report or <see cref="InvalidRowAction.Skip"/>, <c>Read()</c> converts every field of the
/// row; the getters then return those values instead of converting again (convert-once-with-report). Each test counts
/// the calls of a schema column's converter.
/// </summary>
public class ConvertOnceTests
{
    private sealed class Counting
    {
        public int Calls;

        public CsvSchema Schema() => new CsvSchemaBuilder()
            .Add<int>("Id", s => { Calls++; return int.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture); }, allowNull: false)
            .AddString("Name")
            .Schema;
    }

    private const string Input = "Id,Name\n1,a\n2,b\n3,c\n";

    private static CsvBehaviour Skip => CsvBehaviour.Default with { InvalidRowAction = InvalidRowAction.Skip };

    private static IDataReader Open(string input, CsvSchema schema, CsvReadReport report, CsvBehaviour behaviour = null)
        => report is null
            ? ReadCsv.FromString(new CsvDialect(HasHeaders: true), input, schema, behaviour)
            : ReadCsv.FromString(new CsvDialect(HasHeaders: true), input, report, schema, behaviour);

    // Every getter that converts, called on every row.
    private static List<object> ReadWithEveryGetter(IDataReader reader)
    {
        var values = new List<object>();
        var row = new object[2];
        while (reader.Read())
        {
            values.Add(reader.GetInt32(0));
            values.Add(reader.GetValue(0));
            values.Add(reader[0]);
            values.Add(reader["Id"]);
            values.Add(reader.IsDBNull(0));
            reader.GetValues(row);
            values.Add(row[0]);
        }
        return values;
    }

    [Test]
    public async Task WithReport_EachFieldIsConvertedOnce()
    {
        var counting = new Counting();
        using var reader = Open(Input, counting.Schema(), new CsvReadReport());

        var values = ReadWithEveryGetter(reader);

        await Assert.That(counting.Calls).IsEqualTo(3);
        await Assert.That(values).IsEquivalentTo(new object[] { 1, 1, 1, 1, false, 1, 2, 2, 2, 2, false, 2, 3, 3, 3, 3, false, 3 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task WithSkip_EachFieldIsConvertedOnce()
    {
        var counting = new Counting();
        using var reader = Open(Input, counting.Schema(), report: null, Skip);

        ReadWithEveryGetter(reader);

        await Assert.That(counting.Calls).IsEqualTo(3);
    }

    [Test]
    public async Task WithReport_ReportStillHasTheStatistics()
    {
        var counting = new Counting();
        var report = new CsvReadReport();
        using (var reader = Open(Input, counting.Schema(), report))
        {
            ReadWithEveryGetter(reader);
        }

        var id = report.Columns.Single(c => c.Name == "Id");
        await Assert.That(id.NonEmpty).IsEqualTo(3);
        await Assert.That(id.Min).IsEqualTo(1);
        await Assert.That(id.Max).IsEqualTo(3);
    }

    [Test]
    public async Task WithoutReport_GettersConvertOnEveryCall()
    {
        // The default path keeps no values: each getter converts, as before.
        var counting = new Counting();
        using var reader = Open(Input, counting.Schema(), report: null);

        ReadWithEveryGetter(reader);

        await Assert.That(counting.Calls).IsEqualTo(3 * 6);
    }

    [Test]
    public async Task WithReport_AsEnumerableOfType_ConvertsOnce()
    {
        var counting = new Counting();
        using var reader = Open(Input, counting.Schema(), new CsvReadReport());

        var items = reader.AsEnumerable(typeof(Item)).Cast<Item>().ToList();

        await Assert.That(items).IsEquivalentTo([new Item(1, "a"), new Item(2, "b"), new Item(3, "c")], CollectionOrdering.Matching);
        await Assert.That(counting.Calls).IsEqualTo(3);
    }

    public record Item(int Id, string Name);

    [Test]
    public async Task WithSkip_RowAfterARejectedRow_HasItsOwnValues()
    {
        var counting = new Counting();
        using var reader = Open("Id,Name\n1,a\nx,b\n3,c\n", counting.Schema(), report: null, Skip);

        var ids = new List<int>();
        while (reader.Read()) ids.Add(reader.GetInt32(0));

        await Assert.That(ids).IsEquivalentTo([1, 3], CollectionOrdering.Matching);
        await Assert.That(counting.Calls).IsEqualTo(3);
    }

    [Test]
    public async Task WithReportAndThrow_FieldThatDoesNotConvert_StillThrowsInEveryGetter()
    {
        var counting = new Counting();
        using var reader = Open("Id,Name\nx,a\n", counting.Schema(), new CsvReadReport());

        await Assert.That(reader.Read()).IsTrue();
        Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(0));
        Assert.ThrowsExactly<CsvConversionException>(() => reader.GetValue(0));
    }

    [Test]
    public async Task WithReport_EmptyField_IsNullAndDefault()
    {
        var counting = new Counting();
        using var reader = Open("Id,Name\n,a\n", counting.Schema(), new CsvReadReport());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetValue(0)).IsNull();
        await Assert.That(reader.IsDBNull(0)).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(0);
        await Assert.That(counting.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task WithReport_TextColumnReadAsNumber_ConvertsTheText()
    {
        // GetInt32 on a string column converts the text, as without a report; the kept value is the string.
        var schema = new CsvSchemaBuilder().AddString("Id").AddString("Name").Schema;
        using var reader = Open("Id,Name\n12,a\n", schema, new CsvReadReport());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetInt32(0)).IsEqualTo(12);
        await Assert.That(reader.GetString(0)).IsEqualTo("12");
        await Assert.That(reader.GetValue(0)).IsEqualTo("12");
    }

    [Test]
    public async Task WithReport_SeveralResultSets_EachHasItsOwnValues()
    {
        var first = new Counting();
        var second = new Counting();
        using var reader = ReadCsv.FromString(
            new CsvDialect(HasHeaders: true), "Id,Name\n1,a\n\nId,Name\n7,b\n8,c\n", new CsvReadReport(),
            new[] { first.Schema(), second.Schema() },
            CsvBehaviour.Default with { EmptyLineAction = EmptyLineAction.NextResult });

        var ids = new List<object>();
        do
        {
            while (reader.Read()) ids.Add(reader.GetValue(0));
        }
        while (reader.NextResult());

        await Assert.That(ids).IsEquivalentTo(new object[] { 1, 7, 8 }, CollectionOrdering.Matching);
        await Assert.That(first.Calls).IsEqualTo(1);
        await Assert.That(second.Calls).IsEqualTo(2);
    }
}
