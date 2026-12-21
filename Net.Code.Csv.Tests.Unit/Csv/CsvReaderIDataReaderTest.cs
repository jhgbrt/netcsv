//	LumenWorks.Framework.Tests.Unit.IO.CSV.CsvReaderIDataReaderTest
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
using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.IO.Csv;


public class CsvReaderIDataReaderTest
{
    #region IDataReader interface

    [Test]
    public async Task IsClosed_WhenCloseWasCalled_ReturnsTrue()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema
            );

        reader.Read();
        reader.Close();
        await Assert.That(reader.IsClosed).IsTrue();
    }

    [Test]
    public async Task GetSchemaTableWithHeadersTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);

        DataTable schema = reader.GetSchemaTable();

        await Assert.That(schema.Rows.Count).IsEqualTo(CsvReaderSampleData.SampleData1RecordCount);

        foreach (DataColumn column in schema.Columns)
        {
            await Assert.That(column.ReadOnly).IsTrue();
        }

        for (int index = 0; index < schema.Rows.Count; index++)
        {
            DataRow column = schema.Rows[index];

            await Assert.That(column["ColumnSize"]).IsEqualTo(int.MaxValue);
            await Assert.That(column["NumericPrecision"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["NumericScale"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["IsUnique"]).IsFalse();
            await Assert.That(column["IsKey"]).IsFalse();
            await Assert.That(column["BaseServerName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseCatalogName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseSchemaName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseTableName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["DataType"]).IsEqualTo(typeof(string));
            await Assert.That(column["AllowDBNull"]).IsTrue();
            await Assert.That(column["ProviderType"]).IsEqualTo(0);
            await Assert.That(column["IsAliased"]).IsFalse();
            await Assert.That(column["IsExpression"]).IsFalse();
            await Assert.That(column["IsAutoIncrement"]).IsFalse();
            await Assert.That(column["IsRowVersion"]).IsFalse();
            await Assert.That(column["IsHidden"]).IsFalse();
            await Assert.That(column["IsLong"]).IsFalse();
            await Assert.That(column["IsReadOnly"]).IsTrue();

            await Assert.That(column["ColumnOrdinal"]).IsEqualTo(index);

            await Assert.That(column["ColumnName"]).IsEqualTo(CsvReaderSampleData.SampleData1Headers[index]);
            await Assert.That(column["BaseColumnName"]).IsEqualTo(DBNull.Value);
        }
    }
    [Test]
    public async Task GetSchemaTable_WithSchema_RetrievesCorrectlyTypedValues()
    {
        using IDataReader csv = ReadCsv.FromString(CsvReaderSampleData.SampleTypedData1,
            hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        csv.Read();
        await Assert.That(csv["System.Boolean"]).IsTrue();
        await Assert.That(csv["System.DateTime"]).IsEqualTo(new DateTime(2001, 11, 15));
        // xUnit's Assert.Equivalent compared the values loosely; the column types make each value's type exact.
        await Assert.That(csv["System.Single"]).IsEqualTo(1f);
        await Assert.That(csv["System.Double"]).IsEqualTo(1.1d);
        await Assert.That(csv["System.Decimal"]).IsEqualTo(1.10m);
        await Assert.That(csv["System.Int16"]).IsEqualTo((short)1);
        await Assert.That(csv["System.Int32"]).IsEqualTo(1);
        await Assert.That(csv["System.Int64"]).IsEqualTo(1L);
        await Assert.That(csv["System.UInt16"]).IsEqualTo((ushort)1);
        await Assert.That(csv["System.UInt32"]).IsEqualTo(1u);
        await Assert.That(csv["System.UInt64"]).IsEqualTo(1UL);
        await Assert.That(csv["System.Byte"]).IsEqualTo((byte)1);
        await Assert.That(csv["System.SByte"]).IsEqualTo((sbyte)1);
        await Assert.That(csv["System.Char"]).IsEqualTo('a');
        await Assert.That(csv["System.String"]).IsEqualTo("abc");
        await Assert.That(csv["System.Guid"]).IsEqualTo(Guid.Parse("{11111111-1111-1111-1111-111111111111}"));
        await Assert.That(csv["System.DBNull"]).IsNull();

    }
    [Test]
    public async Task GetSchemaTable_WithSchema_SetsType()
    {
        using IDataReader csv = ReadCsv.FromString(CsvReaderSampleData.SampleTypedData1,
            hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        IDataReader reader = csv;
        DataTable schema = reader.GetSchemaTable();
        foreach (DataColumn column in schema.Columns)
        {
            await Assert.That(column.ReadOnly).IsTrue();
        }

        for (int index = 0; index < schema.Rows.Count; index++)
        {
            DataRow column = schema.Rows[index];
            var schemaColumn = CsvReaderSampleData.SampleTypedData1Schema[index];

            await Assert.That(column["ColumnName"]).IsEqualTo(schemaColumn.Name);
            await Assert.That(column["ColumnSize"]).IsEqualTo(int.MaxValue);
            await Assert.That(column["NumericPrecision"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["NumericScale"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["IsUnique"]).IsFalse();
            await Assert.That(column["IsKey"]).IsFalse();
            await Assert.That(column["BaseServerName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseCatalogName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseSchemaName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseTableName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["DataType"]).IsEqualTo(schemaColumn.Type);
            await Assert.That(column["AllowDBNull"]).IsEqualTo(schemaColumn.AllowNull);
            await Assert.That(column["ProviderType"]).IsEqualTo(0);
            await Assert.That(column["IsAliased"]).IsFalse();
            await Assert.That(column["IsExpression"]).IsFalse();
            await Assert.That(column["IsAutoIncrement"]).IsFalse();
            await Assert.That(column["IsRowVersion"]).IsFalse();
            await Assert.That(column["IsHidden"]).IsFalse();
            await Assert.That(column["IsLong"]).IsFalse();
            await Assert.That(column["IsReadOnly"]).IsTrue();

            await Assert.That(column["ColumnOrdinal"]).IsEqualTo(index);

        }

    }

    [Test]
    public async Task GetSchemaTableWithoutHeadersTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: false);
        DataTable schema = reader.GetSchemaTable();

        await Assert.That(schema.Rows.Count).IsEqualTo(CsvReaderSampleData.SampleData1RecordCount);

        foreach (DataColumn column in schema.Columns)
        {
            await Assert.That(column.ReadOnly).IsTrue();
        }

        for (int index = 0; index < schema.Rows.Count; index++)
        {
            DataRow column = schema.Rows[index];

            await Assert.That(column["ColumnSize"]).IsEqualTo(int.MaxValue);
            await Assert.That(column["NumericPrecision"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["NumericScale"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["IsUnique"]).IsFalse();
            await Assert.That(column["IsKey"]).IsFalse();
            await Assert.That(column["BaseServerName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseCatalogName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseSchemaName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["BaseTableName"]).IsEqualTo(DBNull.Value);
            await Assert.That(column["DataType"]).IsEqualTo(typeof(string));
            await Assert.That(column["AllowDBNull"]).IsTrue();
            await Assert.That(column["ProviderType"]).IsEqualTo(0);
            await Assert.That(column["IsAliased"]).IsFalse();
            await Assert.That(column["IsExpression"]).IsFalse();
            await Assert.That(column["IsAutoIncrement"]).IsFalse();
            await Assert.That(column["IsRowVersion"]).IsFalse();
            await Assert.That(column["IsHidden"]).IsFalse();
            await Assert.That(column["IsLong"]).IsFalse();
            await Assert.That(column["IsReadOnly"]).IsTrue();

            await Assert.That(column["ColumnOrdinal"]).IsEqualTo(index);

            await Assert.That(column["ColumnName"]).IsEqualTo("Column" + index.ToString(CultureInfo.InvariantCulture));
            await Assert.That(column["BaseColumnName"]).IsEqualTo(DBNull.Value);
        }
    }

    [Test]
    public async Task NextResult_ReturnsFalse()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        reader.Read();
        await Assert.That(reader.NextResult()).IsFalse();
    }

    [Test]
    public async Task NextResult_WhenClosed_ReturnsFalse()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        reader.Read();
        reader.Close();
        await Assert.That(reader.NextResult()).IsFalse();
    }

    [Test]
    public async Task Read_RecordsAvailable_ReturnsTrue()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        for (int i = 0; i < CsvReaderSampleData.SampleData1RecordCount; i++)
            await Assert.That(reader.Read()).IsTrue();
    }
    [Test]
    public async Task Read_NoMoreRecords_ReturnsFalse()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        for (int i = 0; i < CsvReaderSampleData.SampleData1RecordCount; i++)
            reader.Read();

        await Assert.That(reader.Read()).IsFalse();
    }

    [Test]
    public async Task Read_WhenClosed_ReturnsFalse()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        reader.Read();
        reader.Close();
        await Assert.That(reader.Read()).IsFalse();
    }

    [Test]
    public async Task Depth_IsAlwaysZero()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        await Assert.That(reader.Depth).IsEqualTo(0);
        reader.Read();
        await Assert.That(reader.Depth).IsEqualTo(0);
    }

    [Test]
    public async Task Depth_WhenClosed_ReturnsZero()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        reader.Read();
        reader.Close();
        await Assert.That(reader.Depth).IsEqualTo(0);
    }

    [Test]
    public async Task Closed_WhenClosed_IsTrue()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        await Assert.That(reader.IsClosed).IsFalse();

        reader.Read();
        await Assert.That(reader.IsClosed).IsFalse();

        reader.Close();
        await Assert.That(reader.IsClosed).IsTrue();
    }

    [Test]
    public async Task RecordsAffected_IsAlwaysMinusOne()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true);
        await Assert.That(reader.RecordsAffected).IsEqualTo(-1);

        reader.Read();
        await Assert.That(reader.RecordsAffected).IsEqualTo(-1);

        reader.Close();
        await Assert.That(reader.RecordsAffected).IsEqualTo(-1);
    }

    #endregion

    #region IDataRecord interface

    [Test]
    public async Task GetBoolean_WhenCalled_ReturnsBoolean()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Boolean value = true;
        while (reader.Read())
        {
            await Assert.That(reader.GetBoolean(reader.GetOrdinal(typeof(Boolean).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetByte_WhenCalled_ReturnsByte()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Byte value = 1;
        while (reader.Read())
        {
            await Assert.That(reader.GetByte(reader.GetOrdinal(typeof(Byte).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetBytesTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Console.WriteLine(Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
        var expected = Convert.FromBase64String("AQIDBAUGBwgJ");
        while (reader.Read())
        {
            Byte[] buffer = new Byte[16];

            long count = reader.GetBytes(reader.GetOrdinal(typeof(System.Byte[]).FullName), 0, buffer, 0, buffer.Length);
            await Assert.That(count).IsEqualTo(expected.Length);
            await Assert.That(buffer.Take((int)count)).IsEquivalentTo(expected.Take((int)count), CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task GetChar_WhenCalled_ReturnsChar()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Char value = 'a';
        while (reader.Read())
        {
            await Assert.That(reader.GetChar(reader.GetOrdinal(typeof(Char).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetCharsTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Char[] value = "abc".ToCharArray();
        while (reader.Read())
        {
            Char[] csvValue = new Char[value.Length];

            long count = reader.GetChars(reader.GetOrdinal(typeof(String).FullName), 0, csvValue, 0, value.Length);

            await Assert.That(count).IsEqualTo(value.Length);
            await Assert.That(csvValue.Length).IsEqualTo(value.Length);

            for (int i = 0; i < value.Length; i++)
                await Assert.That(csvValue[i]).IsEqualTo(value[i]);
        }
    }

    [Test]
    public async Task GetDataTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        while (reader.Read())
        {
            await Assert.That(reader.GetData(0)).IsEqualTo(reader);

            for (int i = 1; i < reader.FieldCount; i++)
                await Assert.That(reader.GetData(i)).IsNull();
        }
    }

    [Test]
    public async Task GetDataTypeNameTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        while (reader.Read())
        {
            for (int i = 0; i < reader.FieldCount; i++)
                await Assert.That(reader.GetDataTypeName(i)).IsEqualTo(CsvReaderSampleData.SampleTypedData1Schema[i].Type.FullName);
        }
    }

    [Test]
    public async Task GetDateTimeTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        DateTime value = new(2001, 11, 15);
        while (reader.Read())
        {
            await Assert.That(reader.GetDateTime(reader.GetOrdinal(typeof(DateTime).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetDecimalTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Decimal value = 1.10m;
        while (reader.Read())
        {
            await Assert.That(reader.GetDecimal(reader.GetOrdinal(typeof(Decimal).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetDoubleTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Double value = 1.1d;
        while (reader.Read())
        {
            await Assert.That(reader.GetDouble(reader.GetOrdinal(typeof(Double).FullName))).IsEqualTo(value);
        }
    }
    [Test]
    public async Task GetFloatTest1()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Single value = 1f;
        while (reader.Read())
        {
            await Assert.That(reader.GetFloat(reader.GetOrdinal(typeof(Single).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetFieldTypeTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);

        while (reader.Read())
        {
            for (int i = 0; i < reader.FieldCount; i++)
                await Assert.That(reader.GetFieldType(i)).IsEqualTo(CsvReaderSampleData.SampleTypedData1Schema[i].Type);
        }
    }

    [Test]
    public async Task GetFloatTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        Single value = 1;
        while (reader.Read())
        {
            await Assert.That(reader.GetFloat(reader.GetOrdinal(typeof(Single).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetGuidTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);

        var value = new Guid("{11111111-1111-1111-1111-111111111111}");
        while (reader.Read())
        {
            await Assert.That(reader.GetGuid(reader.GetOrdinal(typeof(Guid).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetInt16Test()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);

        Int16 value = 1;
        while (reader.Read())
        {
            await Assert.That(reader.GetInt16(reader.GetOrdinal(typeof(Int16).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetInt32Test()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);

        Int32 value = 1;
        while (reader.Read())
        {
            await Assert.That(reader.GetInt32(reader.GetOrdinal(typeof(Int32).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetInt64Test()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);

        Int64 value = 1;
        while (reader.Read())
        {
            await Assert.That(reader.GetInt64(reader.GetOrdinal(typeof(Int64).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetNameTest_WithSchema()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, schema: CsvReaderSampleData.SampleData1Schema);

        while (reader.Read())
        {
            await Assert.That(reader.GetName(0)).IsEqualTo(CsvReaderSampleData.SampleData1Header0);
            await Assert.That(reader.GetName(1)).IsEqualTo(CsvReaderSampleData.SampleData1Header1);
            await Assert.That(reader.GetName(2)).IsEqualTo(CsvReaderSampleData.SampleData1Header2);
            await Assert.That(reader.GetName(3)).IsEqualTo(CsvReaderSampleData.SampleData1Header3);
            await Assert.That(reader.GetName(4)).IsEqualTo(CsvReaderSampleData.SampleData1Header4);
            await Assert.That(reader.GetName(5)).IsEqualTo(CsvReaderSampleData.SampleData1Header5);
        }
    }

    [Test]
    public async Task GetOrdinalTest_WithSchema()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, schema: CsvReaderSampleData.SampleData1Schema);

        while (reader.Read())
        {
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header0)).IsEqualTo(0);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header1)).IsEqualTo(1);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header2)).IsEqualTo(2);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header3)).IsEqualTo(3);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header4)).IsEqualTo(4);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header5)).IsEqualTo(5);
        }
    }


    [Test]
    public async Task GetNameTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);

        while (reader.Read())
        {
            await Assert.That(reader.GetName(0)).IsEqualTo(CsvReaderSampleData.SampleData1Header0);
            await Assert.That(reader.GetName(1)).IsEqualTo(CsvReaderSampleData.SampleData1Header1);
            await Assert.That(reader.GetName(2)).IsEqualTo(CsvReaderSampleData.SampleData1Header2);
            await Assert.That(reader.GetName(3)).IsEqualTo(CsvReaderSampleData.SampleData1Header3);
            await Assert.That(reader.GetName(4)).IsEqualTo(CsvReaderSampleData.SampleData1Header4);
            await Assert.That(reader.GetName(5)).IsEqualTo(CsvReaderSampleData.SampleData1Header5);
        }
    }

    [Test]
    public async Task GetOrdinalTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);

        while (reader.Read())
        {
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header0)).IsEqualTo(0);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header1)).IsEqualTo(1);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header2)).IsEqualTo(2);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header3)).IsEqualTo(3);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header4)).IsEqualTo(4);
            await Assert.That(reader.GetOrdinal(CsvReaderSampleData.SampleData1Header5)).IsEqualTo(5);
        }
    }

    [Test]
    public async Task GetStringTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);

        String value = "abc";
        while (reader.Read())
        {
            await Assert.That(reader.GetString(reader.GetOrdinal(typeof(String).FullName))).IsEqualTo(value);
        }
    }

    [Test]
    public async Task GetValueTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, schema: CsvReaderSampleData.SampleData1Schema, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        string[] values = new string[CsvReaderSampleData.SampleData1RecordCount];

        var currentRecordIndex = 0;
        while (reader.Read())
        {
            for (int i = 0; i < reader.FieldCount; i++)
            {
                object value = reader.GetValue(i);
                values[i] = value?.ToString();
            }

            await CsvReaderSampleData.CheckSampleData1(true, currentRecordIndex, values);
            currentRecordIndex++;
        }
    }

    [Test]
    public async Task GetValuesTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, schema: CsvReaderSampleData.SampleData1Schema, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);

        object[] objValues = new object[CsvReaderSampleData.SampleData1RecordCount];
        string[] values = new string[CsvReaderSampleData.SampleData1RecordCount];

        int currentRecordIndex = 0;
        while (reader.Read())
        {
            await Assert.That(reader.GetValues(objValues)).IsEqualTo(CsvReaderSampleData.SampleData1RecordCount);

            for (int i = 0; i < reader.FieldCount; i++)
            {
                values[i] = objValues[i]?.ToString();
            }

            await CsvReaderSampleData.CheckSampleData1(true, currentRecordIndex, values);
            currentRecordIndex++;
        }
    }

    [Test]
    public async Task IsDBNullTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleTypedData1, hasHeaders: true, schema: CsvReaderSampleData.SampleTypedData1Schema);
        while (reader.Read())
        {
            await Assert.That(reader.IsDBNull(reader.GetOrdinal(typeof(DBNull).FullName))).IsTrue();
            await Assert.That(reader[reader.GetOrdinal(typeof(DBNull).FullName)]).IsNull();
        }
    }

    [Test]
    public async Task FieldCountTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, schema: CsvReaderSampleData.SampleData1Schema);
        await Assert.That(reader.FieldCount).IsEqualTo(CsvReaderSampleData.SampleData1RecordCount);
    }

    [Test]
    public async Task IndexerByFieldNameTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        string[] values = new string[CsvReaderSampleData.SampleData1RecordCount];
        int currentIndex = 0;
        while (reader.Read())
        {
            values[0] = (string)reader[CsvReaderSampleData.SampleData1Header0];
            values[1] = (string)reader[CsvReaderSampleData.SampleData1Header1];
            values[2] = (string)reader[CsvReaderSampleData.SampleData1Header2];
            values[3] = (string)reader[CsvReaderSampleData.SampleData1Header3];
            values[4] = (string)reader[CsvReaderSampleData.SampleData1Header4];
            values[5] = (string)reader[CsvReaderSampleData.SampleData1Header5];

            await CsvReaderSampleData.CheckSampleData1(true, currentIndex, values, true);
            currentIndex++;
        }
    }

    [Test]
    public async Task IndexerByFieldIndexTest()
    {
        using var reader = ReadCsv.FromString(
            CsvReaderSampleData.SampleData1, hasHeaders: true, schema: CsvReaderSampleData.SampleData1Schema, trimmingOptions: ValueTrimmingOptions.UnquotedOnly);
        string[] values = new string[CsvReaderSampleData.SampleData1RecordCount];
        int currentRecordIndex = 0;
        while (reader.Read())
        {
            for (int i = 0; i < reader.FieldCount; i++)
                values[i] = (string)reader[i];

            await CsvReaderSampleData.CheckSampleData1(true, currentRecordIndex, values);
            currentRecordIndex++;
        }
    }

    #endregion
}
