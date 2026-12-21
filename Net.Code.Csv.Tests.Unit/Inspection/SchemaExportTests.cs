#nullable enable

using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Net.Code.Csv.Tests.Unit.Inspection;

internal static class ExportSamples
{
    public const string Orders = "Id;Amount;Date\n1;1.234,56;25/12/2026\n2;;03/04/2026\n";

    /// <summary>Every type inspection infers, once without and once with empty values, in a decimal-comma culture.</summary>
    public const string AllTypes =
        "Id;Active;Big;Amount;Ratio;Order date;Key;Name;N Id;N Active;N Big;N Amount;N Ratio;N Date;N Key;N Name\n"
        + "1;true;3000000000;1.234,56;1,5E3;25/12/2026;0f8fad5b-d9cb-469f-a165-70867728950e;Jan;7;false;4000000000;12,50;2,5E-1;13/01/2026;7c9e6679-7425-40de-944b-e07fc1f90ae7;x\n"
        + "2;false;3000000001;12,00;-3,25E2;03/04/2026;6ba7b810-9dad-11d1-80b4-00c04fd430c8;Piet;;;;;;;;\n";

    public const string Duplicates = "A,A,,Column2\n1,2,3,4\n5,6,7,8\n";

    public const string NoHeaderIsoDateTimes = "1,2026-12-25T10:30:00,x\n2,2026-01-13T08:00:00,y\n";

    /// <summary>Contextual keywords as column names.</summary>
    public const string ContextualKeywords =
        "file,required,scoped,record,var,dynamic,value,field,await,async,nameof,init,with,_\n"
        + "1,2,3,4,5,6,7,8,9,10,11,12,13,14\n"
        + "1,2,3,4,5,6,7,8,9,10,11,12,13,14\n";

    /// <summary>Column names that are not identifiers, or that clash with each other or with names in the record.</summary>
    public const string HostileHeaders =
        "class,int,Order,Equals,ToString,GetHashCode,EqualityContract,Column,CsvFormat,DateTime,Guid,System,\"say \"\"hi\"\"\",back\\slash,\"two\nlines\",---,a b,a-b,AB2,2nd value,,Größe\n"
        + "1,2,3,4,5,6,7,8,9,25/12/2026,0f8fad5b-d9cb-469f-a165-70867728950e,10,11,12,13,14,15,16,17,18,19,20\n"
        + "1,2,3,4,5,6,7,8,9,13/01/2026,7c9e6679-7425-40de-944b-e07fc1f90ae7,10,11,12,13,14,15,16,17,18,19,20\n";
}

/// <summary>Compiles generated source with Roslyn, the way a project that adds it would.</summary>
internal static class GeneratedSource
{
    private static readonly Lazy<MetadataReference[]> References = new(() =>
    {
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return [.. platform.Append(typeof(ReadCsv).Assembly.Location).Distinct(StringComparer.OrdinalIgnoreCase).Select(path => MetadataReference.CreateFromFile(path))];
    });

