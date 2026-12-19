using System.Text.Json;
using Net.Code.Csv.Tool.Commands;
using Net.Code.Csv.Tool.Contract;

namespace Net.Code.Csv.Tool.Tests;

public class SchemaCommandTests : IDisposable
{
    private readonly TempFolder _folder = new();
    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Schema_Out_WritesTheContract()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var output = _folder.Combine("orders.schema.json");

        var result = Netcsv.Run("schema", path, "--out", output);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("", result.Out);
        Assert.Equal("", result.Err);
        var text = File.ReadAllText(output);
        Assert.Contains("\"netcsv-schema\": 1", text);
        using var json = JsonDocument.Parse(text);
        var dialect = json.RootElement.GetProperty("dialect");
        Assert.Equal(";", dialect.GetProperty("delimiter").GetString());
        Assert.Equal(",", dialect.GetProperty("decimalSeparator").GetString());
        var columns = json.RootElement.GetProperty("columns").EnumerateArray()
            .Select(c => (c.GetProperty("name").GetString(), c.GetProperty("type").GetString()));
        Assert.Equal([("Name", "String"), ("Amount", "Decimal")], columns);
    }

    [Fact]
    public void Schema_WithoutOut_WritesTheContractToStandardOutput()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var output = _folder.Combine("orders.schema.json");

        var stdout = Netcsv.Run("schema", path);
        Netcsv.Run("schema", path, "-o", output);

        Assert.Equal(0, stdout.ExitCode);
        Assert.Equal(File.ReadAllText(output), stdout.Out);
        Assert.EndsWith("}\n", stdout.Out);
    }

    [Fact]
    public void Schema_Json_HasNoEffect()
    {
        // schema writes JSON by default; --json is accepted because agents pass it to every command.
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var plain = Netcsv.Run("schema", path);
        var json = Netcsv.Run("schema", path, "--json");

        Assert.Equal(0, json.ExitCode);
        Assert.Equal("", json.Err);
        Assert.Equal(plain.Out, json.Out);
    }

    [Fact]
    public void Schema_Json_WithCSharp_StillWritesTheRecord()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "Order", "--json");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(Netcsv.Run("schema", path, "--csharp", "Order").Out, result.Out);
    }

    [Fact]
    public void Schema_Output_IsAValidContract()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var contract = SchemaContractMapping.Parse(Netcsv.Run("schema", path).Out);

        Assert.Equal(';', SchemaContractMapping.ToDialect(contract).Delimiter);
    }

    [Fact]
    public void Schema_CSharp_WritesARecord()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "Order");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("public record Order(string Name, decimal Amount);", result.Out);
    }

    [Fact]
    public void Schema_CSharp_WithNamespace()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "Order", "--namespace", "Shop.Data");

        Assert.Contains("namespace Shop.Data;", result.Out);
    }

    [Fact]
    public void Schema_CSharp_IsTheLibrarySource()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "Order");

        Assert.Equal(CsvInspector.InspectFile(path).ToCSharp("Order"), result.Out);
    }

    [Fact]
    public void Schema_CSharp_Out_WritesTheFile()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);
        var output = _folder.Combine("Order.cs");

        var result = Netcsv.Run("schema", path, "--csharp", "Order", "--out", output);

        Assert.Equal("", result.Out);
        Assert.Contains("public record Order(", File.ReadAllText(output));
    }

    [Fact]
    public void Schema_Overrides_ApplyToTheContract()
    {
        var path = _folder.File("data.csv", "a|b\n1|2\n");

        var result = Netcsv.Run("schema", path, "--delimiter", "|", "--has-headers", "false");

        var contract = SchemaContractMapping.Parse(result.Out);
        Assert.Equal("|", contract.Dialect!.Delimiter);
        Assert.False(contract.Dialect.HasHeaders);
        Assert.Equal(["Column0", "Column1"], contract.Columns!.Select(c => c.Name));
        Assert.Equal(["String", "String"], contract.Columns!.Select(c => c.Type));
    }

    [Fact]
    public void Schema_InvalidTypeName_ExitsWith2()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--csharp", "My Row");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Out);
        Assert.Contains("'My Row' is not a valid C# type name.", result.Err);
    }

    [Fact]
    public void Schema_NamespaceWithoutCSharp_ExitsWith2()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var result = Netcsv.Run("schema", path, "--namespace", "Shop");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Out);
    }

    [Fact]
    public void SchemaCommand_EqualsTheCommandLineOutput()
    {
        var path = _folder.File("orders.csv", TempFolder.Orders);

        var core = SchemaCommand.Run(new SchemaRequest(path)).ToText();

        Assert.Equal(Netcsv.Run("schema", path).Out, core);
    }
}
