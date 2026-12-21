using System.Data;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// A field that does not convert throws <see cref="CsvConversionException"/> with its location, on every path that
/// converts: typed reading, <c>AsEnumerable</c> over a data reader, and the data reader's getters, indexers and
/// <c>GetValue</c>.
/// </summary>
public class ConversionErrorTests
{
    private const string AgeIsText = "Id,Age\n1,42\n2,abc\n";

    private record Row(int Id, int Age);
    private record RowWithNullable(int Id, int? Age);
    private class MutableRow
    {
        public int Id { get; set; }
        public int Age { get; set; }
    }
    private record AB(int a, int b);
    private record Amount(string Name, decimal Value);
    private record Dated([property: CsvFormat("MM/dd/yyyy")] DateTime Date);
    private record Flag(bool Value);
    private record Throwing
    {
        public Throwing(int Id, int Age) => throw new FormatException("from the constructor");
        public int Id { get; }
        public int Age { get; }
    }

    private static async Task AssertAgeIsText(CsvConversionException e, long lineNumber = 3)
    {
        await Assert.That(e.LineNumber).IsEqualTo(lineNumber);
        await Assert.That(e.FieldNumber).IsEqualTo(1);
        await Assert.That(e.ColumnName).IsEqualTo("Age");
        await Assert.That(e.RawValue).IsEqualTo("abc");
        await Assert.That(e.TargetType).IsEqualTo(typeof(int));
        await Assert.That(e.InnerException).IsTypeOf<FormatException>();
    }

    // Typed reading (ReadCsv.FromString<T>, no data reader)

