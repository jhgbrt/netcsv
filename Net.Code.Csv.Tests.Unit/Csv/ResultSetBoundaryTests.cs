using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// With <see cref="EmptyLineAction.NextResult"/>, an empty line separates result sets. A line break at the end of the
/// input, or more than one empty line between sets, must not add an empty result set.
/// </summary>
public class ResultSetBoundaryTests
{
    [Test]
    [Arguments("A\n1\n\nB\n2", "A=1|B=2")]
    [Arguments("A\n1\n\nB\n2\n", "A=1|B=2")]
    [Arguments("A\n1\n\nB\n2\n\n", "A=1|B=2")]
    [Arguments("A\n1", "A=1")]
    [Arguments("A\n1\n", "A=1")]
    [Arguments("A\n1\n\n\nB\n2\n", "A=1|B=2")]
    [Arguments("A\n1\n\nB\n2\n\nC\n3\n", "A=1|B=2|C=3")]
    [Arguments("A\r\n1\r\n\r\nB\r\n2\r\n", "A=1|B=2")]
    [Arguments("", "")]
    public async Task NextResult_WithHeaders_ReturnsEachResultSetOnce(string input, string expected)
    {
        using var reader = ReadCsv.FromString(input, hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult);
        var sets = new List<string>();
        do
        {
            var rows = new List<string>();
            while (reader.Read())
            {
                rows.Add($"{reader.GetName(0)}={reader.GetString(0)}");
            }
            sets.Add(string.Join(",", rows));
        }
        while (reader.NextResult());

        await Assert.That(string.Join("|", sets)).IsEqualTo(expected);
    }

    [Test]
    public async Task NextResult_AfterTheLastResultSet_ReturnsFalse()
    {
        using var reader = ReadCsv.FromString("A\n1\n", hasHeaders: true, emptyLineAction: EmptyLineAction.NextResult);
        while (reader.Read()) { }

        await Assert.That(reader.NextResult()).IsFalse();
        await Assert.That(reader.Read()).IsFalse();
    }
}
