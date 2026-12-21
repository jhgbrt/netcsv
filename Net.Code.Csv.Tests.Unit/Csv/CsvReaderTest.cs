//	LumenWorks.Framework.Tests.Unit.IO.CSV.CsvReaderTest
//	Copyright (c) 2005 Sébastien Lorion
//
//	MIT license (http://en.wikipedia.org/wiki/MIT_License)
//
//	Permission is hereby granted, free of charge, to any person obtaining a copy
//	of this software and associated documentation files (the "Software"), to deal
//	in the Software without restriction, including without limitation the rights 
//	to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
//	of the Software, and to permit persons to whom the Software is furnished to do so, 
//	subject to the following conditions:
//
//	The above copyright notice and this permission notice shall be included in all 
//	copies or substantial portions of the Software.
//
//	THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, 
//	INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR
//	PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE 
//	FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE,
//	ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.


// A special thanks goes to "shriop" at CodeProject for providing many of the standard and Unicode parsing tests.


using System.IO;
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.IO.Csv;


public class CsvReaderTest
{
    #region Argument validation tests

    #region Constructors

    [Test]
    public void ReadCsv_FromString_WhenStringIsNull_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
        {
            using (ReadCsv.FromString(null))
            {
            }
        });
    }


    [Test]
    public void ReadCsv_FromStream_WhenStreamIsNull_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
        {
            using (ReadCsv.FromStream(null))
            {
            }
        });
    }

    [Test]
    public void Constructor_StreamIsNull_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
        {
            using (ReadCsv.FromFile(null))
            {
            }
        });
    }

    #endregion

    #region Indexers

    [Test]
    public void Indexer_Negative_Throws()
    {
        Assert.ThrowsExactly<IndexOutOfRangeException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1);
            csv.Read();
            var s = csv[-1];
        });
    }

    [Test]
    public void Indexer_BeyondRecordSize_Throws()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1);
            csv.Read();
            var s = csv[CsvReaderSampleData.SampleData1RecordCount];
        });
    }

    [Test]
    public void ConstructedWithoutHeaders_IndexerByInvalidHeader_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1);
            csv.Read();
            var s = csv["asdf"];
        });
    }

    [Test]
    public void ConstructedWithoutHeaders_IndexerByValidHeader_DataHasHeaders_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1, hasHeaders: false);
            csv.Read();
            var s = csv[CsvReaderSampleData.SampleData1Header0];
        });
    }

    [Test]
    public void ConstructedWithoutHeaders_Indexer_Null_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1, hasHeaders: false);
            csv.Read();
            var s = csv[null];
        });
    }

    [Test]
    public void ConstructedWithoutHeaders_IndexByEmptyString_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1, hasHeaders: false);
            csv.Read();
            var s = csv[string.Empty];
        });
    }

    [Test]
    public void ConstructedWithHeaders_IndexByNull_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1, hasHeaders: true);
            csv.Read();
            var s = csv[null];
        });
    }

    [Test]
    public void ConstructedWithHeaders_IndexByEmptyString_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1, hasHeaders: true);
            csv.Read();
            var s = csv[string.Empty];
        });
    }

    [Test]
    public void ConstructedWithHeaders_IndexByNonExistingHeader_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1, hasHeaders: true);
            csv.Read();
            var s = csv["asdf"];
        });
    }

    #endregion

    #region CopyCurrentRecordTo

    [Test]
    public void GetValues_Null_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1);
            csv.Read();
            csv.GetValues(null);
        });
    }

    [Test]
    public void GetValues_ArrayTooSmall_ThrowsArgumentException()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
        {
            using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1);
            csv.Read();
            csv.GetValues(new string[CsvReaderSampleData.SampleData1RecordCount - 1]);
        });
    }


    #endregion

    #endregion

    #region Parsing tests

    [Test]
    public async Task ParsingTest1()
    {
        const string data = "1\r\n\r\n1";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");

        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest2()
    {
        // ["Bob said, ""Hey!""",2, 3 ]
        const string data = "\"Bob said, \"\"Hey!\"\"\",2, 3 ";

        using (var csv = ReadCsv.FromString(data, trimmingOptions: ValueTrimmingOptions.UnquotedOnly))
        {
            await Assert.That(csv.Read()).IsTrue();
            await Assert.That(csv[0]).IsEqualTo(@"Bob said, ""Hey!""");
            await Assert.That(csv[1]).IsEqualTo("2");
            await Assert.That(csv[2]).IsEqualTo("3");

            await Assert.That(csv.Read()).IsFalse();
        }

        using (var csv = ReadCsv.FromString(data, trimmingOptions: ValueTrimmingOptions.None))
        {
            await Assert.That(csv.Read()).IsTrue();
            await Assert.That(csv[0]).IsEqualTo(@"Bob said, ""Hey!""");
            await Assert.That(csv[1]).IsEqualTo("2");
            await Assert.That(csv[2]).IsEqualTo(" 3 ");

            await Assert.That(csv.Read()).IsFalse();
        }
    }

    [Test]
    public async Task ParsingTest3()
    {
        const string data = "1\r\n2\n";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("2");

        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest4()
    {
        const string data = "\"\n\r\n\n\r\r\",,\t,\n";

        using var csv = ReadCsv.FromString(data, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        await Assert.That(csv.Read()).IsTrue();

        await Assert.That(csv.FieldCount).IsEqualTo(4);

        await Assert.That(csv[0]).IsEqualTo("\n\r\n\n\r\r");
        await Assert.That(csv[1]).IsEqualTo("");
        await Assert.That(csv[2]).IsEqualTo("");
        await Assert.That(csv[3]).IsEqualTo("");

        await Assert.That(csv.Read()).IsFalse();
    }


    [Test]
    public async Task ParsingTest6()
    {
        const string data = "1,2";
        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv[1]).IsEqualTo("2");
        await Assert.That(csv.FieldCount).IsEqualTo(2);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest7()
    {
        const string data = "\r\n1\r\n";
        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest8()
    {
        const string data = "\"bob said, \"\"Hey!\"\"\",2, 3 ";

        using var csv = ReadCsv.FromString(data, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("bob said, \"Hey!\"");
        await Assert.That(csv[1]).IsEqualTo("2");
        await Assert.That(csv[2]).IsEqualTo("3");
        await Assert.That(csv.FieldCount).IsEqualTo(3);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest9()
    {
        const string data = ",";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo(String.Empty);
        await Assert.That(csv[1]).IsEqualTo(String.Empty);
        await Assert.That(csv.FieldCount).IsEqualTo(2);
    }

    [Test]
    public async Task ParsingTest10()
    {
        const string data = "1\r\n2";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("2");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest11()
    {
        const string data = "1\n2";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("2");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest12()
    {
        const string data = "1\r\n2";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("2");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest13()
    {
        const string data = "1\r";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest14()
    {
        const string data = "1\n";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest15()
    {
        const string data = "1\r\n";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest17()
    {
        const string data = "\"July 4th, 2005\"";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("July 4th, 2005");
    }

    [Test]
    public async Task ParsingTest18()
    {
        const string data = " 1";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo(" 1");
    }

    [Test]
    public async Task ParsingTest19()
    {
        string data = String.Empty;

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest20()
    {
        const string data = "user_id,name\r\n1,Bruce";

        using var csv = ReadCsv.FromString(data, hasHeaders: true);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv[1]).IsEqualTo("Bruce");
        await Assert.That(csv.FieldCount).IsEqualTo(2);
        await Assert.That(csv["user_id"]).IsEqualTo("1");
        await Assert.That(csv["name"]).IsEqualTo("Bruce");
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task SupportsMultilineQuotedFields()
    {
        const string data = "\"data \r\n here\"";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("data \r\n here");
    }

    [Test]
    public async Task ParsingTest22()
    {
        const string data = ",,\n1,";

        using var csv = ReadCsv.FromString(data, delimiter: ',', emptyLineAction: EmptyLineAction.None, missingFieldAction: MissingFieldAction.ReplaceByNull);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv.FieldCount).IsEqualTo(3);

        await Assert.That(csv[0]).IsEqualTo(String.Empty);
        await Assert.That(csv[1]).IsEqualTo(String.Empty);
        await Assert.That(csv[2]).IsEqualTo(String.Empty);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv[1]).IsEqualTo(String.Empty);
        await Assert.That(csv[2]).IsNull();
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest23()
    {
        const string data = "\"double\"\"\"\"double quotes\"";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("double\"\"double quotes");
    }

    [Test]
    public async Task ParsingTest24()
    {
        const string data = "1\r";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
    }

    [Test]
    public async Task ParsingTest25()
    {
        const string data = "1\r\n";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
    }

    [Test]
    public async Task ParsingTest26()
    {
        const string data = "1\n";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
    }

    [Test]
    public async Task ParsingTest27()
    {
        const string data = "'bob said, ''Hey!''',2, 3 ";

        using var csv = ReadCsv.FromString(data, quote: '\'', escape: '\'', trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("bob said, 'Hey!'");
        await Assert.That(csv[1]).IsEqualTo("2");
        await Assert.That(csv[2]).IsEqualTo("3");
    }

    [Test]
    public async Task ParsingTest28()
    {
        const string data = "\"data \"\" here\"";

        using var csv = ReadCsv.FromString(data, quote: '\0', escape: '\\');
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("\"data \"\" here\"");
    }

    [Test]
    public async Task ParsingTest29()
    {
        string data = new String('a', 75) + "," + new String('b', 75);

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo(new String('a', 75));
        await Assert.That(csv[1]).IsEqualTo(new String('b', 75));
        await Assert.That(csv.FieldCount).IsEqualTo(2);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest30()
    {
        const string data = "1\r\n\r\n1";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest31()
    {
        const string data = "1\r\n# bunch of crazy stuff here\r\n1";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
    }

    [Test]
    public async Task ParsingTest32()
    {
        const string data = "\"1\",Bruce\r\n\"2\n\",Toni\r\n\"3\",Brian\r\n";

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("1");
        await Assert.That(csv[1]).IsEqualTo("Bruce");
        await Assert.That(csv.FieldCount).IsEqualTo(2);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("2\n");
        await Assert.That(csv[1]).IsEqualTo("Toni");
        await Assert.That(csv.FieldCount).IsEqualTo(2);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("3");
        await Assert.That(csv[1]).IsEqualTo("Brian");
        await Assert.That(csv.FieldCount).IsEqualTo(2);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest33()
    {
        const string data = "\"double\\\\\\\\double backslash\"";

        using var csv = ReadCsv.FromString(data, escape: '\\');
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("double\\\\double backslash");
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest34()
    {
        const string data = "\"Chicane\", \"Love on the Run\", \"Knight Rider\", \"This field contains a comma, but it doesn't matter as the field is quoted\"\r\n" +
                  "\"Samuel Barber\", \"Adagio for Strings\", \"Classical\", \"This field contains a double quote character, \"\", but it doesn't matter as it is escaped\"";

        using var csv = ReadCsv.FromString(data, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("Chicane");
        await Assert.That(csv[1]).IsEqualTo("Love on the Run");
        await Assert.That(csv[2]).IsEqualTo("Knight Rider");
        await Assert.That(csv[3]).IsEqualTo("This field contains a comma, but it doesn't matter as the field is quoted");
        await Assert.That(csv.FieldCount).IsEqualTo(4);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("Samuel Barber");
        await Assert.That(csv[1]).IsEqualTo("Adagio for Strings");
        await Assert.That(csv[2]).IsEqualTo("Classical");
        await Assert.That(csv[3]).IsEqualTo("This field contains a double quote character, \", but it doesn't matter as it is escaped");
        await Assert.That(csv.FieldCount).IsEqualTo(4);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest35()
    {
        var data = "\t";
        using var csv = ReadCsv.FromString(data, delimiter: '\t');
        await Assert.That(csv.FieldCount).IsEqualTo(2);

        await Assert.That(csv.Read()).IsTrue();

        await Assert.That(csv[0]).IsEqualTo(string.Empty);
        await Assert.That(csv[1]).IsEqualTo(string.Empty);

        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public void ParsingTest36()
    {
        using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1, hasHeaders: true);
    }

    [Test]
    public async Task ParsingTest37()
    {
        using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1,
            hasHeaders: true,
            trimmingOptions: ValueTrimmingOptions.UnquotedOnly,
            schema: CsvReaderSampleData.SampleData1Schema);
        await CsvReaderSampleData.CheckSampleData1(csv, true, false);
    }

    [Test]
    public async Task ParsingTest38()
    {
        using var reader = ReadCsv.FromString("abc,def,ghi\n");
        int fieldCount = reader.FieldCount;

        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader[0]).IsEqualTo("abc");
        await Assert.That(reader[1]).IsEqualTo("def");
        await Assert.That(reader[2]).IsEqualTo("ghi");

        await Assert.That(reader.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest39()
    {
        using var csv = ReadCsv.FromString("00,01,   \n10,11,   ", trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("00");
        await Assert.That(csv[1]).IsEqualTo("01");
        await Assert.That(csv[2]).IsEqualTo("");

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("10");
        await Assert.That(csv[1]).IsEqualTo("11");
        await Assert.That(csv[2]).IsEqualTo("");

        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest40()
    {
        const string data = "\"00\",\n\"10\",";
        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.FieldCount).IsEqualTo(2);

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("00");
        await Assert.That(csv[1]).IsEqualTo(string.Empty);

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("10");
        await Assert.That(csv[1]).IsEqualTo(string.Empty);

        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task UnquotedValuesShouldBeTrimmed()
    {
        const string data = "First record          ,Second record";
        using var csv = ReadCsv.FromString(data, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        await Assert.That(csv.FieldCount).IsEqualTo(2);

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("First record");
        await Assert.That(csv[1]).IsEqualTo("Second record");

        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task SpaceBecomesEmptyField()
    {
        var data = " ";
        using var csv = ReadCsv.FromString(data, trimmingOptions: ValueTrimmingOptions.UnquotedOnly, emptyLineAction: EmptyLineAction.None);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv.FieldCount).IsEqualTo(1);
        await Assert.That(csv[0]).IsEqualTo(string.Empty);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task ParsingTest43()
    {
        var data = "a,b\n   ";
        using var csv = ReadCsv.FromString(data,
            missingFieldAction: MissingFieldAction.ReplaceByNull,
            trimmingOptions: ValueTrimmingOptions.All,
            emptyLineAction: EmptyLineAction.None);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv.FieldCount).IsEqualTo(2);
        await Assert.That(csv[0]).IsEqualTo("a");
        await Assert.That(csv[1]).IsEqualTo("b");

        csv.Read();
        await Assert.That(csv[0]).IsEqualTo(string.Empty);
        await Assert.That(csv[1]).IsNull();
    }

    #endregion

    #region UnicodeParsing tests

    [Test]
    public async Task UnicodeParsingTest1()
    {
        // control characters and comma are skipped

        char[] raw = new char[65536 - 13];

        for (int i = 0; i < raw.Length; i++)
            raw[i] = (char)(i + 14);

        raw[44 - 14] = ' '; // skip comma

        var data = new string(raw);

        using var csv = ReadCsv.FromString(data);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo(data);
        await Assert.That(csv.Read()).IsFalse();
    }

    static byte[] ToByteArray(string s)
    {
        using MemoryStream stream = new();
        using (TextWriter writer = new StreamWriter(stream, Encoding.Unicode))
        {
            writer.WriteLine(s);
        }

        return stream.ToArray();
    }

    [Test]
    public async Task UnicodeParsingTest2()
    {
        var test = "München";
        var buffer = ToByteArray(test);
        using var csv = ReadCsv.FromStream(new MemoryStream(buffer), encoding: Encoding.Unicode);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo(test);
        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task UnicodeParsingTest3()
    {
        var test = "München";
        var buffer = ToByteArray(test);
        using var csv = ReadCsv.FromStream(new MemoryStream(buffer), encoding: Encoding.Unicode);
        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo(test);
        await Assert.That(csv.Read()).IsFalse();
    }

    #endregion

    #region FieldCount

    [Test]
    public async Task FieldCountTest1()
    {
        using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1,
            trimmingOptions: ValueTrimmingOptions.UnquotedOnly
            );
        await CsvReaderSampleData.CheckSampleData1(csv, false, true);
    }

    #endregion

    #region GetFieldHeaders

    [Test]
    public async Task GetFieldHeadersTest1()
    {
        using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1);
        string[] headers = csv.GetFieldHeaders();

        await Assert.That(headers).IsNotNull();
        await Assert.That(headers.Length).IsEqualTo(6);
    }

    [Test]
    public async Task GetFieldHeadersTest2()
    {
        using var csv = ReadCsv.FromString(CsvReaderSampleData.SampleData1, schema: CsvReaderSampleData.SampleData1Schema);
        string[] headers = csv.GetFieldHeaders();

        await Assert.That(headers).IsNotNull();
        await Assert.That(headers.Length).IsEqualTo(CsvReaderSampleData.SampleData1RecordCount);

        await Assert.That(headers[0]).IsEqualTo(CsvReaderSampleData.SampleData1Header0);
        await Assert.That(headers[1]).IsEqualTo(CsvReaderSampleData.SampleData1Header1);
        await Assert.That(headers[2]).IsEqualTo(CsvReaderSampleData.SampleData1Header2);
        await Assert.That(headers[3]).IsEqualTo(CsvReaderSampleData.SampleData1Header3);
        await Assert.That(headers[4]).IsEqualTo(CsvReaderSampleData.SampleData1Header4);
        await Assert.That(headers[5]).IsEqualTo(CsvReaderSampleData.SampleData1Header5);

        await Assert.That(csv.GetOrdinal(CsvReaderSampleData.SampleData1Header0)).IsEqualTo(0);
        await Assert.That(csv.GetOrdinal(CsvReaderSampleData.SampleData1Header1)).IsEqualTo(1);
        await Assert.That(csv.GetOrdinal(CsvReaderSampleData.SampleData1Header2)).IsEqualTo(2);
        await Assert.That(csv.GetOrdinal(CsvReaderSampleData.SampleData1Header3)).IsEqualTo(3);
        await Assert.That(csv.GetOrdinal(CsvReaderSampleData.SampleData1Header4)).IsEqualTo(4);
        await Assert.That(csv.GetOrdinal(CsvReaderSampleData.SampleData1Header5)).IsEqualTo(5);
    }

    [Test]
    public async Task OnlyComments()
    {
        var data = "#asdf\n\n#asdf,asdf";
        using var csv = ReadCsv.FromString(data, hasHeaders: true);
        string[] headers = csv.GetFieldHeaders();

        await Assert.That(headers).IsNotNull();
        await Assert.That(headers).IsEmpty();
    }

    [Test]
    public async Task GetFieldHeaders_WithEmptyHeaderNames()
    {
        var data = ",  ,,aaa,\"   \",,,";

        using var csv = ReadCsv.FromString(data, hasHeaders: true);
        await Assert.That(csv.Read()).IsFalse();
        await Assert.That(csv.FieldCount).IsEqualTo(8);

        string[] headers = csv.GetFieldHeaders();
        await Assert.That(headers.Length).IsEqualTo(csv.FieldCount);

        await Assert.That(headers[3]).IsEqualTo("aaa");
        foreach (var index in new int[] { 0, 1, 2, 4, 5, 6, 7 })
            await Assert.That(headers[index]).IsEqualTo("Column" + index.ToString());
    }

    #endregion

    #region SkipEmptyLines

    [Test]
    public async Task SkipEmptyLinesTest1()
    {
        var data = "00\n\n10";
        using var csv = ReadCsv.FromString(data, emptyLineAction: EmptyLineAction.None);
        await Assert.That(csv.FieldCount).IsEqualTo(1);

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("00");

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo(string.Empty);

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("10");

        await Assert.That(csv.Read()).IsFalse();
    }

    [Test]
    public async Task SkipEmptyLinesTest2()
    {
        var data = "00\n\n10";
        using var csv = ReadCsv.FromString(data, emptyLineAction: EmptyLineAction.Skip);
        await Assert.That(csv.FieldCount).IsEqualTo(1);

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("00");

        await Assert.That(csv.Read()).IsTrue();
        await Assert.That(csv[0]).IsEqualTo("10");

        await Assert.That(csv.Read()).IsFalse();
    }

    #endregion

    #region Trimming tests
    [Test]
    [Arguments("", ValueTrimmingOptions.None, new string[] { })]
    [Arguments("", ValueTrimmingOptions.QuotedOnly, new string[] { })]
    [Arguments("", ValueTrimmingOptions.UnquotedOnly, new string[] { })]
    [Arguments(" aaa , bbb , ccc ", ValueTrimmingOptions.None, new string[] { " aaa ", " bbb ", " ccc " })]
    [Arguments(" aaa , bbb , ccc ", ValueTrimmingOptions.QuotedOnly, new string[] { " aaa ", " bbb ", " ccc " })]
    [Arguments(" aaa , bbb , ccc ", ValueTrimmingOptions.UnquotedOnly, new string[] { "aaa", "bbb", "ccc" })]
    [Arguments("\" aaa \",\" bbb \",\" ccc \"", ValueTrimmingOptions.None, new string[] { " aaa ", " bbb ", " ccc " })]
    [Arguments("\" aaa \",\" bbb \",\" ccc \"", ValueTrimmingOptions.QuotedOnly, new string[] { "aaa", "bbb", "ccc" })]
    [Arguments("\" aaa \",\" bbb \",\" ccc \" ", ValueTrimmingOptions.QuotedOnly, new string[] { "aaa", "bbb", "ccc" })]
    [Arguments("\" aaa \",\" bbb \" ,\" ccc \"", ValueTrimmingOptions.QuotedOnly, new string[] { "aaa", "bbb", "ccc" })]
    [Arguments("\" aaa \",\" bbb \",\" ccc \"", ValueTrimmingOptions.UnquotedOnly, new string[] { " aaa ", " bbb ", " ccc " })]
    [Arguments(" aaa , bbb ,\" ccc \"", ValueTrimmingOptions.None, new string[] { " aaa ", " bbb ", " ccc " })]
    [Arguments(" aaa , bbb ,\" ccc \"", ValueTrimmingOptions.QuotedOnly, new string[] { " aaa ", " bbb ", "ccc" })]
    [Arguments(" aaa , bbb ,\" ccc \"", ValueTrimmingOptions.UnquotedOnly, new string[] { "aaa", "bbb", " ccc " })]
    public async Task TrimFieldValuesTest(string data, ValueTrimmingOptions trimmingOptions, params string[] expected)
    {
        using var csv = ReadCsv.FromString(data, trimmingOptions: trimmingOptions);
        while (csv.Read())
        {
            var actual = new string[csv.FieldCount];
            csv.GetValues(actual);

            await Assert.That(actual).IsEquivalentTo(expected, CollectionOrdering.Matching);
        }
    }

    #endregion
}
