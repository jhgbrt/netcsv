using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Net.Code.Csv.Tool.Commands;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Tests;

public class SchemaCommandTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    [Test]
    public async Task Schema_Out_WritesTheContract()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var output = _folder.Combine("orders.schema.json");

        var result = Netcsv.Run("schema", path, "--out", output);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).IsEqualTo("");
        await Assert.That(result.Err).IsEqualTo("");
        var text = File.ReadAllText(output);
        await Assert.That(text).Contains("\"netcsv-schema\": 1");
        using var json = JsonDocument.Parse(text);
        var dialect = json.RootElement.GetProperty("dialect");
        await Assert.That(dialect.GetProperty("delimiter").GetString()).IsEqualTo(";");
        await Assert.That(dialect.GetProperty("decimalSeparator").GetString()).IsEqualTo(",");
        var columns = json.RootElement.GetProperty("columns").EnumerateArray()
            .Select(c => (c.GetProperty("name").GetString(), c.GetProperty("type").GetString()));
        await Assert.That(columns).IsEquivalentTo(new (string?, string?)[] { ("Name", "String"), ("Amount", "Decimal") }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Schema_WithoutOut_WritesTheContractToStandardOutput()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var output = _folder.Combine("orders.schema.json");

        var stdout = Netcsv.Run("schema", path);
        Netcsv.Run("schema", path, "-o", output);

        await Assert.That(stdout.ExitCode).IsEqualTo(0);
        await Assert.That(stdout.Out).IsEqualTo(File.ReadAllText(output));
        await Assert.That(stdout.Out).EndsWith("}\n");
    }

    [Test]
    public async Task Schema_Json_HasNoEffect()
    {
        // schema writes JSON by default; --json is accepted because agents pass it to every command.
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var plain = Netcsv.Run("schema", path);
        var json = Netcsv.Run("schema", path, "--json");

        await Assert.That(json.ExitCode).IsEqualTo(0);
        await Assert.That(json.Err).IsEqualTo("");
        await Assert.That(json.Out).IsEqualTo(plain.Out);
    }

    [Test]
    public async Task Schema_Json_WithCSharp_StillWritesTheRecord()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "Order", "--json");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).IsEqualTo(Netcsv.Run("schema", path, "--csharp", "Order").Out);
    }

    [Test]
    public async Task Schema_Output_IsAValidContract()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var contract = SchemaContractMapping.Parse(Netcsv.Run("schema", path).Out);

        await Assert.That(SchemaContractMapping.ToDialect(contract).Delimiter).IsEqualTo(';');
    }

    [Test]
    public async Task Schema_CSharp_WritesARecord()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "Order");

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Out).Contains("public record Order(string Name, decimal Amount);");
    }

    [Test]
    public async Task Schema_CSharp_WithNamespace()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "Order", "--namespace", "Shop.Data");

        await Assert.That(result.Out).Contains("namespace Shop.Data;");
    }

    [Test]
    public async Task Schema_CSharp_IsTheLibrarySource()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "Order");

        await Assert.That(result.Out).IsEqualTo(CsvInspector.InspectFile(path).ToCSharp("Order"));
    }

    [Test]
    public async Task Schema_CSharp_Out_WritesTheFile()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var output = _folder.Combine("Order.cs");

        var result = Netcsv.Run("schema", path, "--csharp", "Order", "--out", output);

        await Assert.That(result.Out).IsEqualTo("");
        await Assert.That(File.ReadAllText(output)).Contains("public record Order(");
    }

    [Test]
    public async Task Schema_Overrides_ApplyToTheContract()
    {
        var path = _folder.File("data.csv", "a|b\n1|2\n");

        var result = Netcsv.Run("schema", path, "--delimiter", "|", "--has-headers", "false");

        var contract = SchemaContractMapping.Parse(result.Out);
        await Assert.That(contract.Dialect!.Delimiter).IsEqualTo("|");
        await Assert.That(contract.Dialect.HasHeaders).IsFalse();
        await Assert.That(contract.Columns!.Select(c => c.Name)).IsEquivalentTo(new string?[] { "Column0", "Column1" }, CollectionOrdering.Matching);
        await Assert.That(contract.Columns!.Select(c => c.Type)).IsEquivalentTo(new string?[] { "String", "String" }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Schema_InvalidTypeName_ExitsWith2()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "My Row");

        await Assert.That(result.ExitCode).IsEqualTo(2);
        await Assert.That(result.Out).IsEqualTo("");
        await Assert.That(result.Err).Contains("'My Row' is not a valid C# type name.");
    }

    [Test]
    public async Task Schema_NamespaceWithoutCSharp_ExitsWith2()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--namespace", "Shop");

        await Assert.That(result.ExitCode).IsEqualTo(2);
        await Assert.That(result.Out).IsEqualTo("");
    }

    [Test]
    public async Task SchemaCommand_EqualsTheCommandLineOutput()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var core = SchemaCommand.Run(new SchemaRequest(path)).ToText();

        await Assert.That(core).IsEqualTo(Netcsv.Run("schema", path).Out);
    }
}
