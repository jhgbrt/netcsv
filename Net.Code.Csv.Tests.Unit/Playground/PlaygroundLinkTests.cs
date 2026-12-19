#nullable enable
using System.Threading.Tasks;
using Net.Code.Csv.Playground;

namespace Net.Code.Csv.Tests.Unit.Playground;

public class PlaygroundLinkTests
{
    [Fact]
    public void EmptyQuery_IsAnEmptyLink()
    {
        Assert.Equal(new PlaygroundLink(), PlaygroundLink.Parse(null));
        Assert.Equal(new PlaygroundLink(), PlaygroundLink.Parse("?"));
        Assert.Equal(string.Empty, new PlaygroundLink().ToQuery());
    }

    [Fact]
    public async Task SampleWithADecimalOverride_OpensTheSameSampleWithTheSameOverride()
    {
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("semicolon"), new DialectOverrides(DecimalSeparator: ','));

        var query = PlaygroundLink.For(playground.Input, playground.Overrides).ToQuery();
        var link = PlaygroundLink.Parse(query);
        var reopened = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample(link.Sample!), link.Dialect);

        Assert.Equal("?sample=semicolon&decimal=%2C", query);
        Assert.Equal("semicolon", link.Sample);
        Assert.Equal(playground.Overrides, reopened.Overrides);
        Assert.Equal(playground.ContractJson(), reopened.ContractJson());
    }

    [Fact]
    public void PastedText_RoundTripsCompressedAndUrlSafe()
    {
        var link = new PlaygroundLink(Text: "Naam;Prijs\nZürich;1.234,56\n\"São Paulo\";7\n", Overrides: new DialectOverrides(Delimiter: '\t', Quote: "", HasHeaders: false, Encoding: "windows-1252", DecimalSeparator: '.'));

        var query = link.ToQuery();

        Assert.StartsWith("?text=", query, StringComparison.Ordinal);
        Assert.DoesNotContain("+", query, StringComparison.Ordinal);
        Assert.DoesNotContain("/", query, StringComparison.Ordinal);
        Assert.Contains("delimiter=tab", query, StringComparison.Ordinal);
        Assert.Contains("quote=none", query, StringComparison.Ordinal);
        Assert.Equal(link, PlaygroundLink.Parse(query));
    }

    [Fact]
    public void TextWinsOverASample()
    {
        var link = PlaygroundLink.Parse($"?sample=orders&text={PlaygroundLink.Encode("a,b\n1,2\n")}");

        Assert.Null(link.Sample);
        Assert.Equal("a,b\n1,2\n", link.Text);
    }

    [Fact]
    public void DroppedFile_IsNotInTheLinkOnlyItsOverrides()
    {
        var input = PlaygroundInput.FromFile("salaries.csv", Encoding.UTF8.GetBytes("Name;Salary\nJan;4000\n"));

        var link = PlaygroundLink.For(input, new DialectOverrides(Delimiter: ';', HasHeaders: true));
        var query = link.ToQuery();

        Assert.Equal("?delimiter=%3B&headers=true", query);
        Assert.DoesNotContain("Jan", query, StringComparison.Ordinal);
        Assert.Null(link.Sample);
        Assert.Null(link.Text);
        Assert.Equal(link, PlaygroundLink.Parse(query));
    }

    [Theory]
    [InlineData("?sample=no-such-sample")]
    [InlineData("?text=%%%")]
    [InlineData("?text=not-deflate")]
    [InlineData("?delimiter=;;")]
    [InlineData("?quote=ab")]
    [InlineData("?headers=yes")]
    [InlineData("?encoding=klingon")]
    [InlineData("?decimal=;")]
    [InlineData("?utm_source=x&page=2")]
    [InlineData("?sample")]
    public void UnknownOrBrokenParameters_AreIgnored(string query)
    {
        Assert.Equal(new PlaygroundLink(), PlaygroundLink.Parse(query));
    }

    [Fact]
    public void ValidParametersSurviveNextToBrokenOnes()
    {
        var link = PlaygroundLink.Parse("?sample=orders&delimiter=xx&headers=false&encoding=latin1&quote=%27");

        Assert.Equal("orders", link.Sample);
        Assert.Equal(new DialectOverrides(Quote: "'", HasHeaders: false, Encoding: "iso-8859-1"), link.Overrides);
    }
}
