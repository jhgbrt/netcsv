using System.Data;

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

    [Fact]
    public void FromString_SameTypeWithAnotherCulture_UsesTheNewCulture()
    {
        var invariant = ReadCsv.FromString<PriceA>("Name;Price\nx;1.5", delimiter: ';', hasHeaders: true).Single();
        var belgian = ReadCsv.FromString<PriceA>("Name;Price\nx;1,5", delimiter: ';', hasHeaders: true, cultureInfo: Belgian).Single();
        var invariantAgain = ReadCsv.FromString<PriceA>("Name;Price\nx;1.5", delimiter: ';', hasHeaders: true).Single();

        Assert.Equal(1.5, invariant.Price);
        Assert.Equal(1.5, belgian.Price);
        Assert.Equal(1.5, invariantAgain.Price);
    }

    [Fact]
    public void AsEnumerable_SameShapeSchemasWithOtherCultures_UseTheirOwnConverters()
    {
        var invariant = new CsvSchemaBuilder(CultureInfo.InvariantCulture).From<PriceB>().Schema;
        var belgian = new CsvSchemaBuilder(Belgian).From<PriceB>().Schema;

        using var first = ReadCsv.FromString("Name;Price\nx;1.5", delimiter: ';', hasHeaders: true, schema: invariant);
        var a = first.AsEnumerable<PriceB>().Single();
        using var second = ReadCsv.FromString("Name;Price\nx;1,5", delimiter: ';', hasHeaders: true, schema: belgian);
        var b = second.AsEnumerable<PriceB>().Single();

        Assert.Equal(1.5, a.Price);
        Assert.Equal(1.5, b.Price);
    }

    [Fact]
    public void AsEnumerable_SameShapeSchemasWithOtherConversionFunctions_UseTheirOwnFunctions()
    {
        var upper = new CsvSchemaBuilder().Add<Code>("Value", s => new Code(s.ToString().ToUpperInvariant()), false).Schema;
        var lower = new CsvSchemaBuilder().Add<Code>("Value", s => new Code(s.ToString().ToLowerInvariant()), false).Schema;

        using var first = ReadCsv.FromString("Value\nAbC", hasHeaders: true, schema: upper);
        var a = first.AsEnumerable<Holder>().Single();
        using var second = ReadCsv.FromString("Value\nAbC", hasHeaders: true, schema: lower);
        var b = second.AsEnumerable<Holder>().Single();

        Assert.Equal(new Code("ABC"), a.Value);
        Assert.Equal(new Code("abc"), b.Value);
    }

    [Fact]
    public void AsEnumerable_WithoutSchema_UsesTheCultureOfTheReader()
    {
        using var reader = ReadCsv.FromString("Name;Price\nx;1,5", delimiter: ';', hasHeaders: true, cultureInfo: Belgian);

        Assert.Equal(1.5, reader.AsEnumerable<PriceC>().Single().Price);
    }

    [Fact]
    public void FromString_ManyThreadsWithTwoCultures_EachGetsItsOwn()
    {
        var results = Enumerable.Range(0, 200).AsParallel().Select(i => i % 2 == 0
            ? ReadCsv.FromString<PriceD>("Name;Price\nx;2.5", delimiter: ';', hasHeaders: true).Single().Price
            : ReadCsv.FromString<PriceD>("Name;Price\nx;2,5", delimiter: ';', hasHeaders: true, cultureInfo: Belgian).Single().Price);

        Assert.All(results, price => Assert.Equal(2.5, price));
    }

    [Fact]
    public void FromString_HeaderInOtherCase_MatchesByName()
    {
        var person = ReadCsv.FromString<Person>("city,notes,NAME,age\nGhent,x,John,42", hasHeaders: true).Single();

        Assert.Equal(new Person("John", 42, "Ghent"), person);
    }

    [Fact]
    public void FromString_ExactAndOtherCaseHeaders_PrefersTheExactName()
    {
        var person = ReadCsv.FromString<Person>("name,Name,Age,City\nwrong,John,42,Ghent", hasHeaders: true).Single();

        Assert.Equal("John", person.Name);
    }

    [Fact]
    public void GetOrdinal_OtherCase_FindsTheColumnWithAndWithoutSchema()
    {
        using var plain = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
        using var withSchema = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true, schema: Schema.From<Person>());

        Assert.Equal(1, plain.GetOrdinal("age"));
        Assert.Equal(1, withSchema.GetOrdinal("age"));
    }

    [Fact]
    public void GetOrdinal_UnknownName_ThrowsWithAndWithoutSchema()
    {
        using var plain = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
        using var withSchema = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true, schema: Schema.From<Person>());

        Assert.Throws<ArgumentException>(() => plain.GetOrdinal("Missing"));
        Assert.Throws<ArgumentException>(() => withSchema.GetOrdinal("Missing"));
    }

    [Fact]
    public void Indexer_OtherCase_ReturnsTheValue()
    {
        IDataRecord reader = ReadCsv.FromString("Name,Age\nJohn,42", hasHeaders: true);
        ((IDataReader)reader).Read();

        Assert.Equal("John", reader["name"]);
    }
}
