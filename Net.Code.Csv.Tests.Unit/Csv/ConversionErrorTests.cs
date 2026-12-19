using System.Data;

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

    private static void AssertAgeIsText(CsvConversionException e, long lineNumber = 3)
    {
        Assert.Equal(lineNumber, e.LineNumber);
        Assert.Equal(1, e.FieldNumber);
        Assert.Equal("Age", e.ColumnName);
        Assert.Equal("abc", e.RawValue);
        Assert.Equal(typeof(int), e.TargetType);
        Assert.IsType<FormatException>(e.InnerException);
    }

    // Typed reading (ReadCsv.FromString<T>, no data reader)

    [Fact]
    public void IntegerColumnWithText_ThrowsWithLocation()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>(AgeIsText, hasHeaders: true).ToList());

        AssertAgeIsText(e);
        Assert.Equal("", e.Culture);
        Assert.Null(e.Format);
        Assert.Contains("line 3", e.Message);
        Assert.Contains("'Age'", e.Message);
        Assert.Contains("'abc'", e.Message);
        Assert.Contains("Int32", e.Message);
    }

    [Fact]
    public void IntegerColumnWithText_IsCaughtAsFormatException()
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

        Assert.True(caught);
    }

    [Fact]
    public void TypedReading_NullableProperty_ThrowsWithLocation()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<RowWithNullable>(AgeIsText, hasHeaders: true).ToList());
        Assert.Equal(3, e.LineNumber);
        Assert.Equal(typeof(int), e.TargetType);
    }

    [Fact]
    public void TypedReading_SettableProperties_ThrowsWithLocation()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<MutableRow>(AgeIsText, hasHeaders: true).ToList());
        AssertAgeIsText(e);
    }

    [Fact]
    public void TypedReading_WithCulture_ReportsCulture()
    {
        var e = Assert.Throws<CsvConversionException>(() =>
            ReadCsv.FromString<Row>(AgeIsText, hasHeaders: true, cultureInfo: CultureInfo.GetCultureInfo("nl-BE")).ToList());
        Assert.Equal("nl-BE", e.Culture);
        Assert.Contains("culture 'nl-BE'", e.Message);
    }

    [Fact]
    public void TypedReading_FieldNumberIsPositionInFile_NotInRecord()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>("Age,Id\nabc,1\n", hasHeaders: true).ToList());
        Assert.Equal(0, e.FieldNumber);
        Assert.Equal("Age", e.ColumnName);
        Assert.Equal(2, e.LineNumber);
    }

    [Fact]
    public void TypedReading_ErrorFromConstructor_IsNotWrapped()
    {
        var e = Assert.Throws<FormatException>(() => ReadCsv.FromString<Throwing>("Id,Age\n1,2\n", hasHeaders: true).ToList());
        Assert.Equal("from the constructor", e.Message);
    }

    // Line numbers

    [Fact]
    public void LineNumber_WithoutHeader_CountsFromFirstLine()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>("1,42\n2,abc\n").ToList());
        Assert.Equal(2, e.LineNumber);
    }

    [Fact]
    public void LineNumber_FirstLineWithoutHeader_IsOne()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>("1,abc\n2,42\n").ToList());
        Assert.Equal(1, e.LineNumber);
    }

    [Fact]
    public void LineNumber_CountsSkippedEmptyAndCommentLines()
    {
        var input = "Id,Age\n\n# comment\n1,42\n\n2,abc\n";
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>(input, hasHeaders: true).ToList());
        Assert.Equal(6, e.LineNumber);
    }

    [Fact]
    public void LineNumber_DataReader_CountsSkippedEmptyAndCommentLines()
    {
        var input = "Id,Age\n\n# comment\n1,42\n\n2,abc\n";
        using var reader = ReadCsv.FromString(input, hasHeaders: true);
        reader.Read();
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetInt32(1));
        Assert.Equal(6, e.LineNumber);
    }

    [Fact]
    public void LineNumber_QuotedLineBreak_IsCounted()
    {
        // As in MalformedCsvException: the physical line where the record starts, counting the line break inside
        // the quoted field of the record before.
        var input = "Id,Age,Note\n1,42,\"a\nb\"\n2,abc,c\n";
        var e = Assert.Throws<CsvConversionException>(() =>
            ReadCsv.FromString<RowWithNote>(input, hasHeaders: true).ToList());
        Assert.Equal(4, e.LineNumber);
    }

    private record RowWithNote(int Id, int Age, string Note);

    [Fact]
    public void LineNumber_SecondResultSet_CountsFromStartOfInput()
    {
        var input = "Id,Age\n1,42\n\nId,Age\n2,43\n3,abc\n";
        using var reader = ReadCsv.FromString(input, hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult);
        while (reader.Read()) { }
        Assert.True(reader.NextResult());
        reader.Read();
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetInt32(1));
        Assert.Equal(6, e.LineNumber);
    }

    // IDataReader getters, indexers and GetValue

    [Fact]
    public void Getter_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        reader.Read();
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetInt32(1));
        AssertAgeIsText(e);
        Assert.Equal("", e.Culture);
    }

    [Fact]
    public void Getter_WithoutSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, cultureInfo: CultureInfo.GetCultureInfo("fr-FR"));
        reader.Read();
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetInt32(1));
        AssertAgeIsText(e);
        Assert.Equal("fr-FR", e.Culture);
    }

    [Fact]
    public void Getter_TextColumnInSchema_UsesReaderCulture()
    {
        var schema = new CsvSchemaBuilder().AddInt32("Id").AddString("Age").Schema;
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: schema, cultureInfo: CultureInfo.GetCultureInfo("fr-FR"));
        reader.Read();
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetInt32(1));
        AssertAgeIsText(e);
        Assert.Equal("fr-FR", e.Culture);
    }

    [Fact]
    public void GetValue_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        reader.Read();
        reader.Read();
        AssertAgeIsText(Assert.Throws<CsvConversionException>(() => reader.GetValue(1)));
        AssertAgeIsText(Assert.Throws<CsvConversionException>(() => reader[1]));
        AssertAgeIsText(Assert.Throws<CsvConversionException>(() => reader["Age"]));
        AssertAgeIsText(Assert.Throws<CsvConversionException>(() => reader.GetValues(new object[2])));
        AssertAgeIsText(Assert.Throws<CsvConversionException>(() => reader.IsDBNull(1)));
    }

    [Fact]
    public void SchemaBuiltWithCulture_ReportsThatCulture()
    {
        var schema = new CsvSchemaBuilder(CultureInfo.GetCultureInfo("nl-BE")).AddInt32("Id").AddDecimal("Age").Schema;
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: schema);
        reader.Read();
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetValue(1));
        Assert.Equal("nl-BE", e.Culture);
        Assert.Equal(typeof(decimal), e.TargetType);
    }

    [Fact]
    public void SchemaWithCallerConverter_ReportsNoCulture()
    {
        var schema = new CsvSchemaBuilder().AddInt32("Id").Add("Age", s => int.Parse(s), false).Schema;
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: schema);
        reader.Read();
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetValue(1));
        Assert.Null(e.Culture);
        Assert.DoesNotContain("culture", e.Message);
    }

    [Fact]
    public void SchemaWithFormat_ReportsFormat()
    {
        var schema = new CsvSchemaBuilder().AddBoolean("Value", "yes", "no").Schema;
        using var reader = ReadCsv.FromString("Value\nyes\nmaybe\n", hasHeaders: true, schema: schema);
        reader.Read();
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetBoolean(0));
        Assert.Equal("yes|no", e.Format);
        Assert.Equal("maybe", e.RawValue);
        Assert.Contains("format 'yes|no'", e.Message);
    }

    [Fact]
    public void Getter_SuccessPath_DoesNotAllocate()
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

        Assert.Equal(0, allocated);
    }

    [Fact]
    public void TypedReading_TypeConverterProperty_ThrowsWithLocation()
    {
        // Enums convert through their TypeConverter, which throws a FormatException for an unknown name.
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Scheduled>("Day\nMonday\nFunday\n", hasHeaders: true).ToList());
        Assert.Equal(3, e.LineNumber);
        Assert.Equal("Funday", e.RawValue);
        Assert.Equal(typeof(DayOfWeek), e.TargetType);
    }

    private record Scheduled(DayOfWeek Day);

    // AsEnumerable over a data reader

    [Fact]
    public void AsEnumerableOfT_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        var e = Assert.Throws<CsvConversionException>(() => reader.AsEnumerable<Row>().ToList());
        AssertAgeIsText(e);
        Assert.Equal("", e.Culture);
    }

    [Fact]
    public void AsEnumerableOfT_WithoutSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, cultureInfo: CultureInfo.GetCultureInfo("fr-FR"));
        var e = Assert.Throws<CsvConversionException>(() => reader.AsEnumerable<Row>().ToList());
        AssertAgeIsText(e);
        Assert.Equal("fr-FR", e.Culture);
    }

    [Fact]
    public void AsEnumerableOfType_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        var e = Assert.Throws<CsvConversionException>(() => reader.AsEnumerable(typeof(Row)).ToList());
        AssertAgeIsText(e);
    }

    [Fact]
    public void AsEnumerableOfType_SettableProperties_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<MutableRow>());
        var e = Assert.Throws<CsvConversionException>(() => reader.AsEnumerable(typeof(MutableRow)).ToList());
        AssertAgeIsText(e);
    }

    [Fact]
    public void AsEnumerableDynamic_WithSchema_ThrowsWithLocation()
    {
        using var reader = ReadCsv.FromString(AgeIsText, hasHeaders: true, schema: Schema.From<Row>());
        var e = Assert.Throws<CsvConversionException>(() => reader.AsEnumerable().ToList());
        AssertAgeIsText(e);
    }

    // An OverflowException is wrapped like a FormatException, with the overflow as inner exception

    private const string AgeOutOfRange = "Id,Age\n1,99999999999\n";

    private static void AssertAgeOutOfRange(CsvConversionException e)
    {
        Assert.IsType<OverflowException>(e.InnerException);
        Assert.Equal(2, e.LineNumber);
        Assert.Equal(1, e.FieldNumber);
        Assert.Equal("Age", e.ColumnName);
        Assert.Equal("99999999999", e.RawValue);
        Assert.Equal(typeof(int), e.TargetType);
        Assert.Contains("99999999999", e.Message);
        Assert.Contains("line 2", e.Message);
    }

    [Fact]
    public void Overflow_TypedReading_IsWrapped()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>(AgeOutOfRange, hasHeaders: true).ToList());
        AssertAgeOutOfRange(e);
    }

    [Fact]
    public void Overflow_ExistingCatchBlocks_StillHandleIt()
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
        Assert.True(caught);
    }

    [Fact]
    public void Overflow_Getter_IsWrapped()
    {
        using var reader = ReadCsv.FromString(AgeOutOfRange, hasHeaders: true, schema: Schema.From<Row>());
        reader.Read();
        AssertAgeOutOfRange(Assert.Throws<CsvConversionException>(() => reader.GetInt32(1)));
        AssertAgeOutOfRange(Assert.Throws<CsvConversionException>(() => reader.GetValue(1)));
    }

    [Fact]
    public void Overflow_GetterWithoutSchema_IsWrapped()
    {
        using var reader = ReadCsv.FromString(AgeOutOfRange, hasHeaders: true);
        reader.Read();
        AssertAgeOutOfRange(Assert.Throws<CsvConversionException>(() => reader.GetInt32(1)));
    }

    [Fact]
    public void Overflow_AsEnumerable_IsWrapped()
    {
        using (var reader = ReadCsv.FromString(AgeOutOfRange, hasHeaders: true))
        {
            AssertAgeOutOfRange(Assert.Throws<CsvConversionException>(() => reader.AsEnumerable<Row>().ToList()));
        }
        using (var reader = ReadCsv.FromString(AgeOutOfRange, hasHeaders: true, schema: Schema.From<Row>()))
        {
            AssertAgeOutOfRange(Assert.Throws<CsvConversionException>(() => reader.AsEnumerable(typeof(Row)).ToList()));
        }
    }

    // Hints, end to end (the rules themselves are in ErrorHintsTests)

    [Fact]
    public void SemicolonFileReadWithComma_HintsSemicolon()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<AB>("a;b\n1;2\n", hasHeaders: true).ToList());
        Assert.Equal("1;2", e.RawValue);
        Assert.Equal(2, e.LineNumber);
        Assert.Contains("';'", e.Hint);
        Assert.Contains(e.Hint, e.Message);
    }

    [Fact]
    public void SemicolonFileReadWithComma_DataReader_HintsSemicolon()
    {
        using var reader = ReadCsv.FromString("a;b\n1;2\n", hasHeaders: true);
        reader.Read();
        var e = Assert.Throws<CsvConversionException>(() => reader.GetInt32(0));
        Assert.Contains("';'", e.Hint);
    }

    [Fact]
    public void DecimalCommaWithInvariantCulture_HintsDecimalSeparator()
    {
        var e = Assert.Throws<CsvConversionException>(() =>
            ReadCsv.FromString<Amount>("Name;Value\nJan;1.234,56\n", delimiter: ';', hasHeaders: true, cultureInfo: CultureInfo.InvariantCulture).ToList());
        Assert.Equal("1.234,56", e.RawValue);
        Assert.Contains("','", e.Hint);
        Assert.Contains("'.'", e.Hint);
        Assert.Contains("decimal separator", e.Hint);
    }

    [Fact]
    public void DayFirstDateWithMonthFirstFormat_HintsDayFirstFormat()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Dated>("Date\n25/12/2026\n", hasHeaders: true).ToList());
        Assert.Equal("MM/dd/yyyy", e.Format);
        Assert.Contains("dd/MM/yyyy", e.Hint);
    }

    [Fact]
    public void BooleanWordWithoutFormat_HintsFormat()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Flag>("Value\nja\n", hasHeaders: true).ToList());
        Assert.Contains("[CsvFormat(\"ja|nee\")]", e.Hint);
    }

    [Fact]
    public void PlainTextInIntegerColumn_HasNoHint()
    {
        var e = Assert.Throws<CsvConversionException>(() => ReadCsv.FromString<Row>(AgeIsText, hasHeaders: true).ToList());
        Assert.Null(e.Hint);
    }
}
