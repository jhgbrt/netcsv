using System.Linq.Expressions;

namespace Net.Code.Csv.Impl;

/// <summary>
/// Records the rows of typed reading in a <see cref="CsvReadReport"/>. Created only when there is a report.
/// Empty or non-empty comes from the field's text (an empty <c>int</c> field reads as 0); minimum, maximum and length
/// come from the property values of the object built from the row, read through getters compiled once per read.
/// </summary>
internal sealed class TypedRowStatistics<T>
{
    private readonly CsvReadReport _report;
    private readonly CsvColumnStatistics[] _columns;
    private readonly int[] _ordinals;
    private readonly Func<T, object>[] _getters;

    public TypedRowStatistics(CsvReadReport report, TypedLineActivator<T>.PropertyMapping[] mappings)
    {
        _report = report;
        _columns = report.BeginResultSet(mappings.Select(m => (m.Column.Name ?? m.Property.Name, m.Property.PropertyType)).ToArray());
        _ordinals = mappings.Select(m => m.SourceOrdinal).ToArray();
        _getters = mappings.Select(m => Getter(m.Property)).ToArray();
    }

    public void Record(CsvLineSlice line, T item)
    {
        _report.AddRow();
        for (var i = 0; i < _columns.Length; i++)
        {
            var ordinal = _ordinals[i];
            var empty = ordinal >= line.Length;
            if (!empty)
            {
                var field = line.GetField(ordinal);
                empty = field.IsNull || field.Length == 0;
            }

            if (empty)
            {
                _columns[i].AddEmpty();
            }
            else
            {
                _columns[i].AddValue(_getters[i](item));
            }
        }
    }

    private static Func<T, object> Getter(System.Reflection.PropertyInfo property)
    {
        var item = Expression.Parameter(typeof(T), "item");
        var body = Expression.Convert(Expression.Property(item, property), typeof(object));
        return Expression.Lambda<Func<T, object>>(body, item).Compile();
    }
}
