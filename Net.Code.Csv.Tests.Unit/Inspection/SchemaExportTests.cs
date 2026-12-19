#nullable enable

using System.IO;
using System.Reflection;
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
    [Fact]
    public void ToSchema_ReadsInferredTypes()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.Orders);

        using var reader = ReadCsv.FromString(inspection.Dialect, ExportSamples.Orders, inspection.ToSchema());

        Assert.True(reader.Read());
        Assert.Equal(1, reader.GetValue(0));
        Assert.IsType<int>(reader.GetValue(0));
        Assert.Equal(1234.56m, reader.GetValue(1));
        Assert.Equal(new DateTime(2026, 12, 25), reader.GetValue(2));
        Assert.True(reader.Read());
        Assert.True(reader.IsDBNull(1));
        Assert.Equal(new DateTime(2026, 4, 3), reader.GetValue(2));
        Assert.False(reader.Read());
    }

    [Fact]
    public void ToSchema_HasOneColumnPerProfile_WithTypeNullabilityAndFormat()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.AllTypes);

        var schema = inspection.ToSchema();

        Assert.Equal(inspection.Columns.Select(c => c.Name), schema.Columns.Select(c => c.Name));
        Assert.Equal(
            [typeof(int), typeof(bool), typeof(long), typeof(decimal), typeof(double), typeof(DateTime), typeof(Guid), typeof(string),
             typeof(int), typeof(bool), typeof(long), typeof(decimal), typeof(double), typeof(DateTime), typeof(Guid), typeof(string)],
            schema.Columns.Select(c => c.Type));
        Assert.Equal(Enumerable.Repeat(false, 8).Concat(Enumerable.Repeat(true, 8)), schema.Columns.Select(c => c.AllowNull));
        Assert.Equal("dd/MM/yyyy", schema.Columns[5].Format);
        Assert.Equal("dd/MM/yyyy", schema.Columns[13].Format);
    }

    [Fact]
    public void ToSchema_ReadsEveryInferredType_InTheDialectCulture()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.AllTypes);

        using var reader = ReadCsv.FromString(inspection.Dialect, ExportSamples.AllTypes, inspection.ToSchema());

        Assert.True(reader.Read());
        Assert.Equal(
            [1, true, 3000000000L, 1234.56m, 1500d, new DateTime(2026, 12, 25), Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"), "Jan"],
            Enumerable.Range(0, 8).Select(reader.GetValue));
        Assert.True(reader.Read());
        Assert.All(Enumerable.Range(8, 8), i => Assert.True(reader.IsDBNull(i)));
    }

    [Fact]
    public void ToSchema_ReadsDateColumnsWithDifferentSeparators()
    {
        // The dialect culture takes '.' as its date separator from the first column; '/' in the second column's
        // format still reads '/'.
        var csv = "A;B\n13.01.2026;13/01/2026\n14.02.2026;14/02/2026\n";
        var inspection = CsvInspector.InspectString(csv);
        Assert.Equal(["dd.MM.yyyy", "dd/MM/yyyy"], inspection.Columns.Select(c => c.Format));

        using var reader = ReadCsv.FromString(inspection.Dialect, csv, inspection.ToSchema());

        Assert.True(reader.Read());
        Assert.Equal(new DateTime(2026, 1, 13), reader.GetValue(0));
        Assert.Equal(new DateTime(2026, 1, 13), reader.GetValue(1));
    }

    [Fact]
    public void ToSchema_StringColumnWithoutEmptiesInTheSample_ReadsALaterEmptyValueAsNull()
    {
        // The sample has no empty Name, so the schema column does not allow null and the record property is string.
        var inspection = CsvInspector.InspectString("Id,Name\n1,a\n2,b\n");
        Assert.False(inspection.Columns[1].AllowNull);
        Assert.Contains("string Name", inspection.ToCSharp("Row"));

        using var reader = ReadCsv.FromString(inspection.Dialect, "Id,Name\n1,a\n2,\n", inspection.ToSchema());
        reader.Read();
        reader.Read();

        Assert.True(reader.IsDBNull(1));
        Assert.Null(ReadCsv.FromString<NamedRow>(inspection.Dialect, "Id,Name\n1,a\n2,\n").Last().Name);
    }

    private record NamedRow(int Id, string Name);

    [Fact]
    public void ToSchema_UsesInferredType_EvenWhenSomeValuesDidNotFit()
    {
        var csv = Samples.IntColumnWithOutliers(100, i => i == 56 ? "n/a" : i.ToString(CultureInfo.InvariantCulture));
        var inspection = CsvInspector.InspectString(csv);

        Assert.Equal(typeof(int), inspection.ToSchema().Columns[1].Type);
    }
}

