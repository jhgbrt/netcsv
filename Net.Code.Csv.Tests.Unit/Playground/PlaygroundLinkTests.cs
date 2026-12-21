#nullable enable
using System.Threading.Tasks;
using Net.Code.Csv.Playground;

namespace Net.Code.Csv.Tests.Unit.Playground;

public class PlaygroundLinkTests
{
    [Test]
    public async Task EmptyQuery_IsAnEmptyLink()
    {
        await Assert.That(PlaygroundLink.Parse(null)).IsEqualTo(new PlaygroundLink());
        await Assert.That(PlaygroundLink.Parse("?")).IsEqualTo(new PlaygroundLink());
        await Assert.That(new PlaygroundLink().ToQuery()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task SampleWithADecimalOverride_OpensTheSameSampleWithTheSameOverride()
    {
        var playground = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample("semicolon"), new DialectOverrides(DecimalSeparator: ','));

        var query = PlaygroundLink.For(playground.Input, playground.Overrides).ToQuery();
        var link = PlaygroundLink.Parse(query);
        var reopened = await CsvPlayground.LoadAsync(PlaygroundInput.FromSample(link.Sample!), link.Dialect);

        await Assert.That(query).IsEqualTo("?sample=semicolon&decimal=%2C");
        await Assert.That(link.Sample).IsEqualTo("semicolon");
        await Assert.That(reopened.Overrides).IsEqualTo(playground.Overrides);
        await Assert.That(reopened.ContractJson()).IsEqualTo(playground.ContractJson());
    }

    [Test]
    public async Task PastedText_RoundTripsCompressedAndUrlSafe()
    {
        var link = new PlaygroundLink(Text: "Naam;Prijs\nZürich;1.234,56\n\"São Paulo\";7\n", Overrides: new DialectOverrides(Delimiter: '\t', Quote: "", HasHeaders: false, Encoding: "windows-1252", DecimalSeparator: '.'));

        var query = link.ToQuery();

        await Assert.That(query).StartsWith("?text=", StringComparison.Ordinal);
        await Assert.That(query).DoesNotContain("+", StringComparison.Ordinal);
        await Assert.That(query).DoesNotContain("/", StringComparison.Ordinal);
        await Assert.That(query).Contains("delimiter=tab", StringComparison.Ordinal);
        await Assert.That(query).Contains("quote=none", StringComparison.Ordinal);
        await Assert.That(PlaygroundLink.Parse(query)).IsEqualTo(link);
    }

    [Test]
    public async Task TextWinsOverASample()
    {
        var link = PlaygroundLink.Parse($"?sample=orders&text={PlaygroundLink.Encode("a,b\n1,2\n")}");

        await Assert.That(link.Sample).IsNull();
        await Assert.That(link.Text).IsEqualTo("a,b\n1,2\n");
    }

    [Test]
    public async Task DroppedFile_IsNotInTheLinkOnlyItsOverrides()
    {
        var input = PlaygroundInput.FromFile("salaries.csv", Encoding.UTF8.GetBytes("Name;Salary\nJan;4000\n"));

        var link = PlaygroundLink.For(input, new DialectOverrides(Delimiter: ';', HasHeaders: true));
        var query = link.ToQuery();

        await Assert.That(query).IsEqualTo("?delimiter=%3B&headers=true");
        await Assert.That(query).DoesNotContain("Jan", StringComparison.Ordinal);
        await Assert.That(link.Sample).IsNull();
        await Assert.That(link.Text).IsNull();
        await Assert.That(PlaygroundLink.Parse(query)).IsEqualTo(link);
    }

    [Test]
    [Arguments("?sample=no-such-sample")]
    [Arguments("?text=%%%")]
    [Arguments("?text=not-deflate")]
    [Arguments("?delimiter=;;")]
    [Arguments("?quote=ab")]
    [Arguments("?headers=yes")]
    [Arguments("?encoding=klingon")]
    [Arguments("?decimal=;")]
    [Arguments("?utm_source=x&page=2")]
    [Arguments("?sample")]
    public async Task UnknownOrBrokenParameters_AreIgnored(string query)
    {
        await Assert.That(PlaygroundLink.Parse(query)).IsEqualTo(new PlaygroundLink());
    }

    [Test]
    public async Task ValidParametersSurviveNextToBrokenOnes()
    {
        var link = PlaygroundLink.Parse("?sample=orders&delimiter=xx&headers=false&encoding=latin1&quote=%27");

        await Assert.That(link.Sample).IsEqualTo("orders");
        await Assert.That(link.Overrides).IsEqualTo(new DialectOverrides(Quote: "'", HasHeaders: false, Encoding: "iso-8859-1"));
    }
}
