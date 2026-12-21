using System.Data;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// Typed reading caches one activator per type, header and schema shape. These tests read the same type twice with
/// settings the cache key does not describe (culture, conversion functions) and check that the second read uses its own.
/// Each test has its own types, so no other test can fill the cache first.
/// </summary>
public class CultureAndColumnMatchingTests
{
    private static readonly CultureInfo Belgian = CultureInfo.GetCultureInfo("nl-BE");

    private record PriceA(string Name, double Price);
    private record PriceB(string Name, double Price);
    private record PriceC(string Name, double Price);
    private record PriceD(string Name, double Price);
    private record Code(string Value);
    private record Holder(Code Value);
    private record Person(string Name, int Age, string City);

    [Test]
    public async Task FromString_SameTypeWithAnotherCulture_UsesTheNewCulture()
    {
        var invariant = ReadCsv.FromString<PriceA>("Name;Price\nx;1.5", delimiter: ';', hasHeaders: true).Single();
        var belgian = ReadCsv.FromString<PriceA>("Name;Price\nx;1,5", delimiter: ';', hasHeaders: true, cultureInfo: Belgian).Single();
        var invariantAgain = ReadCsv.FromString<PriceA>("Name;Price\nx;1.5", delimiter: ';', hasHeaders: true).Single();

        await Assert.That(invariant.Price).IsEqualTo(1.5);
        await Assert.That(belgian.Price).IsEqualTo(1.5);
        await Assert.That(invariantAgain.Price).IsEqualTo(1.5);
    }

    [Test]
    public async Task AsEnumerable_SameShapeSchemasWithOtherCultures_UseTheirOwnConverters()
    {
        var invariant = new CsvSchemaBuilder(CultureInfo.InvariantCulture).From<PriceB>().Schema;
        var belgian = new CsvSchemaBuilder(Belgian).From<PriceB>().Schema;

        using var first = ReadCsv.FromString("Name;Price\nx;1.5", delimiter: ';', hasHeaders: true, schema: invariant);
        var a = first.AsEnumerable<PriceB>().Single();
        using var second = ReadCsv.FromString("Name;Price\nx;1,5", delimiter: ';', hasHeaders: true, schema: belgian);
        var b = second.AsEnumerable<PriceB>().Single();

        await Assert.That(a.Price).IsEqualTo(1.5);
        await Assert.That(b.Price).IsEqualTo(1.5);
    }

    [Test]
    public async Task AsEnumerable_SameShapeSchemasWithOtherConversionFunctions_UseTheirOwnFunctions()
    {
        var upper = new CsvSchemaBuilder().Add<Code>("Value", s => new Code(s.ToString().ToUpperInvariant()), false).Schema;
        var lower = new CsvSchemaBuilder().Add<Code>("Value", s => new Code(s.ToString().ToLowerInvariant()), false).Schema;

        using var first = ReadCsv.FromString("Value\nAbC", hasHeaders: true, schema: upper);
        var a = first.AsEnumerable<Holder>().Single();
        using var second = ReadCsv.FromString("Value\nAbC", hasHeaders: true, schema: lower);
        var b = second.AsEnumerable<Holder>().Single();

        await Assert.That(a.Value).IsEqualTo(new Code("ABC"));
        await Assert.That(b.Value).IsEqualTo(new Code("abc"));
    }

    [Test]
    public async Task AsEnumerable_WithoutSchema_UsesTheCultureOfTheReader()
    {
        using var reader = ReadCsv.FromString("Name;Price\nx;1,5", delimiter: ';', hasHeaders: true, cultureInfo: Belgian);

        await Assert.That(reader.AsEnumerable<PriceC>().Single().Price).IsEqualTo(1.5);
    }

    [Test]
    public async Task FromString_ManyThreadsWithTwoCultures_EachGetsItsOwn()
    {
        var results = Enumerable.Range(0, 200).AsParallel().Select(i => i % 2 == 0
            ? ReadCsv.FromString<PriceD>("Name;Price\nx;2.5", delimiter: ';', hasHeaders: true).Single().Price
            : ReadCsv.FromString<PriceD>("Name;Price\nx;2,5", delimiter: ';', hasHeaders: true, cultureInfo: Belgian).Single().Price);

        foreach (var price in results)
        {
            await Assert.That(price).IsEqualTo(2.5);
        }
    }

    [Test]
    public async Task FromString_HeaderInOtherCase_MatchesByName()
    {
        var person = ReadCsv.FromString<Person>("city,notes,NAME,age\nGhent,x,John,42", hasHeaders: true).Single();

        await Assert.That(person).IsEqualTo(new Person("John", 42, "Ghent"));
    }

    [Test]
    public async Task FromString_ExactAndOtherCaseHeaders_PrefersTheExactName()
    {
        var person = ReadCsv.FromString<Person>("name,Name,Age,City\nwrong,John,42,Ghent", hasHeaders: true).Single();

        await Assert.That(person.Name).IsEqualTo("John");
    }

    [Test]
    public async Task GetOrdinal_OtherCase_FindsTheColumnWithAndWithoutSchema()
    {
        using var plain = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
        using var withSchema = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true, schema: Schema.From<Person>());

        await Assert.That(plain.GetOrdinal("age")).IsEqualTo(1);
        await Assert.That(withSchema.GetOrdinal("age")).IsEqualTo(1);
    }

    [Test]
    public void GetOrdinal_UnknownName_ThrowsWithAndWithoutSchema()
    {
        using var plain = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
        using var withSchema = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true, schema: Schema.From<Person>());

        Assert.ThrowsExactly<ArgumentException>(() => plain.GetOrdinal("Missing"));
        Assert.ThrowsExactly<ArgumentException>(() => withSchema.GetOrdinal("Missing"));
    }

    [Test]
    public async Task Indexer_OtherCase_ReturnsTheValue()
    {
        IDataRecord reader = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
        ((IDataReader)reader).Read();

        await Assert.That(reader["name"]).IsEqualTo("John");
    }
}