public class FirstNonFittingLineTests
{
    [Fact]
    public void Inspector_RecordsTheFirstNonFittingLine_BeyondTheAnomalyCap()
    {
        // 30 outliers in column A fill the 20 anomalies before the one in column B is reached.
        var lines = Enumerable.Range(1, 1000).Select(i =>
        {
            var a = i <= 30 ? "x" : i.ToString(CultureInfo.InvariantCulture);
            var b = i == 900 ? "y" : i.ToString(CultureInfo.InvariantCulture);
            return $"{a},{b}";
        });
        var inspection = CsvInspector.InspectString("A,B\n" + string.Join("\n", lines) + "\n");

        Assert.Equal(20, inspection.Anomalies.Count);
        Assert.DoesNotContain(inspection.Anomalies, a => a.ColumnIndex == 1);
        Assert.Equal(2, inspection.Columns[0].FirstNonFittingLine);
        Assert.Equal(901, inspection.Columns[1].FirstNonFittingLine);
    }

    [Fact]
    public void Inspector_LeavesFirstNonFittingLineNull_WhenAllValuesFit()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.Orders);

        Assert.All(inspection.Columns, c => Assert.Null(c.FirstNonFittingLine));
    }
}

public class IdentifierTests
{
    private static IReadOnlyList<string> Names(params string[] columns) => Net.Code.Csv.Impl.Identifiers.ForColumns(columns, "Row");

    [Fact]
    public void NameWithSpace_BecomesPascalCase() => Assert.Equal(["OrderDate"], Names("Order date"));

    [Fact]
    public void NameStartingWithDigit_IsPrefixedWithUnderscore() => Assert.Equal(["_2ndValue"], Names("2nd value"));

    [Fact]
    public void Collision_AppendsANumber() => Assert.Equal(["AB", "AB2"], Names("a b", "a_b"));

    [Fact]
    public void MissingHeader_IsNamedAfterTheIndex()
    {
        // The inspector names a column without a header Column<index>; that name is kept.
        var inspection = CsvInspector.InspectString("Id,,Name\n1,2,x\n3,4,y\n");
        Assert.Equal("Column1", inspection.Columns[1].Name);
        Assert.Equal(["Id", "Column1", "Name"], Names([.. inspection.Columns.Select(c => c.Name)]));
    }

    [Fact]
    public void NameWithoutLettersOrDigits_IsNamedAfterTheIndex() => Assert.Equal(["Id", "Column1"], Names("Id", "---"));

    [Fact]
    public void PlainName_IsKeptAsItIs() => Assert.Equal(["id", "Größe", "x2"], Names("id", "Größe", "x2"));

    [Fact]
    public void Keyword_BecomesPascalCase() => Assert.Equal(["Class", "Int"], Names("class", "int"));

    [Fact]
    public void PlainName_TakesPrecedenceOverAGeneratedOne() => Assert.Equal(["AB2", "AB"], Names("a b", "AB"));

    [Fact]
    public void TypeNameAndRecordMembers_AreNotUsed()
        => Assert.Equal(["Row2", "Equals2", "ToString2"], Names("Row", "Equals", "ToString"));
}

public class ToCSharpTests
{
    private static string Normalize(string text) => text.ReplaceLineEndings("\n");

    [Fact]
    public void GeneratedRecord_MatchesTheSpec()
    {
        var source = CsvInspector.InspectString(ExportSamples.Orders).ToCSharp("Order");

        Assert.Contains(
            "public record Order(int Id, decimal? Amount, [property: CsvFormat(\"dd/MM/yyyy\")] DateTime Date);\n",
            source);
    }

    [Fact]
    public void GeneratedSource_Snapshot()
    {
        var source = CsvInspector.InspectString(ExportSamples.Orders).ToCSharp("Order", "Shop.Imports");

        Assert.Equal(Normalize("""
            #nullable enable

            using System;
            using Net.Code.Csv;

            namespace Shop.Imports;

            public record Order(int Id, decimal? Amount, [property: CsvFormat("dd/MM/yyyy")] DateTime Date);

            // Read with the inspected dialect: delimiter ';', header line, decimal separator ',', group separator '.'.

            """), source);
    }

