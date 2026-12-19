using System.Data;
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

    [Fact]
    public void WithReport_EachFieldIsConvertedOnce()
    {
        var counting = new Counting();
        using var reader = Open(Input, counting.Schema(), new CsvReadReport());

        var values = ReadWithEveryGetter(reader);

        Assert.Equal(3, counting.Calls);
        Assert.Equal(new object[] { 1, 1, 1, 1, false, 1, 2, 2, 2, 2, false, 2, 3, 3, 3, 3, false, 3 }, values);
    }

    [Fact]
    public void WithSkip_EachFieldIsConvertedOnce()
    {
        var counting = new Counting();
        using var reader = Open(Input, counting.Schema(), report: null, Skip);

        ReadWithEveryGetter(reader);

        Assert.Equal(3, counting.Calls);
    }

    [Fact]
    public void WithReport_ReportStillHasTheStatistics()
    {
        var counting = new Counting();
        var report = new CsvReadReport();
        using (var reader = Open(Input, counting.Schema(), report))
        {
            ReadWithEveryGetter(reader);
        }

        var id = report.Columns.Single(c => c.Name == "Id");
        Assert.Equal(3, id.NonEmpty);
        Assert.Equal(1, id.Min);
        Assert.Equal(3, id.Max);
    }

    [Fact]
    public void WithoutReport_GettersConvertOnEveryCall()
    {
        // The default path keeps no values: each getter converts, as before.
        var counting = new Counting();
        using var reader = Open(Input, counting.Schema(), report: null);

        ReadWithEveryGetter(reader);

        Assert.Equal(3 * 6, counting.Calls);
    }

    [Fact]
    public void WithReport_AsEnumerableOfType_ConvertsOnce()
    {
        var counting = new Counting();
        using var reader = Open(Input, counting.Schema(), new CsvReadReport());

        var items = reader.AsEnumerable(typeof(Item)).Cast<Item>().ToList();

        Assert.Equal([new Item(1, "a"), new Item(2, "b"), new Item(3, "c")], items);
        Assert.Equal(3, counting.Calls);
    }

    public record Item(int Id, string Name);

    [Fact]
    public void WithSkip_RowAfterARejectedRow_HasItsOwnValues()
    {
        var counting = new Counting();
        using var reader = Open("Id,Name\n1,a\nx,b\n3,c\n", counting.Schema(), report: null, Skip);

        var ids = new List<int>();
        while (reader.Read()) ids.Add(reader.GetInt32(0));

        Assert.Equal([1, 3], ids);
        Assert.Equal(3, counting.Calls);
    }

    [Fact]
    public void WithReportAndThrow_FieldThatDoesNotConvert_StillThrowsInEveryGetter()
    {
        var counting = new Counting();
        using var reader = Open("Id,Name\nx,a\n", counting.Schema(), new CsvReadReport());

        Assert.True(reader.Read());
        Assert.Throws<CsvConversionException>(() => reader.GetInt32(0));
        Assert.Throws<CsvConversionException>(() => reader.GetValue(0));
    }

    [Fact]
    public void WithReport_EmptyField_IsNullAndDefault()
    {
        var counting = new Counting();
        using var reader = Open("Id,Name\n,a\n", counting.Schema(), new CsvReadReport());

        Assert.True(reader.Read());
        Assert.Null(reader.GetValue(0));
        Assert.True(reader.IsDBNull(0));
        Assert.Equal(0, reader.GetInt32(0));
        Assert.Equal(0, counting.Calls);
    }

    [Fact]
    public void WithReport_TextColumnReadAsNumber_ConvertsTheText()
    {
        // GetInt32 on a string column converts the text, as without a report; the kept value is the string.
        var schema = new CsvSchemaBuilder().AddString("Id").AddString("Name").Schema;
        using var reader = Open("Id,Name\n12,a\n", schema, new CsvReadReport());

        Assert.True(reader.Read());
        Assert.Equal(12, reader.GetInt32(0));
        Assert.Equal("12", reader.GetString(0));
        Assert.Equal("12", reader.GetValue(0));
    }

    [Fact]
    public void WithReport_SeveralResultSets_EachHasItsOwnValues()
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

        Assert.Equal([1, 7, 8], ids);
        Assert.Equal(1, first.Calls);
        Assert.Equal(2, second.Calls);
    }
}
