using System.Threading.Tasks;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class ReadCsvTests
{
    private static string[] Read(string data,
        char? quote = '"',
        char delimiter = ',',
        char escape = '"',
        char? comment = '#',
        bool hasHeaders = false,
        ValueTrimmingOptions trimmingOptions = ValueTrimmingOptions.None,
        MissingFieldAction missingFieldAction = MissingFieldAction.ParseError,
        QuotesInsideQuotedFieldAction quoteInsideQuotedFieldAction = QuotesInsideQuotedFieldAction.Ignore,
        bool skipEmptyLines = false,
        CsvBehaviour behaviour = null)
    {
        var reader = ReadCsv.FromString(data,
            quote,
            delimiter,
            escape,
            comment,
            hasHeaders,
            trimmingOptions,
            missingFieldAction,
            skipEmptyLines ? EmptyLineAction.Skip : EmptyLineAction.None,
            quoteInsideQuotedFieldAction,
            behaviour: behaviour);
        reader.Read();
        string[] results = new string[reader.FieldCount];
        reader.GetValues(results);
        return results;
    }

    [Test]
    public void NullData_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Read(null));
    }

    [Test]
    public async Task EmptyString_WhenSkipEmptyLinesIsFalse_ReadsEmptyStringIntoEmptyField()
    {
        var data = "";
        var result = Read(data, skipEmptyLines: false);
        await Assert.That(result).IsEquivalentTo(new string[] { string.Empty }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task EmptyString_WhenSkipEmptyLinesIsTrue_EmptyStringIsNotRead()
    {
        var data = "";
        var result = ReadCsv.FromString(data, emptyLineAction: EmptyLineAction.Skip);
        await Assert.That(result.Read()).IsFalse();
    }

    [Test]
    public async Task SingleDelimiter_IsReadAsTwoEmptyFields()
    {
        var data = ",";
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo(new string[] { string.Empty, string.Empty }, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(',')]
    [Arguments(';')]
    [Arguments('\t')]
    [Arguments('|')]
    [Arguments('x')]
    public async Task AllowedDelimiterCharacters(char delimiter)
    {
        var data = $"{delimiter}";
        var result = Read(data, delimiter: delimiter);
        await Assert.That(result).IsEquivalentTo(new string[] { string.Empty, string.Empty }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task SimpleStringField_IsReadAsString()
    {
        var data = "x";
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo(new string[] { "x" }, CollectionOrdering.Matching);
    }
    [Test]
    public async Task QuotedStringField_IsReadAsString()
    {
        var data = """
            "x"
            """;
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo(new string[] { "x" }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task QuotedStringCanContainNewline()
    {
        var data = """
            "x
            "
            """;
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo(new string[] { """
            x

            """ }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task QuotedStringCanContainEscapedQuote()
    {
        var data = """
            "a""b"
            """;
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo(["a\"b"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task QuotedString_WhenUnescapedQuoteEncounterd_AndShouldIgnore_ThenFieldContainsQuote()
    {
        var data = """
            "a"b"
            """;
        var result = Read(data, quoteInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.Ignore);
        await Assert.That(result).IsEquivalentTo(["a\"b"], CollectionOrdering.Matching);
    }
    [Test]
    public void QuotedString_WhenUnescapedQuoteEncounterd_AndShouldThrow_ThenThrows()
    {
        var data = """
            "a"b"
            """;
        Assert.ThrowsExactly<MalformedCsvException>(() => Read(data, quoteInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.ThrowException));
    }
    [Test]
    public async Task QuotedString_WhenUnescapedQuoteEncounterd_AndAdvanceToNextLine_ThenIgnoresRestOfField()
    {
        var data = """
            "a"b"
            """;
        var result = Read(data, quoteInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.AdvanceToNextLine);
        await Assert.That(result).IsEquivalentTo(["a"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CommentIsIgnored()
    {
        var data = "#whatever";
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo([string.Empty], CollectionOrdering.Matching);
    }

    [Test]
    public async Task TwoFields()
    {
        var data = "a,b";
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo(["a", "b"], CollectionOrdering.Matching);
    }
    [Test]
    public async Task TwoFields_FirstFieldWithNewLine()
    {
        var data = """
            "a
            ",b
            """;
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo(["""
            a

            """, "b"], CollectionOrdering.Matching);
    }
    [Test]
    public async Task TwoFields_SecondFieldWithQuotes()
    {
        var data = """
            "a
            ","b"
            """;
        var result = Read(data);
        await Assert.That(result).IsEquivalentTo(["""
            a

            """, "b"], CollectionOrdering.Matching);
    }
    [Test]
    public async Task TwoEmptyLines_ResultInEmptyResult()
    {
        var data = """


            """;
        var result = Read(data);
        await Assert.That(result).IsEmpty();
    }

    [Test]
    [Arguments("a", "a")]
    [Arguments("\"\"", "")]
    [Arguments("\"\"\"\"", "\"")]
    [Arguments("\"\"\"\"\"\"", "\"\"")]
    [Arguments("\"a\"", "a")]
    [Arguments("\"a\"\"a\"", "a\"a")]
    [Arguments("\"a\"\"a\"\"a\"", "a\"a\"a")]
    [Arguments("a\"\"a", "a\"\"a")]
    [Arguments("a\"a\"a", "a\"a\"a")]
    [Arguments(" \"\" ", " \"\" ")]
    [Arguments(" \"a\" ", " \"a\" ")]
    [Arguments(" \"\"", " \"\"")]
    [Arguments(" \"a\"", " \"a\"")]
    [Arguments("a\"\"\"a", "a\"\"\"a")]
    [Arguments("\"a\"a\"a\"", "a\"a\"a")]
    [Arguments("\"\" ", "")]
    [Arguments("\"a\" ", "a")]
    [Arguments("\"a\"\"\"a", "a\"\"a")]
    [Arguments("\"a\"\"\"a\"", "a\"\"a")]
    [Arguments("\"\"a\"", "\"a")]
    [Arguments("\"a\"a\"", "a\"a")]
    [Arguments("\"\"a\"a\"\"", "\"a\"a\"")]
    [Arguments("\"\"\"", "\"")]
    [Arguments("\"\"\"\"\"", "\"\"")]
    public async Task UnescapeEdgeCases_AreParsedAsExpected(string data, string expected)
    {
        var result = Read(data, trimmingOptions: ValueTrimmingOptions.None, quoteInsideQuotedFieldAction: QuotesInsideQuotedFieldAction.Ignore);
        await Assert.That(result).IsEquivalentTo([expected], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("a", "a")]
    [Arguments(" a", "a")]
    [Arguments("a ", "a")]
    [Arguments(" a ", "a")]
    [Arguments(" a a ", "a a")]
    [Arguments("\"a\"", "a")]
    [Arguments("\" a\"", "a")]
    [Arguments("\"a \"", "a")]
    [Arguments("\" a \"", "a")]
    [Arguments("\" a a \"", "a a")]
    [Arguments(" \"a\" ", "\"a\"")]
    [Arguments(" \" a\" ", "\" a\"")]
    [Arguments(" \"a \" ", "\"a \"")]
    [Arguments(" \" a \" ", "\" a \"")]
    [Arguments(" \" a a \" ", "\" a a \"")]
    public async Task TrimmingEdgeCases_AreParsedAsExpected(string data, string expected)
    {
        var result = Read(data, trimmingOptions: ValueTrimmingOptions.All);
        await Assert.That(result).IsEquivalentTo([expected], CollectionOrdering.Matching);
    }

    [Test]
    public void StrictMode_WithTrimAll_WhitespaceBeforeOpeningQuote_Throws()
    {
        var behaviour = CsvBehaviour.Strict() with { TrimmingOptions = ValueTrimmingOptions.All };
        Assert.ThrowsExactly<MalformedCsvException>(() => Read(" \"a\"", behaviour: behaviour));
    }

    [Test]
    public void StrictMode_WithTrimAll_WhitespaceAfterClosingQuote_Throws()
    {
        var behaviour = CsvBehaviour.Strict() with { TrimmingOptions = ValueTrimmingOptions.All };
        Assert.ThrowsExactly<MalformedCsvException>(() => Read("\"a\" ", behaviour: behaviour));
    }

    [Test]
    public async Task ForgivingMode_DisablesQuoting_ReturnsRawFields()
    {
        var behaviour = CsvBehaviour.Forgiving();
        var result = Read("\"a\",\"b\"", quote: null, behaviour: behaviour);
        await Assert.That(result).IsEquivalentTo(["\"a\"", "\"b\""], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ForgivingMode_PreservesWhitespaceWhenTrimmingNone()
    {
        var behaviour = CsvBehaviour.Forgiving();
        var result = Read(" \"a\" ", quote: null, behaviour: behaviour);
        await Assert.That(result).IsEquivalentTo([" \"a\" "], CollectionOrdering.Matching);
    }
}