    [Fact]
    public void WithoutNamespace_NoNamespaceIsDeclared()
    {
        var source = CsvInspector.InspectString("a,b\nx,y\n").ToCSharp("Row");

        Assert.DoesNotContain("namespace", source);
        Assert.StartsWith("#nullable enable\n\npublic record Row(", source);
    }

    [Fact]
    public void NameWithSpace_GetsAColumnAttribute()
    {
        var source = CsvInspector.InspectString("Id,Order date\n1,2026-12-25\n2,2026-01-13\n").ToCSharp("Order");

        Assert.Contains("[property: Column(\"Order date\"), CsvFormat(\"yyyy-MM-dd\")] DateTime OrderDate", source);
        Assert.Contains("using System.ComponentModel.DataAnnotations.Schema;\n", source);
    }

    [Fact]
    public void NameWithSpace_WithoutFormat()
    {
        var source = CsvInspector.InspectString("Id,Order date\n1,a\n2,b\n").ToCSharp("Order");

        Assert.Contains("[property: Column(\"Order date\")] string OrderDate", source);
    }

    [Fact]
    public void Collision_BothPropertiesGetAColumnAttribute()
    {
        var source = CsvInspector.InspectString("a b,a_b\nx,y\n", new InspectOptions { HasHeaders = true }).ToCSharp("Row");

        Assert.Contains("[property: Column(\"a b\")] string AB, [property: Column(\"a_b\")] string AB2", source);
    }

    [Fact]
    public void ColumnWithOutlier_IsMarked()
    {
        var csv = Samples.IntColumnWithOutliers(100, i => i == 56 ? "n/a" : i.ToString(CultureInfo.InvariantCulture));
        var inspection = CsvInspector.InspectString(csv);
        Assert.Equal(57, inspection.Anomalies.Single().LineNumber);

        var source = inspection.ToCSharp("Person");

        Assert.Contains("    int Age // check: 1 value did not fit (first on line 57)\n);", source);
    }

    [Fact]
    public void SeveralOutliers_AreCounted()
    {
        var csv = Samples.IntColumnWithOutliers(100, i => i is 10 or 20 ? "n/a" : i.ToString(CultureInfo.InvariantCulture));

        var source = CsvInspector.InspectString(csv).ToCSharp("Person");

        Assert.Contains("int Age // check: 2 values did not fit (first on line 11)", source);
    }

    [Fact]
    public void DuplicateColumnName_IsMarked()
    {
        // Read by name, both properties get the first column's values; the reader matches the first header.
        var source = CsvInspector.InspectString(ExportSamples.Duplicates).ToCSharp("Row");

        Assert.Contains("    int A,\n", source);
        Assert.Contains("    [property: Column(\"A\")] int A2, // check: duplicate column name; reads the values of column 0\n", source);
        Assert.Contains("    [property: Column(\"Column2\")] int Column22 // check: duplicate column name; reads the values of column 2\n", source);
        Assert.Contains(
            "    [property: Column(\"A\")] int A2 // check: duplicate column name; reads the values of column 0\n",
            CsvInspector.InspectString("A,A\n1,2\n3,4\n").ToCSharp("Row"));
    }

    [Fact]
    public void AmbiguousDate_IsMarked()
    {
        var source = CsvInspector.InspectString("Id,Date\n1,03/04/2026\n2,05/06/2026\n").ToCSharp("Row");

        Assert.Equal(Normalize("""
            #nullable enable

            using System;
            using Net.Code.Csv;

            public record Row(
                int Id,
                [property: CsvFormat("dd/MM/yyyy")] DateTime Date // check: dd/MM/yyyy or MM/dd/yyyy
            );

            // Read with the inspected dialect: delimiter ',', header line, decimal separator '.', group separator ','.

            """), source);
    }

    [Fact]
    public void AmbiguousSeparator_IsMarkedOnDecimalColumns()
    {
        // 1.234 reads as one thousand two hundred thirty-four or as one point two three four.
        var inspection = CsvInspector.InspectString("Name;Amount;Count\nJan;1.234;1\nPiet;5.678;2\n");
        Assert.Equal(Confidence.Low, inspection.NumberFormatConfidence);

        var source = inspection.ToCSharp("Row");

        Assert.Contains("decimal Amount, // check: decimal separator '.' or ','\n", source);
        Assert.Contains("    int Count\n", source);
    }

