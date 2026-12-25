using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Net.Code.Csv.Impl;

namespace Net.Code.Csv.Tests.Unit.Csv;

/// <summary>
/// Plain records that are complete in the buffer are read from an index of the separators, others by the state machine.
/// A reader that gives one character at a time never has a complete record in the buffer, so it always takes the state
/// machine: both ways must give the same records, line numbers and errors.
/// </summary>
public class StructuralIndexTests
{
    private static readonly string[] Parts =
    [
        "a", "bc", " ", "  ", "\t", ",", ",", ",", ",", "\"", "\"", "\"\"", "\n", "\n", "\r\n", "\r", "#", "\\",
        "\"x y\"", "\"a,b\"", "\"l\nm\"", "\"q\"\"r\"", "\"\"\"\"", "a longer text of more than one vector",
    ];

    [Test]
    [Arguments("a,b\n1,2\n")]
    [Arguments("a,b\r\n1,2\r\n")]
    [Arguments("a,b\n1,2")]
    [Arguments("a,b\n\"1\",\"2\"\n")]
    [Arguments("a,b\n\"x \"\"y\"\" z\",\"\"\"\"\n")]
    [Arguments("a,b\n\"x\ny\r\nz\",2\n3,4\n")]
    [Arguments("a,b\n\"x\" ,2\n")]
    [Arguments("a,b\n \"x\",2\n")]
    [Arguments("a,b\n1, \"2\"\n")]
    [Arguments("a,b\n1,2\"3\"\n")]
    [Arguments("a,b\n1\r2,3\n")]
    [Arguments("a,b\n\"x\"y,2\n3,4\n")]
    [Arguments("a,b\n1\n2,3\n")]
    [Arguments("a,b\n1,2,3\n4,5\n")]
    [Arguments("a,b\n\n#c,d\n\"\"\n,\n1,2\n")]
    [Arguments("a,b\n\"never closed,2\n3,4\n")]
    public async Task Read_WholeBufferOrOneCharacterAtATime_GivesTheSame(string input)
    {
        foreach (var (layout, behaviour) in Options())
        {
            await Assert.That(Read(new StringReader(input), layout, behaviour))
                .IsEqualTo(Read(new OneCharacterReader(input), layout, behaviour));
        }
    }

    [Test]
    public async Task Read_RandomInput_GivesTheSame()
    {
        var random = new Random(4711);
        var options = Options().ToArray();
        for (var n = 0; n < 20000; n++)
        {
            var text = new StringBuilder();
            if (n % 200 == 0)
            {
                // Longer than the buffer, so records also cross its end.
                for (var i = 0; i < 900; i++)
                {
                    text.Append("\"ab\"\"c\",def , 12345,xyz\n");
                }
            }
            for (var i = random.Next(1, 40); i > 0; i--)
            {
                text.Append(Parts[random.Next(Parts.Length)]);
            }
            var input = text.ToString();
            var (layout, behaviour) = options[random.Next(options.Length)];

            var indexed = Read(new StringReader(input), layout, behaviour);
            var stateMachine = Read(new OneCharacterReader(input), layout, behaviour);
            if (indexed != stateMachine)
            {
                await Assert.That(indexed).IsEqualTo(stateMachine).Because($"input {n}, {layout}, {behaviour}: {input}");
            }
        }
    }

    private static IEnumerable<(CsvLayout, CsvBehaviour)> Options() =>
        from quote in new char?[] { '"', null }
        from comment in new char?[] { '#', null }
        from trimming in Enum.GetValues<ValueTrimmingOptions>()
        from missing in Enum.GetValues<MissingFieldAction>()
        from empty in Enum.GetValues<EmptyLineAction>()
        from quotes in Enum.GetValues<QuotesInsideQuotedFieldAction>()
        from invalid in Enum.GetValues<InvalidRowAction>()
        select (new CsvLayout(Quote: quote, Comment: comment),
            new CsvBehaviour(trimming, missing, empty, quotes) { InvalidRowAction = invalid });

    private static string Read(TextReader input, CsvLayout layout, CsvBehaviour behaviour)
    {
        var result = new StringBuilder();
        try
        {
            using var reader = new CsvDataReader(input, layout, behaviour, CultureInfo.InvariantCulture);
            do
            {
                while (reader.Read())
                {
                    result.Append(CultureInfo.InvariantCulture, $"line {reader.LineNumber}:");
                    foreach (var field in reader.CurrentLine.GetStrings())
                    {
                        result.Append('[').Append(field ?? "<null>").Append(']');
                    }
                    result.AppendLine();
                }
                result.AppendLine("end of result set");
            }
            while (reader.NextResult());
        }
        catch (MalformedCsvException e)
        {
            result.Append(CultureInfo.InvariantCulture, $"{e.GetType().Name} {e.LineNumber} {e.ColumnNumber} {e.FieldNumber} {e.Message} {e.RawData}");
        }
        return result.ToString();
    }

    private sealed class OneCharacterReader(string text) : TextReader
    {
        private int _position;

        public override int Peek() => _position < text.Length ? text[_position] : -1;

        public override int Read() => _position < text.Length ? text[_position++] : -1;

        public override int Read(char[] buffer, int index, int count) => Read(buffer.AsSpan(index, count));

        public override int Read(Span<char> buffer)
        {
            if (_position == text.Length || buffer.IsEmpty)
            {
                return 0;
            }
            buffer[0] = text[_position++];
            return 1;
        }
    }
}