    [Test]
    public async Task IntegerColumnWithText_ThrowsWithLocation()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>(AgeIsText, hasHeaders: true).ToList());

        await AssertAgeIsText(e);
        await Assert.That(e.Culture).IsEqualTo("");
        await Assert.That(e.Format).IsNull();
        await Assert.That(e.Message).Contains("line 3");
        await Assert.That(e.Message).Contains("'Age'");
        await Assert.That(e.Message).Contains("'abc'");
        await Assert.That(e.Message).Contains("Int32");
    }

    [Test]
    public async Task IntegerColumnWithText_IsCaughtAsFormatException()
    {
        var caught = false;
        try
        {
            ReadCsv.FromString<Row>(AgeIsText, hasHeaders: true).ToList();
        }
        catch (FormatException)
        {
            caught = true;
        }

        await Assert.That(caught).IsTrue();
    }

    [Test]
    public async Task TypedReading_NullableProperty_ThrowsWithLocation()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<RowWithNullable>(AgeIsText, hasHeaders: true).ToList());
        await Assert.That(e.LineNumber).IsEqualTo(3);
        await Assert.That(e.TargetType).IsEqualTo(typeof(int));
    }

    [Test]
    public async Task TypedReading_SettableProperties_ThrowsWithLocation()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<MutableRow>(AgeIsText, hasHeaders: true).ToList());
        await AssertAgeIsText(e);
    }

    [Test]
    public async Task TypedReading_WithCulture_ReportsCulture()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() =>
            ReadCsv.FromString<Row>(AgeIsText, hasHeaders: true, cultureInfo: CultureInfo.GetCultureInfo("nl-BE")).ToList());
        await Assert.That(e.Culture).IsEqualTo("nl-BE");
        await Assert.That(e.Message).Contains("culture 'nl-BE'");
    }

    [Test]
    public async Task TypedReading_FieldNumberIsPositionInFile_NotInRecord()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>("Age,Id\nabc,1\n", hasHeaders: true).ToList());
        await Assert.That(e.FieldNumber).IsEqualTo(0);
        await Assert.That(e.ColumnName).IsEqualTo("Age");
        await Assert.That(e.LineNumber).IsEqualTo(2);
    }

    [Test]
    public async Task TypedReading_ErrorFromConstructor_IsNotWrapped()
    {
        var e = Assert.ThrowsExactly<FormatException>(() => ReadCsv.FromString<Throwing>("Id,Age\n1,2\n", hasHeaders: true).ToList());
        await Assert.That(e.Message).IsEqualTo("from the constructor");
    }

    // Line numbers

    [Test]
    public async Task LineNumber_WithoutHeader_CountsFromFirstLine()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>("1,42\n2,abc\n").ToList());
        await Assert.That(e.LineNumber).IsEqualTo(2);
    }

    [Test]
    public async Task LineNumber_FirstLineWithoutHeader_IsOne()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>("1,abc\n2,42\n").ToList());
        await Assert.That(e.LineNumber).IsEqualTo(1);
    }

    [Test]
    public async Task LineNumber_CountsSkippedEmptyAndCommentLines()
    {
        var input = "Id,Age\n\n# comment\n1,42\n\n2,abc\n";
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>(input, hasHeaders: true).ToList());
        await Assert.That(e.LineNumber).IsEqualTo(6);
    }

    [Test]
    public async Task LineNumber_DataReader_CountsSkippedEmptyAndCommentLines()
    {
        var input = "Id,Age\n\n# comment\n1,42\n\n2,abc\n";
        using var reader = ReadCsv.FromString(input, hasHeaders: true);
        reader.Read();
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
        await Assert.That(e.LineNumber).IsEqualTo(6);
    }

    [Test]
    public async Task LineNumber_QuotedLineBreak_IsCounted()
    {
        // As in MalformedCsvException: the physical line where the record starts, counting the line break inside
        // the quoted field of the record before.
        var input = "Id,Age,Note\n1,42,\"a\nb\"\n2,abc,c\n";
        var e = Assert.ThrowsExactly<CsvConversionException>(() =>
            ReadCsv.FromString<RowWithNote>(input, hasHeaders: true).ToList());
        await Assert.That(e.LineNumber).IsEqualTo(4);
    }

    private record RowWithNote(int Id, int Age, string Note);

    [Test]
    public async Task LineNumber_SecondResultSet_CountsFromStartOfInput()
    {
        var input = "Id,Age\n1,42\n\nId,Age\n2,43\n3,abc\n";
        using var reader = ReadCsv.FromString(input, hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult);
        while (reader.Read()) { }
        await Assert.That(reader.NextResult()).IsTrue();
        reader.Read();
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
        await Assert.That(e.LineNumber).IsEqualTo(6);
    }

    // IDataReader getters, indexers and GetValue

    [Test]
    public async Task Getter_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        reader.Read();
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
        await AssertAgeIsText(e);
        await Assert.That(e.Culture).IsEqualTo("");
    }

    [Test]
    public async Task Getter_WithoutSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, cultureInfo: CultureInfo.GetCultureInfo("fr-FR"));
        reader.Read();
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
        await AssertAgeIsText(e);
        await Assert.That(e.Culture).IsEqualTo("fr-FR");
    }

    [Test]
    public async Task Getter_TextColumnInSchema_UsesReaderCulture()
    {
        var schema = new CsvSchemaBuilder().AddInt32("Id").AddString("Age").Schema;
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: schema, cultureInfo: CultureInfo.GetCultureInfo("fr-FR"));
        reader.Read();
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
        await AssertAgeIsText(e);
        await Assert.That(e.Culture).IsEqualTo("fr-FR");
    }

    [Test]
    public void GetValue_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        reader.Read();
        reader.Read();
        Assert.ThrowsExactly<CsvConversionException>(() => reader.GetValue(1));
        Assert.ThrowsExactly<CsvConversionException>(() => _ = reader[1]);
        Assert.ThrowsExactly<CsvConversionException>(() => _ = reader["Age"]);
        Assert.ThrowsExactly<CsvConversionException>(() => reader.GetValues(new object[2]));
        Assert.ThrowsExactly<CsvConversionException>(() => reader.IsDBNull(1));
    }

    [Test]
    public async Task SchemaBuiltWithCulture_ReportsThatCulture()
    {
        var schema = new CsvSchemaBuilder(CultureInfo.GetCultureInfo("nl-BE")).AddInt32("Id").AddDecimal("Age").Schema;
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: schema);
        reader.Read();
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetValue(1));
        await Assert.That(e.Culture).IsEqualTo("nl-BE");
        await Assert.That(e.TargetType).IsEqualTo(typeof(decimal));
    }

    [Test]
    public async Task SchemaWithCallerConverter_ReportsNoCulture()
    {
        var schema = new CsvSchemaBuilder().AddInt32("Id").Add("Age", s => int.Parse(s), false).Schema;
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: schema);
        reader.Read();
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetValue(1));
        await Assert.That(e.Culture).IsNull();
        await Assert.That(e.Message).DoesNotContain("culture");
    }

    [Test]
    public async Task SchemaWithFormat_ReportsFormat()
    {
        var schema = new CsvSchemaBuilder().AddBoolean("Value", "yes", "no").Schema;
        using var reader = ReadCsv.FromString("Value\nyes\nmaybe\n", hasHeaders: true, schema: schema);
        reader.Read();
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetBoolean(0));
        await Assert.That(e.Format).IsEqualTo("yes|no");
        await Assert.That(e.RawValue).IsEqualTo("maybe");
        await Assert.That(e.Message).Contains("format 'yes|no'");
    }

    [Test]
    public async Task Getter_SuccessPath_DoesNotAllocate()
    {
        using var reader = ReadCsv.FromString("Id,Age\n1,42\n", hasHeaders: true);
        reader.Read();
        reader.GetInt32(1);
        reader.GetDecimal(1);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10_000; i++)
        {
            reader.GetInt32(1);
            reader.GetDecimal(1);
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        await Assert.That(allocated).IsEqualTo(0);
    }

    [Test]
    public async Task TypedReading_TypeConverterProperty_ThrowsWithLocation()
    {
        // Enums convert through their TypeConverter, which throws a FormatException for an unknown name.
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Scheduled>("Day\nMonday\nFunday\n", hasHeaders: true).ToList());
        await Assert.That(e.LineNumber).IsEqualTo(3);
        await Assert.That(e.RawValue).IsEqualTo("Funday");
        await Assert.That(e.TargetType).IsEqualTo(typeof(DayOfWeek));
    }

    private record Scheduled(DayOfWeek Day);

    // AsEnumerable over a data reader

    [Test]
    public async Task AsEnumerableOfT_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.AsEnumerable<Row>().ToList());
        await AssertAgeIsText(e);
        await Assert.That(e.Culture).IsEqualTo("");
    }

    [Test]
    public async Task AsEnumerableOfT_WithoutSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, cultureInfo: CultureInfo.GetCultureInfo("fr-FR"));
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.AsEnumerable<Row>().ToList());
        await AssertAgeIsText(e);
        await Assert.That(e.Culture).IsEqualTo("fr-FR");
    }

    [Test]
    public async Task AsEnumerableOfType_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.AsEnumerable(typeof(Row)).ToList());
        await AssertAgeIsText(e);
    }

    [Test]
    public async Task AsEnumerableOfType_SettableProperties_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<MutableRow>());
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.AsEnumerable(typeof(MutableRow)).ToList());
        await AssertAgeIsText(e);
    }

    [Test]
    public async Task AsEnumerableDynamic_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.AsEnumerable().ToList());
        await AssertAgeIsText(e);
    }

    // An OverflowException is wrapped like a FormatException, with the overflow as inner exception

    private const string AgeOutOfRange = "Id,Age\n1,99999999999\n";

    private static async Task AssertAgeOutOfRange(CsvConversionException e)
    {
        await Assert.That(e.InnerException).IsTypeOf<OverflowException>();
        await Assert.That(e.LineNumber).IsEqualTo(2);
        await Assert.That(e.FieldNumber).IsEqualTo(1);
        await Assert.That(e.ColumnName).IsEqualTo("Age");
        await Assert.That(e.RawValue).IsEqualTo("99999999999");
        await Assert.That(e.TargetType).IsEqualTo(typeof(int));
        await Assert.That(e.Message).Contains("99999999999");
        await Assert.That(e.Message).Contains("line 2");
    }

    [Test]
    public async Task Overflow_TypedReading_IsWrapped()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>(AgeOutOfRange, hasHeaders: true).ToList());
        await AssertAgeOutOfRange(e);
    }

    [Test]
    public async Task Overflow_ExistingCatchBlocks_StillHandleIt()
    {
        var caught = false;
        try
        {
            ReadCsv.FromString<Row>(AgeOutOfRange, hasHeaders: true).ToList();
        }
        catch (FormatException)
        {
            caught = true;
        }
        await Assert.That(caught).IsTrue();
    }

    [Test]
    public void Overflow_Getter_IsWrapped()
    {
        using var reader = ReadCsv.FromString(AgeOutOfRange, hasHeaders: true, schema: Schema.From<Row>());
        reader.Read();
        Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
        Assert.ThrowsExactly<CsvConversionException>(() => reader.GetValue(1));
    }

    [Test]
    public void Overflow_GetterWithoutSchema_IsWrapped()
    {
        using var reader = ReadCsv.FromString(AgeOutOfRange, hasHeaders: true);
        reader.Read();
        Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(1));
    }

    [Test]
    public void Overflow_AsEnumerable_IsWrapped()
    {
        using (var reader = ReadCsv.FromString(AgeOutOfRange, hasHeaders: true))
        {
            Assert.ThrowsExactly<CsvConversionException>(() => reader.AsEnumerable<Row>().ToList());
        }
        using (var reader = ReadCsv.FromString(AgeOutOfRange, hasHeaders: true, schema: Schema.From<Row>()))
        {
            Assert.ThrowsExactly<CsvConversionException>(() => reader.AsEnumerable(typeof(Row)).ToList());
        }
    }

    // Hints, end to end (the rules themselves are in ErrorHintsTests)

    [Test]
    public async Task SemicolonFileReadWithComma_HintsSemicolon()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<AB>("a;b\n1;2\n", hasHeaders: true).ToList());
        await Assert.That(e.RawValue).IsEqualTo("1;2");
        await Assert.That(e.LineNumber).IsEqualTo(2);
        await Assert.That(e.Hint).Contains("';'");
        await Assert.That(e.Message).Contains(e.Hint);
    }

    [Test]
    public async Task SemicolonFileReadWithComma_DataReader_HintsSemicolon()
    {
        using var reader = ReadCsv.FromString("a;b\n1;2\n", hasHeaders: true);
        reader.Read();
        var e = Assert.ThrowsExactly<CsvConversionException>(() => reader.GetInt32(0));
        await Assert.That(e.Hint).Contains("';'");
    }

    [Test]
    public async Task DecimalCommaWithInvariantCulture_HintsDecimalSeparator()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() =>
            ReadCsv.FromString<Amount>("Name;Value\nJan;1.234,56\n", delimiter: ';', hasHeaders: true, cultureInfo: CultureInfo.InvariantCulture).ToList());
        await Assert.That(e.RawValue).IsEqualTo("1.234,56");
        await Assert.That(e.Hint).Contains("','");
        await Assert.That(e.Hint).Contains("'.'");
        await Assert.That(e.Hint).Contains("decimal separator");
    }

    [Test]
    public async Task DayFirstDateWithMonthFirstFormat_HintsDayFirstFormat()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Dated>("Date\n25/12/2026\n", hasHeaders: true).ToList());
        await Assert.That(e.Format).IsEqualTo("MM/dd/yyyy");
        await Assert.That(e.Hint).Contains("dd/MM/yyyy");
    }

    [Test]
    public async Task BooleanWordWithoutFormat_HintsFormat()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Flag>("Value\nja\n", hasHeaders: true).ToList());
        await Assert.That(e.Hint).Contains("[CsvFormat(\"ja|nee\")]");
    }

    [Test]
    public async Task PlainTextInIntegerColumn_HasNoHint()
    {
        var e = Assert.ThrowsExactly<CsvConversionException>(() => ReadCsv.FromString<Row>(AgeIsText, hasHeaders: true).ToList());
        await Assert.That(e.Hint).IsNull();
    }
}