    private const string ImplicitUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Threading.Tasks;
        """;

    /// <summary>
    /// Compiles the sources as a library and returns the image and every warning or error. With
    /// <paramref name="implicitUsings"/>, the global usings of a console project are added.
    /// </summary>
    public static (byte[]? Image, IReadOnlyList<string> Problems) Compile(LanguageVersion version, bool nullable, bool implicitUsings, params string[] sources)
    {
        var options = new CSharpParseOptions(version);
        var trees = sources.Concat(implicitUsings ? [ImplicitUsings] : []).Select(s => CSharpSyntaxTree.ParseText(s, options));
        var compilation = CSharpCompilation.Create(
            "Generated" + Guid.NewGuid().ToString("N"),
            trees,
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: nullable ? NullableContextOptions.Enable : NullableContextOptions.Disable,
                warningLevel: 9999)); // all warning waves, as in an SDK project with the latest analysis level
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        var problems = emitted.Diagnostics
            .Where(d => d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error)
            .Select(d => d.ToString())
            .ToList();
        return (emitted.Success ? image.ToArray() : null, problems);
    }
}

public class SchemaExportTests
{
    [Test]
    public async Task ToSchema_ReadsInferredTypes()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.Orders);

        using var reader = ReadCsv.FromString(inspection.Dialect, ExportSamples.Orders, inspection.ToSchema());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetValue(0)).IsEqualTo(1);
        await Assert.That(reader.GetValue(0)).IsTypeOf<int>();
        await Assert.That(reader.GetValue(1)).IsEqualTo(1234.56m);
        await Assert.That(reader.GetValue(2)).IsEqualTo(new DateTime(2026, 12, 25));
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.IsDBNull(1)).IsTrue();
        await Assert.That(reader.GetValue(2)).IsEqualTo(new DateTime(2026, 4, 3));
        await Assert.That(reader.Read()).IsFalse();
    }

    [Test]
    public async Task ToSchema_HasOneColumnPerProfile_WithTypeNullabilityAndFormat()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.AllTypes);

        var schema = inspection.ToSchema();

        await Assert.That(schema.Columns.Select(c => c.Name)).IsEquivalentTo(inspection.Columns.Select(c => c.Name), CollectionOrdering.Matching);
        await Assert.That(schema.Columns.Select(c => c.Type)).IsEquivalentTo([typeof(int), typeof(bool), typeof(long), typeof(decimal), typeof(double), typeof(DateTime), typeof(Guid), typeof(string),
             typeof(int), typeof(bool), typeof(long), typeof(decimal), typeof(double), typeof(DateTime), typeof(Guid), typeof(string)], CollectionOrdering.Matching);
        await Assert.That(schema.Columns.Select(c => c.AllowNull)).IsEquivalentTo(Enumerable.Repeat(false, 8).Concat(Enumerable.Repeat(true, 8)), CollectionOrdering.Matching);
        await Assert.That(schema.Columns[5].Format).IsEqualTo("dd/MM/yyyy");
        await Assert.That(schema.Columns[13].Format).IsEqualTo("dd/MM/yyyy");
    }

    [Test]
    public async Task ToSchema_ReadsEveryInferredType_InTheDialectCulture()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.AllTypes);

        using var reader = ReadCsv.FromString(inspection.Dialect, ExportSamples.AllTypes, inspection.ToSchema());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(Enumerable.Range(0, 8).Select(reader.GetValue)).IsEquivalentTo(new object[] { 1, true, 3000000000L, 1234.56m, 1500d, new DateTime(2026, 12, 25), Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"), "Jan" }, CollectionOrdering.Matching);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(Enumerable.Range(8, 8)).All(i => reader.IsDBNull(i));
    }

    [Test]
    public async Task ToSchema_ReadsDateColumnsWithDifferentSeparators()
    {
        // The dialect culture takes '.' as its date separator from the first column; '/' in the second column's
        // format still reads '/'.
        var csv = "A;B\n13.01.2026;13/01/2026\n14.02.2026;14/02/2026\n";
        var inspection = CsvInspector.InspectString(csv);
        await Assert.That(inspection.Columns.Select(c => c.Format)).IsEquivalentTo(["dd.MM.yyyy", "dd/MM/yyyy"], CollectionOrdering.Matching);

        using var reader = ReadCsv.FromString(inspection.Dialect, csv, inspection.ToSchema());

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader.GetValue(0)).IsEqualTo(new DateTime(2026, 1, 13));
        await Assert.That(reader.GetValue(1)).IsEqualTo(new DateTime(2026, 1, 13));
    }

    [Test]
    public async Task ToSchema_StringColumnWithoutEmptiesInTheSample_ReadsALaterEmptyValueAsNull()
    {
        // The sample has no empty Name, so the schema column does not allow null and the record property is string.
        var inspection = CsvInspector.InspectString("Id,Name\n1,a\n2,b\n");
        await Assert.That(inspection.Columns[1].AllowNull).IsFalse();
        await Assert.That(inspection.ToCSharp("Row")).Contains("string Name");

        using var reader = ReadCsv.FromString(inspection.Dialect, "Id,Name\n1,a\n2,\n", inspection.ToSchema());
        reader.Read();
        reader.Read();

        await Assert.That(reader.IsDBNull(1)).IsTrue();
        await Assert.That(ReadCsv.FromString<NamedRow>(inspection.Dialect, "Id,Name\n1,a\n2,\n").Last().Name).IsNull();
    }

    private record NamedRow(int Id, string Name);

    [Test]
    public async Task ToSchema_UsesInferredType_EvenWhenSomeValuesDidNotFit()
    {
        var csv = Samples.IntColumnWithOutliers(100, i => i == 56 ? "n/a" : i.ToString(CultureInfo.InvariantCulture));
        var inspection = CsvInspector.InspectString(csv);

        await Assert.That(inspection.ToSchema().Columns[1].Type).IsEqualTo(typeof(int));
    }
}

public class FirstNonFittingLineTests
{
    [Test]
    public async Task Inspector_RecordsTheFirstNonFittingLine_BeyondTheAnomalyCap()
    {
        // 30 outliers in column A fill the 20 anomalies before the one in column B is reached.
        var lines = Enumerable.Range(1, 1000).Select(i =>
        {
            var a = i <= 30 ? "x" : i.ToString(CultureInfo.InvariantCulture);
            var b = i == 900 ? "y" : i.ToString(CultureInfo.InvariantCulture);
            return $"{a},{b}";
        });
        var inspection = CsvInspector.InspectString("A,B\n" + string.Join("\n", lines) + "\n");

        await Assert.That(inspection.Anomalies.Count).IsEqualTo(20);
        await Assert.That(inspection.Anomalies).DoesNotContain(a => a.ColumnIndex == 1);
        await Assert.That(inspection.Columns[0].FirstNonFittingLine).IsEqualTo(2);
        await Assert.That(inspection.Columns[1].FirstNonFittingLine).IsEqualTo(901);
    }

    [Test]
    public async Task Inspector_LeavesFirstNonFittingLineNull_WhenAllValuesFit()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.Orders);

        await Assert.That(inspection.Columns).All(c => c.FirstNonFittingLine == null);
    }
}

public class IdentifierTests
{
    private static IReadOnlyList<string> Names(params string[] columns) => Net.Code.Csv.Impl.Identifiers.ForColumns(columns, "Row");

    [Test]
    public async Task NameWithSpace_BecomesPascalCase() => await Assert.That(Names("Order date")).IsEquivalentTo(["OrderDate"], CollectionOrdering.Matching);

    [Test]
    public async Task NameStartingWithDigit_IsPrefixedWithUnderscore() => await Assert.That(Names("2nd value")).IsEquivalentTo(["_2ndValue"], CollectionOrdering.Matching);

    [Test]
    public async Task Collision_AppendsANumber() => await Assert.That(Names("a b", "a_b")).IsEquivalentTo(["AB", "AB2"], CollectionOrdering.Matching);

    [Test]
    public async Task MissingHeader_IsNamedAfterTheIndex()
    {
        // The inspector names a column without a header Column<index>; that name is kept.
        var inspection = CsvInspector.InspectString("Id,,Name\n1,2,x\n3,4,y\n");
        await Assert.That(inspection.Columns[1].Name).IsEqualTo("Column1");
        await Assert.That(Names([.. inspection.Columns.Select(c => c.Name)])).IsEquivalentTo(["Id", "Column1", "Name"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task NameWithoutLettersOrDigits_IsNamedAfterTheIndex() => await Assert.That(Names("Id", "---")).IsEquivalentTo(["Id", "Column1"], CollectionOrdering.Matching);

    [Test]
    public async Task PlainName_IsKeptAsItIs() => await Assert.That(Names("id", "Größe", "x2")).IsEquivalentTo(["id", "Größe", "x2"], CollectionOrdering.Matching);

    [Test]
    public async Task Keyword_BecomesPascalCase() => await Assert.That(Names("class", "int")).IsEquivalentTo(["Class", "Int"], CollectionOrdering.Matching);

    [Test]
    public async Task PlainName_TakesPrecedenceOverAGeneratedOne() => await Assert.That(Names("a b", "AB")).IsEquivalentTo(["AB2", "AB"], CollectionOrdering.Matching);

    [Test]
    public async Task TypeNameAndRecordMembers_AreNotUsed()
        => await Assert.That(Names("Row", "Equals", "ToString")).IsEquivalentTo(["Row2", "Equals2", "ToString2"], CollectionOrdering.Matching);
}

public class ToCSharpTests
{
    private static string Normalize(string text) => text.ReplaceLineEndings("\n");

    [Test]
    public async Task GeneratedRecord_MatchesTheSpec()
    {
        var source = CsvInspector.InspectString(ExportSamples.Orders).ToCSharp("Order");

        await Assert.That(source).Contains("public record Order(int Id, decimal? Amount, [property: CsvFormat(\"dd/MM/yyyy\")] DateTime Date);\n");
    }

    [Test]
    public async Task GeneratedSource_Snapshot()
    {
        var source = CsvInspector.InspectString(ExportSamples.Orders).ToCSharp("Order", "Shop.Imports");

        await Assert.That(source).IsEqualTo(Normalize("""
            #nullable enable

