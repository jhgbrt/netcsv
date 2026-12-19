namespace Net.Code.Csv.Playground;

/// <summary>The kinds of column filter.</summary>
internal enum FilterKind
{
    /// <summary>No filter.</summary>
    None,

    /// <summary>The text contains <see cref="ColumnFilter.Text"/>, ignoring case.</summary>
    Contains,

    /// <summary>The text equals <see cref="ColumnFilter.Text"/>, ignoring case.</summary>
    Equals,

    /// <summary>The value lies between <see cref="ColumnFilter.Min"/> and <see cref="ColumnFilter.Max"/>.</summary>
    Range,

    /// <summary>The value is true.</summary>
    True,

    /// <summary>The value is false.</summary>
    False,

    /// <summary>The cell is empty.</summary>
    Empty,

    /// <summary>The cell is not empty and does not convert to the column's type.</summary>
    DoesNotFit,
}

/// <summary>A filter on one column, as the user set it: the bounds are kept as typed.</summary>
internal sealed record ColumnFilter(FilterKind Kind, string? Text = null, string? Min = null, string? Max = null)
{
    /// <summary>No filter.</summary>
    public static ColumnFilter None { get; } = new(FilterKind.None);

    /// <summary>Whether the filter leaves rows out at all.</summary>
    public bool IsActive => Kind switch
    {
        FilterKind.None => false,
        FilterKind.Contains or FilterKind.Equals => !string.IsNullOrEmpty(Text),
        FilterKind.Range => !string.IsNullOrWhiteSpace(Min) || !string.IsNullOrWhiteSpace(Max),
        _ => true,
    };

    /// <summary>The filter kinds that suit a column of this type, in the order of the menu.</summary>
    public static IReadOnlyList<FilterKind> KindsFor(Type type)
    {
        if (type == typeof(string))
        {
            return [FilterKind.None, FilterKind.Contains, FilterKind.Equals, FilterKind.Empty];
        }

        if (type == typeof(bool))
        {
            return [FilterKind.None, FilterKind.True, FilterKind.False, FilterKind.Empty, FilterKind.DoesNotFit];
        }

        return type == typeof(Guid) || type == typeof(char)
            ? [FilterKind.None, FilterKind.Contains, FilterKind.Equals, FilterKind.Empty, FilterKind.DoesNotFit]
            : [FilterKind.None, FilterKind.Range, FilterKind.Contains, FilterKind.Equals, FilterKind.Empty, FilterKind.DoesNotFit];
    }

    /// <summary>The menu text of a filter kind.</summary>
    public static string Label(FilterKind kind) => kind switch
    {
        FilterKind.None => "All",
        FilterKind.Contains => "Contains",
        FilterKind.Equals => "Equals",
        FilterKind.Range => "Between",
        FilterKind.True => "True",
        FilterKind.False => "False",
        FilterKind.Empty => "Empty",
        FilterKind.DoesNotFit => "Does not fit the type",
        _ => kind.ToString(),
    };
}

/// <summary>The column to sort by and the direction.</summary>
internal sealed record SortOrder(int Column, bool Descending = false);