    [Fact]
    public void LongDeclaration_HasOneParameterPerLine()
    {
        var source = CsvInspector.InspectString(ExportSamples.AllTypes).ToCSharp("Row");

        Assert.Contains("public record Row(\n    int Id,\n    bool Active,\n", source);
        Assert.Contains("[property: Column(\"N Name\")] string? NName\n);\n", source);
    }

    [Theory]
    [InlineData("")]
    [InlineData("2Rows")]
    [InlineData("class")]
    [InlineData("record")]
    [InlineData("required")]
    [InlineData("scoped")]
    [InlineData("file")]
    [InlineData("My Row")]
    public void InvalidTypeName_Throws(string typeName)
        => Assert.Throws<ArgumentException>(() => CsvInspector.InspectString(ExportSamples.Orders).ToCSharp(typeName));

    [Theory]
    [InlineData("Shop.")]
    [InlineData("Shop..Imports")]
    [InlineData("Shop-Imports")]
    public void InvalidNamespace_Throws(string @namespace)
        => Assert.Throws<ArgumentException>(() => CsvInspector.InspectString(ExportSamples.Orders).ToCSharp("Order", @namespace));

    public static TheoryData<string, LanguageVersion, bool, bool> CompileCases()
    {
        var data = new TheoryData<string, LanguageVersion, bool, bool>();
        foreach (var input in new[] { ExportSamples.Orders, ExportSamples.AllTypes, ExportSamples.HostileHeaders, ExportSamples.Duplicates, ExportSamples.ContextualKeywords })
        {
            foreach (var version in new[] { LanguageVersion.CSharp10, LanguageVersion.Latest })
            {
                foreach (var nullable in new[] { false, true })
                {
                    foreach (var implicitUsings in new[] { false, true })
                    {
                        data.Add(input, version, nullable, implicitUsings);
                    }
                }
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(CompileCases))]
    public void GeneratedSource_CompilesWithoutWarnings(string input, LanguageVersion version, bool nullable, bool implicitUsings)
    {
        foreach (var @namespace in new[] { null, "Shop.Imports" })
        {
            var source = CsvInspector.InspectString(input).ToCSharp("Order", @namespace);

            var (_, problems) = GeneratedSource.Compile(version, nullable, implicitUsings, source);

            Assert.True(problems.Count == 0, source + "\n" + string.Join("\n", problems));
        }
    }

    [Fact]
    public void HostileHeaders_GetDistinctIdentifiersAndEscapedColumnNames()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.HostileHeaders);
        Assert.True(inspection.Dialect.HasHeaders);

        var source = inspection.ToCSharp("Order");

        Assert.Contains("[property: Column(\"class\")] int Class", source);
        Assert.Contains("[property: Column(\"Order\")] int Order2", source);
        Assert.Contains("[property: Column(\"say \\\"hi\\\"\")] int SayHi", source);
        Assert.Contains("[property: Column(\"back\\\\slash\")] int BackSlash", source);
        Assert.Contains("[property: Column(\"two\\nlines\")] int TwoLines", source);
        Assert.Contains("[property: Column(\"---\")] int Column15", source);
        Assert.Contains("int Größe", source);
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

    public static TheoryData<string> Inputs() =>
        [ExportSamples.Orders, ExportSamples.AllTypes, ExportSamples.HostileHeaders, ExportSamples.NoHeaderIsoDateTimes, ExportSamples.ContextualKeywords];

    [Fact]
    public void NoHeaderIsoDateTimes_IsInspectedAsExpected()
    {
        var inspection = CsvInspector.InspectString(ExportSamples.NoHeaderIsoDateTimes);

        Assert.False(inspection.Dialect.HasHeaders);
        Assert.Contains("public record Order(int Column0, [property: CsvFormat(\"yyyy-MM-dd'T'HH:mm:ss\")] DateTime Column1, string Column2);", inspection.ToCSharp("Order"));
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public void GeneratedRecord_ReadsLikeTheSchema(string input)
    {
        var inspection = CsvInspector.InspectString(input);
        var source = inspection.ToCSharp("Order");
        var (image, problems) = GeneratedSource.Compile(LanguageVersion.CSharp10, nullable: true, implicitUsings: false, source, Reader);
        Assert.True(image != null, string.Join("\n", problems));
        var read = Assembly.Load(image!).GetType("RoundTrip")!.GetMethod("Read")!;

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
        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual);
    }
}