            using System;
            using Net.Code.Csv;

            namespace Shop.Imports;

            public record Order(int Id, decimal? Amount, [property: CsvFormat("dd/MM/yyyy")] DateTime Date);

            // Read with the inspected dialect: delimiter ';', header line, decimal separator ',', group separator '.'.

            """));
    }

    [Test]
    public async Task WithoutNamespace_NoNamespaceIsDeclared()
    {
        var source = CsvInspector.InspectString("a,b\nx,y\n").ToCSharp("Row");

        await Assert.That(source).DoesNotContain("namespace");
        await Assert.That(source).StartsWith("#nullable enable\n\npublic record Row(");
    }

    [Test]
    public async Task NameWithSpace_GetsAColumnAttribute()
    {
        var source = CsvInspector.InspectString("Id,Order date\n1,2026-12-25\n2,2026-01-13\n").ToCSharp("Order");

        await Assert.That(source).Contains("[property: Column(\"Order date\"), CsvFormat(\"yyyy-MM-dd\")] DateTime OrderDate");
        await Assert.That(source).Contains("using System.ComponentModel.DataAnnotations.Schema;\n");
    }

    [Test]
    public async Task NameWithSpace_WithoutFormat()
    {
        var source = CsvInspector.InspectString("Id,Order date\n1,a\n2,b\n").ToCSharp("Order");

        await Assert.That(source).Contains("[property: Column(\"Order date\")] string OrderDate");
    }

    [Test]
    public async Task Collision_BothPropertiesGetAColumnAttribute()
    {
        var source = CsvInspector.InspectString("a b,a_b\nx,y\n", new InspectOptions { HasHeaders = true }).ToCSharp("Row");

        await Assert.That(source).Contains("[property: Column(\"a b\")] string AB, [property: Column(\"a_b\")] string AB2");
    }

    [Test]
    public async Task ColumnWithOutlier_IsMarked()
    {
        var csv = Samples.IntColumnWithOutliers(100, i => i == 56 ? "n/a" : i.ToString(CultureInfo.InvariantCulture));
        var inspection = CsvInspector.InspectString(csv);
        await Assert.That(inspection.Anomalies.Single().LineNumber).IsEqualTo(57);

        var source = inspection.ToCSharp("Person");

        await Assert.That(source).Contains("    int Age // check: 1 value did not fit (first on line 57)\n);");
    }

    [Test]
    public async Task SeveralOutliers_AreCounted()
    {
        var csv = Samples.IntColumnWithOutliers(100, i => i is 10 or 20 ? "n/a" : i.ToString(CultureInfo.InvariantCulture));

        var source = CsvInspector.InspectString(csv).ToCSharp("Person");

        await Assert.That(source).Contains("int Age // check: 2 values did not fit (first on line 11)");
    }

    [Test]
    public async Task DuplicateColumnName_IsMarked()
    {
        // Read by name, both properties get the first column's values; the reader matches the first header.
        var source = CsvInspector.InspectString(ExportSamples.Duplicates).ToCSharp("Row");

        await Assert.That(source).Contains("    int A,\n");
        await Assert.That(source).Contains("    [property: Column(\"A\")] int A2, // check: duplicate column name; reads the values of column 0\n");
        await Assert.That(source).Contains("    [property: Column(\"Column2\")] int Column22 // check: duplicate column name; reads the values of column 2\n");
        await Assert.That(CsvInspector.InspectString("A,A\n1,2\n3,4\n").ToCSharp("Row")).Contains("    [property: Column(\"A\")] int A2 // check: duplicate column name; reads the values of column 0\n");
    }

    [Test]
    public async Task AmbiguousDate_IsMarked()
    {
        var source = CsvInspector.InspectString("Id,Date\n1,03/04/2026\n2,05/06/2026\n").ToCSharp("Row");

        await Assert.That(source).IsEqualTo(Normalize("""
            #nullable enable

