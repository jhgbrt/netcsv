namespace Net.Code.Csv.Impl;

internal static class TypedRowEnumerable
{
    internal static IEnumerable<T> FromReader<T>(TextReader reader, CsvLayout layout, CsvBehaviour behaviour, CsvSchema schema, CultureInfo cultureInfo, CsvReadReport report = null)
    {
        if (reader is null)
        {
            throw new ArgumentNullException(nameof(reader));
        }

        schema ??= Schema.From<T>();
        var converter = new Converter(cultureInfo ?? CultureInfo.InvariantCulture);
        return EnumerateParser<T>(reader, layout, behaviour, schema, converter, report);
    }

    internal static IEnumerable<T> FromDataReader<T>(CsvDataReader reader)
    {
        if (reader is null)
        {
            throw new ArgumentNullException(nameof(reader));
        }

        var schema = reader.Schema ?? Schema.From<T>();
        var useSchemaConverters = reader.Schema is not null;
        var converter = useSchemaConverters ? null : reader.Converter;
        var activator = TypedLineActivator<T>.Get(schema, reader.Header, converter, useSchemaConverters);

        // The row is counted in the reader's report only once it converted (RecordRow), or rejected (RejectRow).
        while (reader.ReadRow(record: false))
        {
            var line = reader.CurrentLine;
            T item;
            try
            {
                item = activator.Read(line);
            }
            catch (FormatException e) when (e is not CsvConversionException)
            {
                var error = activator.Diagnose(line, reader.LineNumber, reader.Delimiter, e);
                if (error is null)
                {
                    throw;
                }
                if (!reader.SkipsInvalidRows)
                {
                    throw error;
                }
                reader.RejectRow(error);
                continue;
            }
            reader.RecordRow();
            yield return item;
        }
    }

    private static IEnumerable<T> EnumerateParser<T>(
        TextReader reader,
        CsvLayout layout,
        CsvBehaviour behaviour,
        CsvSchema schema,
        Converter converter,
        CsvReadReport report)
    {
        var skip = behaviour.InvalidRowAction == InvalidRowAction.Skip;
        using var parser = new CsvParser(reader, new BufferedCharReader(reader), layout, behaviour,
            report is null ? null : (error, column) => report.Reject(error, column, 0));
        var activator = TypedLineActivator<T>.Get(schema, parser.Header, converter, useSchemaConverters: false);
        // Null without a report: then the loop below only tests it for null.
        var statistics = report is null ? null : new TypedRowStatistics<T>(report, activator.Mappings);

        foreach (var line in parser)
        {
            if (behaviour.EmptyLineAction == EmptyLineAction.NextResult && line.IsEmpty)
            {
                line.ReturnToPool();
                // Typed reading reads one result set: its end is the end of the read.
                report?.Complete();
                yield break;
            }

            T item;
            try
            {
                item = activator.Read(line);
            }
            catch (FormatException e) when (e is not CsvConversionException)
            {
                var error = activator.Diagnose(line, parser.LineNumber, layout.Delimiter, e);
                if (error is null)
                {
                    throw;
                }
                if (!skip)
                {
                    throw error;
                }
                report?.Reject(error);
                continue;
            }
            statistics?.Record(line, item);
            yield return item;
        }

        report?.Complete();
    }
}
