using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit;


public class StringBuilderExtensionTests
{
    [Test]
    public void Quote_Null_Throws()
    {
        StringBuilder sb = null;
        Assert.ThrowsExactly<NullReferenceException>(() => sb.QuoteIfNecessary('"', ';', '\\'));
    }

    [Test]
    [Arguments("", "")]
    [Arguments("abc", "abc")]
    [Arguments("ab;c", "'ab;c'")]
    [Arguments("ab\rc", "'ab\rc'")]
    [Arguments("ab\nc", "'ab\nc'")]
    [Arguments("ab\'c", "'ab\\'c'")]
    public async Task QuoteIfNecessaryTests(string input, string expectedResult)
    {
        var sb = new StringBuilder(input);
        var result = sb.QuoteIfNecessary('\'', ';', '\\').ToString();
        await Assert.That(result).IsEqualTo(expectedResult);
    }

    [Test]
    [Arguments(null, "")]
    [Arguments("", "")]
    [Arguments("  ", "")]
    [Arguments("  x", "x")]
    [Arguments("x  ", "x")]
    [Arguments("  x  ", "x")]
    public async Task TrimTests(string input, string expected)
    {
        var sb = new StringBuilder(input);
        var result = sb.Trim();
        await Assert.That(result).IsEqualTo(expected);
    }
}