            using System;
            using Net.Code.Csv;

            public record Row(
                int Id,
                [property: CsvFormat("dd/MM/yyyy")] DateTime Date // check: dd/MM/yyyy or MM/dd/yyyy
            );

            // Read with the inspected dialect: delimiter ',', header line, decimal separator '.', group separator ','.

            """));
    }

    [Test]
    public async Task AmbiguousSeparator_IsMarkedOnDecimalColumns()
    {
        // 1.234 reads as one thousand two hundred thirty-four or as one point two three four.
        var inspection = CsvInspector.InspectString("Name;Amount;Count\nJan;1.234;1\nPiet;5.678;2\n");
        await Assert.That(inspection.NumberFormatConfidence).IsEqualTo(Confidence.Low);

        var source = inspection.ToCSharp("Row");

        await Assert.That(source).Contains("decimal Amount, // check: decimal separator '.' or ','\n");
        await Assert.That(source).Contains("    int Count\n");
    }

    [Test]
    public async Task LongDeclaration_HasOneParameterPerLine()
    {
        var source = CsvInspector.InspectString(ExportSamples.AllTypes).ToCSharp("Row");

        await Assert.That(source).Contains("public record Row(\n    int Id,\n    bool Active,\n");
        await Assert.That(source).Contains("[property: Column(\"N Name\")] string? NName\n);\n");
    }

    [Test]
    [Arguments("")]
    [Arguments("2Rows")]
    [Arguments("class")]
    [Arguments("record")]
    [Arguments("required")]
    [Arguments("scoped")]
    [Arguments("file")]
    [Arguments("My Row")]
    public void InvalidTypeName_Throws(string typeName)
        => Assert.ThrowsExactly<ArgumentException>(() => CsvInspector.InspectString(ExportSamples.Orders).ToCSharp(typeName));

    [Test]
    [Arguments("Shop.")]
    [Arguments("Shop..Imports")]
    [Arguments("Shop-Imports")]
    public void InvalidNamespace_Throws(string @namespace)
        => Assert.ThrowsExactly<ArgumentException>(() => CsvInspector.InspectString(ExportSamples.Orders).ToCSharp("Order", @namespace));

    public static IEnumerable<(string, LanguageVersion, bool, bool)> CompileCases()
    {
        var data = new List<(string, LanguageVersion, bool, bool)>();
        foreach (var input in new[] { ExportSamples.Orders, ExportSamples.AllTypes, ExportSamples.HostileHeaders, ExportSamples.Duplicates, ExportSamples.ContextualKeywords })
        {
            foreach (var version in new[] { LanguageVersion.CSharp10, LanguageVersion.Latest })
            {
                foreach (var nullable in new[] { false, true })
                {
                    foreach (var implicitUsings in new[] { false, true })
                    {
                        data.Add((input, version, nullable, implicitUsings));
                    }
                }
            }
        }
        return data;
    }

    [Test]
    [MethodDataSource(nameof(CompileCases))]
    public async Task GeneratedSource_CompilesWithoutWarnings(string input, LanguageVersion version, bool nullable, bool implicitUsings)
    {
        foreach (var @namespace in new[] { null, "Shop.Imports" })
        {
            var source = CsvInspector.InspectString(input).ToCSharp("Order", @namespace);

            var (_, problems) = GeneratedSource.Compile(version, nullable, implicitUsings, source);

            await Assert.That(problems.Count == 0).IsTrue().Because(source + "\n" + string.Join("\n", problems));
        }
    }

    [Test]
    public async Task HostileHeaders_GetDistinctIdentifiersAndEscapedColumnNames()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.HostileHeaders);
        await Assert.That(inspection.Dialect.HasHeaders).IsTrue();

        var source = inspection.ToCSharp("Order");

        await Assert.That(source).Contains("[property: Column(\"class\")] int Class");
        await Assert.That(source).Contains("[property: Column(\"Order\")] int Order2");
        await Assert.That(source).Contains("[property: Column(\"say \\\"hi\\\"\")] int SayHi");
        await Assert.That(source).Contains("[property: Column(\"back\\\\slash\")] int BackSlash");
        await Assert.That(source).Contains("[property: Column(\"two\\nlines\")] int TwoLines");
        await Assert.That(source).Contains("[property: Column(\"---\")] int Column15");
        await Assert.That(source).Contains("int Größe");
    }
}

public class SchemaExportRoundTripTests
{
    private const string Reader = """
        using System.Collections.Generic;
        using System.Linq;

