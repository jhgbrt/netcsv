//	LumenWorks.Framework.Tests.Unit.IO.CSV.CsvReaderSampleData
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

using System.Data;

namespace Net.Code.Csv.Tests.Unit.IO.Csv;

public class CsvReaderSampleData
{
    #region Sample data

    public const int SampleData1RecordCount = 6;
    public const int SampleData1FieldCount = 6;
    public readonly static string[] SampleData1Headers =
    {
            SampleData1Header0,
            SampleData1Header1,
            SampleData1Header2,
            SampleData1Header3,
            SampleData1Header4,
            SampleData1Header5,
        };

    public const string SampleData1Header0 = "First Name";
    public const string SampleData1Header1 = "Last Name";
    public const string SampleData1Header2 = "Address";
    public const string SampleData1Header3 = "City";
    public const string SampleData1Header4 = "State";
    public const string SampleData1Header5 = "Zip Code";

    public const string SampleData1 = """"
        # This is a comment
        "First Name", "Last Name", Address, City, State, "Zip Code"	
        John,Doe,120 jefferson st.,Riverside, NJ, 08075
        Jack,McGinnis,220 hobo Av.,Phila	, PA,09119
        "John ""Da Man""",Repici,120 Jefferson St.,Riverside, NJ,08075

        # This is a comment
        Stephen,Tyler,"7452 Terrace ""At the Plaza"" road",SomeTown,SD, 91234
        ,Blankman,,SomeTown, SD, 00298
        "Joan ""the bone"", Anne",Jet,"9th, at Terrace plc",Desert City,CO,00123
        """";

    public static readonly CsvSchema SampleData1Schema = new CsvSchemaBuilder()
        .AddString("First Name")
        .AddString("Last Name")
        .AddString("Address")
        .AddString("City")
        .AddString("State")
        .AddString("Zip Code")
        .Schema;

    public static readonly CsvSchema SampleTypedData1Schema = new CsvSchemaBuilder(CultureInfo.InvariantCulture)
        .AddBoolean(typeof(bool).FullName)
        .AddDateTime(typeof(DateTime).FullName, "yyyy-MM-dd")
        .AddSingle(typeof(float).FullName)
        .AddDouble(typeof(double).FullName)
        .AddDecimal(typeof(decimal).FullName)
        .AddSByte(typeof(sbyte).FullName)
        .AddInt16(typeof(short).FullName)
        .AddInt32(typeof(int).FullName)
        .AddInt64(typeof(long).FullName)
        .AddByte(typeof(byte).FullName)
        .AddUInt16(typeof(ushort).FullName)
        .AddUInt32(typeof(uint).FullName)
        .AddUInt64(typeof(ulong).FullName)
        .AddChar(typeof(char).FullName)
        .AddString(typeof(string).FullName)
        .AddGuid(typeof(Guid).FullName)
        .Add(typeof(System.DBNull).FullName, s => DBNull.Value, true)
        .Add(typeof(System.Byte[]).FullName, s => Convert.FromBase64String(s.ToString()), true)
        .Schema;

    public const string SampleTypedData1 = """
        System.Boolean,System.DateTime,System.Single,System.Double,System.Decimal,System.SByte,System.Int16,System.Int32,System.Int64,System.Byte,System.UInt16,System.UInt32,System.UInt64,System.Char,System.String,System.Guid,System.DBNull,System.Byte[]
        "true","2001-11-15","1","1.1","1.10","1","1","1","1","1","1","1","1","a","abc","{11111111-1111-1111-1111-111111111111}","","AQIDBAUGBwgJ"
        """;

    #endregion

    #region Sample data utility methods


    public static async Task CheckSampleData1(IDataReader csv, bool hasHeaders, bool nullIsEmpty)
    {
        await Assert.That(csv.FieldCount).IsEqualTo(CsvReaderSampleData.SampleData1FieldCount);

        if (hasHeaders)
        {
            await Assert.That(csv.GetOrdinal(SampleData1Header0)).IsEqualTo(0);
            await Assert.That(csv.GetOrdinal(SampleData1Header1)).IsEqualTo(1);
            await Assert.That(csv.GetOrdinal(SampleData1Header2)).IsEqualTo(2);
            await Assert.That(csv.GetOrdinal(SampleData1Header3)).IsEqualTo(3);
            await Assert.That(csv.GetOrdinal(SampleData1Header4)).IsEqualTo(4);
            await Assert.That(csv.GetOrdinal(SampleData1Header5)).IsEqualTo(5);
        }

        long recordCount = 0;
        while (csv.Read())
        {
            await CheckSampleData1(recordCount, csv, nullIsEmpty, hasHeaders);
            recordCount++;
        }

        if (hasHeaders)
            await Assert.That(recordCount).IsEqualTo(CsvReaderSampleData.SampleData1RecordCount);
        else
            await Assert.That(recordCount).IsEqualTo(CsvReaderSampleData.SampleData1RecordCount + 1);
    }

    public static async Task CheckSampleData1(long recordIndex, IDataReader csv, bool nullIsEmpty, bool hasHeaders)
    {
        string[] fields = new string[6];
        csv.GetValues(fields);

        await CheckSampleData1(hasHeaders, recordIndex, fields, 0, nullIsEmpty);
    }
    public static async Task CheckSampleData1(bool hasHeaders, long recordIndex, string[] fields, bool nullIsEmpty = false)
    {
        await CheckSampleData1(hasHeaders, recordIndex, fields, 0, nullIsEmpty);
    }

    public static async Task CheckSampleData1(bool hasHeaders, long recordIndex, string[] fields, int startIndex, bool nullIsEmpty = false)
    {
        await Assert.That(fields.Length - startIndex >= 6).IsTrue();

        long index = recordIndex;

        if (hasHeaders)
            index++;

        switch (index)
        {
            case 0:
                await Assert.That(fields[startIndex]).IsEqualTo(SampleData1Header0);
                await Assert.That(fields[startIndex + 1]).IsEqualTo(SampleData1Header1);
                await Assert.That(fields[startIndex + 2]).IsEqualTo(SampleData1Header2);
                await Assert.That(fields[startIndex + 3]).IsEqualTo(SampleData1Header3);
                await Assert.That(fields[startIndex + 4]).IsEqualTo(SampleData1Header4);
                await Assert.That(fields[startIndex + 5]).IsEqualTo(SampleData1Header5);
                break;

            case 1:
                await Assert.That(fields[startIndex]).IsEqualTo("John");
                await Assert.That(fields[startIndex + 1]).IsEqualTo("Doe");
                await Assert.That(fields[startIndex + 2]).IsEqualTo("120 jefferson st.");
                await Assert.That(fields[startIndex + 3]).IsEqualTo("Riverside");
                await Assert.That(fields[startIndex + 4]).IsEqualTo("NJ");
                await Assert.That(fields[startIndex + 5]).IsEqualTo("08075");
                break;

            case 2:
                await Assert.That(fields[startIndex]).IsEqualTo("Jack");
                await Assert.That(fields[startIndex + 1]).IsEqualTo("McGinnis");
                await Assert.That(fields[startIndex + 2]).IsEqualTo("220 hobo Av.");
                await Assert.That(fields[startIndex + 3]).IsEqualTo("Phila");
                await Assert.That(fields[startIndex + 4]).IsEqualTo("PA");
                await Assert.That(fields[startIndex + 5]).IsEqualTo("09119");
                break;

            case 3:
                await Assert.That(fields[startIndex]).IsEqualTo(@"John ""Da Man""");
                await Assert.That(fields[startIndex + 1]).IsEqualTo("Repici");
                await Assert.That(fields[startIndex + 2]).IsEqualTo("120 Jefferson St.");
                await Assert.That(fields[startIndex + 3]).IsEqualTo("Riverside");
                await Assert.That(fields[startIndex + 4]).IsEqualTo("NJ");
                await Assert.That(fields[startIndex + 5]).IsEqualTo("08075");
                break;

            case 4:
                await Assert.That(fields[startIndex]).IsEqualTo("Stephen");
                await Assert.That(fields[startIndex + 1]).IsEqualTo("Tyler");
                await Assert.That(fields[startIndex + 2]).IsEqualTo(@"7452 Terrace ""At the Plaza"" road");
                await Assert.That(fields[startIndex + 3]).IsEqualTo("SomeTown");
                await Assert.That(fields[startIndex + 4]).IsEqualTo("SD");
                await Assert.That(fields[startIndex + 5]).IsEqualTo("91234");
                break;

            case 5:
                if (nullIsEmpty) await Assert.That(fields[startIndex]).IsEqualTo(string.Empty);
                else await Assert.That(fields[startIndex]).IsNull();
                await Assert.That(fields[startIndex + 1]).IsEqualTo("Blankman");
                if (nullIsEmpty) await Assert.That(fields[startIndex + 2]).IsEqualTo(string.Empty);
                else await Assert.That(fields[startIndex + 2]).IsNull();
                await Assert.That(fields[startIndex + 3]).IsEqualTo("SomeTown");
                await Assert.That(fields[startIndex + 4]).IsEqualTo("SD");
                await Assert.That(fields[startIndex + 5]).IsEqualTo("00298");
                break;

            case 6:
                await Assert.That(fields[startIndex]).IsEqualTo(@"Joan ""the bone"", Anne");
                await Assert.That(fields[startIndex + 1]).IsEqualTo("Jet");
                await Assert.That(fields[startIndex + 2]).IsEqualTo("9th, at Terrace plc");
                await Assert.That(fields[startIndex + 3]).IsEqualTo("Desert City");
                await Assert.That(fields[startIndex + 4]).IsEqualTo("CO");
                await Assert.That(fields[startIndex + 5]).IsEqualTo("00123");
                break;

            default:
                throw new IndexOutOfRangeException(string.Format("Specified recordIndex is '{0}'. Possible range is [0, 5].", recordIndex));
        }
    }

    #endregion
}
