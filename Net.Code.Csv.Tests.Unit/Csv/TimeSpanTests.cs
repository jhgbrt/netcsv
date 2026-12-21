using System.Threading.Tasks;

namespace Net.Code.Csv.Tests.Unit.Csv;

public class TimeSpanTests
{
    [Test]
    public async Task FromString_WithTimeSpanProperty_ParsesValue()
    {
        const string csv =
            """
            Duration;Optional
            01:02:03;
            """;

        var item = ReadCsv
            .FromString<TimeSpanRecord>(csv, delimiter: ';', hasHeaders: true)
            .Single();

        await Assert.That(item.Duration).IsEqualTo(new TimeSpan(1, 2, 3));
        await Assert.That(item.Optional).IsNull();
    }

    [Test]
    public async Task FromString_WithFormattedTimeSpan_UsesFormat()
    {
        const string csv =
            """
            Duration
            02hrs30m
            """;

        var item = ReadCsv
            .FromString<TimeSpanFormatRecord>(csv, delimiter: ';', hasHeaders: true)
            .Single();

        await Assert.That(item.Duration).IsEqualTo(TimeSpan.FromMinutes(150));
    }

    [Test]
    public async Task SchemaBuilder_AddTimeSpan_ParsesValue()
    {
        const string csv =
            """
            Duration
            02hrs30m
            """;

        var schema = new CsvSchemaBuilder()
            .AddTimeSpan("Duration", "hh'hrs'mm'm'")
            .Schema;

        using var reader = ReadCsv.FromString(csv, hasHeaders: true, schema: schema);
        await Assert.That(reader.Read()).IsTrue();
        await Assert.That(reader[0]).IsEqualTo(TimeSpan.FromMinutes(150));
    }

    [Test]
    public async Task WriteCsv_UsesTimeSpanFormat()
    {
        var result = WriteCsv.ToString(
            new[] { new TimeSpanWriteItem { Duration = TimeSpan.FromMinutes(150) } },
            delimiter: ';',
            hasHeaders: true);

        await Assert.That(result).IsEqualTo($"Duration{Environment.NewLine}02hrs30m{Environment.NewLine}");
    }

    private record TimeSpanRecord(TimeSpan Duration, TimeSpan? Optional);

    public record TimeSpanFormatRecord([CsvFormat("hh'hrs'mm'm'")] TimeSpan Duration);

    private sealed class TimeSpanWriteItem
    {
        [CsvFormat("hh'hrs'mm'm'")]
        public TimeSpan Duration { get; set; }
    }
}