        public static class RoundTrip
        {
            public static List<object> Read(Net.Code.Csv.CsvDialect dialect, string input)
                => Net.Code.Csv.ReadCsv.FromString<Order>(dialect, input).Cast<object>().ToList();
        }
        """;

    public static IEnumerable<string> Inputs() =>
        [ExportSamples.Orders, ExportSamples.AllTypes, ExportSamples.HostileHeaders, ExportSamples.NoHeaderIsoDateTimes, ExportSamples.ContextualKeywords];

    [Test]
    public async Task NoHeaderIsoDateTimes_IsInspectedAsExpected()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.NoHeaderIsoDateTimes);

        await Assert.That(inspection.Dialect.HasHeaders).IsFalse();
        await Assert.That(inspection.ToCSharp("Order")).Contains("public record Order(int Column0, [property: CsvFormat(\"yyyy-MM-dd'T'HH:mm:ss\")] DateTime Column1, string Column2);");
    }

    [Test]
    [MethodDataSource(nameof(Inputs))]
    public async Task GeneratedRecord_ReadsLikeTheSchema(string input)
    {
        var inspection = CsvInspector.InspectString(input);
        var source = inspection.ToCSharp("Order");
        var (image, problems) = GeneratedSource.Compile(LanguageVersion.CSharp10, nullable: true, implicitUsings: false, source, Reader);
        await Assert.That(image != null).IsTrue().Because(string.Join("\n", problems));
        var read = System.Reflection.Assembly.Load(image!).GetType("RoundTrip")!.GetMethod("Read")!;

        var records = (List<object>)read.Invoke(null, [inspection.Dialect, input])!;

        var expected = new List<object?[]>();
        using (var reader = ReadCsv.FromString(inspection.Dialect, input, inspection.ToSchema()))
        {
            while (reader.Read())
            {
                expected.Add([.. Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? null : reader.GetValue(i))]);
            }
        }
        var actual = records
            .Select(r => r.GetType().GetProperties().Select(p => p.GetValue(r)).ToArray())
            .ToList();
        await Assert.That(expected).IsNotEmpty();
        await Assert.That(actual).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }
}
