using System.Globalization;

namespace Net.Code.Csv.Playground;

/// <summary>What a cell holds once converted to its column's type.</summary>
internal enum CellState : byte
{
    /// <summary>The cell is empty.</summary>
    Empty,

    /// <summary>The text converts to the column's type.</summary>
    Value,

    /// <summary>The text does not convert to the column's type.</summary>
    DoesNotFit,
}

/// <summary>
/// The values of one column converted to its type, made the first time a sort or filter needs them. Each cell is
/// converted with the schema column's own converter (<see cref="CsvColumn.FromSpan"/>), so the playground and the
/// reader agree on what fits, including the culture, the format and the group separator check.
/// </summary>
internal abstract class TypedColumn
{
    /// <summary>The column's type.</summary>
    public abstract Type Type { get; }

    /// <summary>What a row's cell holds.</summary>
    public abstract CellState State(int row);

    /// <summary>The converted value of a row's cell, or null when it is empty or does not fit.</summary>
    public abstract object? Value(int row);

    /// <summary>Compares the values of two rows that both hold a value.</summary>
    public abstract int CompareValues(int x, int y);

    /// <summary>
    /// Reads a range bound typed by the user: first as written in the file (the column's converter), then in the
    /// invariant culture (<c>2.5</c>, <c>2024-01-31</c>).
    /// </summary>
    /// <returns>The bound, or null when the text is empty or not a value of the column's type.</returns>
    public abstract IComparable? ParseBound(string? text);

    /// <summary>
    /// Whether a row's value lies between the bounds, both included; a null bound is open. A date-only upper bound
    /// takes in the whole day.
    /// </summary>
    public abstract bool InRange(int row, IComparable? min, IComparable? max);

    /// <summary>Converts every cell of a column of the store.</summary>
    /// <param name="store">The raw text.</param>
    /// <param name="index">The column.</param>
    /// <param name="column">The schema column whose type and converter to use.</param>
    public static TypedColumn Create(ColumnStore store, int index, CsvColumn column)
    {
        var type = column.Type;
        return type == typeof(bool) ? Build<bool>(store, index, column)
            : type == typeof(int) ? Build<int>(store, index, column)
            : type == typeof(long) ? Build<long>(store, index, column)
            : type == typeof(decimal) ? Build<decimal>(store, index, column)
            : type == typeof(double) ? Build<double>(store, index, column)
            : type == typeof(float) ? Build<float>(store, index, column)
            : type == typeof(DateTime) ? Build<DateTime>(store, index, column)
            : type == typeof(DateTimeOffset) ? Build<DateTimeOffset>(store, index, column)
            : type == typeof(TimeSpan) ? Build<TimeSpan>(store, index, column)
            : type == typeof(Guid) ? Build<Guid>(store, index, column)
            : type == typeof(short) ? Build<short>(store, index, column)
            : type == typeof(byte) ? Build<byte>(store, index, column)
            : type == typeof(sbyte) ? Build<sbyte>(store, index, column)
            : type == typeof(ushort) ? Build<ushort>(store, index, column)
            : type == typeof(uint) ? Build<uint>(store, index, column)
            : type == typeof(ulong) ? Build<ulong>(store, index, column)
            : type == typeof(char) ? Build<char>(store, index, column)
            : Build<string>(store, index, column);
    }

    private static TypedColumn<T> Build<T>(ColumnStore store, int index, CsvColumn column)
        where T : IComparable<T>, IComparable
    {
        var values = new T[store.RowCount];
        var states = new CellState[store.RowCount];
        for (var row = 0; row < store.RowCount; row++)
        {
            var text = store.Cell(row, index);
            if (text.IsEmpty)
            {
                continue;
            }

            if (TryConvert(column, text, out var value) && value is T typed)
            {
                values[row] = typed;
                states[row] = CellState.Value;
            }
            else
            {
                states[row] = CellState.DoesNotFit;
            }
        }

        return new TypedColumn<T>(column, values, states);
    }

    /// <summary>Converts text with the schema column's converter.</summary>
    public static bool TryConvert(CsvColumn column, ReadOnlySpan<char> text, out object? value)
    {
        try
        {
            value = column.FromSpan(text);
            return value is not null;
        }
        catch (Exception e) when (e is FormatException or OverflowException or ArgumentException or InvalidCastException)
        {
            value = null;
            return false;
        }
    }
}

/// <summary>A column converted to <typeparamref name="T"/>.</summary>
internal sealed class TypedColumn<T>(CsvColumn column, T[] values, CellState[] states) : TypedColumn
    where T : IComparable<T>, IComparable
{
    public override Type Type => typeof(T);

    public override CellState State(int row) => states[row];

    public override object? Value(int row) => states[row] == CellState.Value ? values[row] : null;

    public override int CompareValues(int x, int y) => values[x].CompareTo(values[y]);

    public override IComparable? ParseBound(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        text = text.Trim();
        if (TryConvert(column, text, out var value) && value is T typed)
        {
            return typed;
        }

        try
        {
            return typeof(T) == typeof(DateTime) ? DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces)
                : typeof(T) == typeof(DateTimeOffset) ? DateTimeOffset.Parse(text, CultureInfo.InvariantCulture)
                : typeof(T) == typeof(TimeSpan) ? TimeSpan.Parse(text, CultureInfo.InvariantCulture)
                : typeof(T) == typeof(Guid) ? Guid.Parse(text)
                : (IComparable)Convert.ChangeType(text, typeof(T), CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is FormatException or OverflowException or InvalidCastException)
        {
            return null;
        }
    }

    public override bool InRange(int row, IComparable? min, IComparable? max)
    {
        if (states[row] != CellState.Value)
        {
            return false;
        }

        var value = values[row];
        if (min is T low && value.CompareTo(low) < 0)
        {
            return false;
        }

        if (max is DateTime day && day.TimeOfDay == TimeSpan.Zero && value is DateTime date)
        {
            return date < day.AddDays(1);
        }

        return max is not T high || value.CompareTo(high) <= 0;
    }
}
