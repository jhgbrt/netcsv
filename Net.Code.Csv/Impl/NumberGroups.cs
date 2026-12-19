using System.Runtime.CompilerServices;

namespace Net.Code.Csv.Impl;

/// <summary>
/// Checks where group separators sit in a number. <see cref="NumberStyles.AllowThousands"/> skips a group separator
/// anywhere in the integer part, so with the invariant culture <c>12,5</c> parses as 125. This check accepts a group
/// separator only between groups of digits of the culture's <see cref="NumberFormatInfo.NumberGroupSizes"/>, after a
/// first group that does not start with 0. It does not allocate; everything else about the number is left to Parse.
/// </summary>
internal static class NumberGroups
{
    private const char NoBreakSpace = '\u00A0';
    private const char NarrowNoBreakSpace = '\u202F';

    /// <summary>
    /// Throws <see cref="FormatException"/> when <paramref name="value"/> contains a group separator that is not
    /// between groups of digits. A value without a group separator costs one search for the separator.
    /// </summary>
    /// <param name="value">The text to convert.</param>
    /// <param name="format">The number format of the culture.</param>
    /// <param name="groupSizes">The culture's <see cref="NumberFormatInfo.NumberGroupSizes"/>, read once by the caller:
    /// the property returns a new copy on every call.</param>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Check(ReadOnlySpan<char> value, NumberFormatInfo format, int[] groupSizes)
    {
        var separator = format.NumberGroupSeparator;
        if (separator.Length == 1)
        {
            var c = separator[0];
            if (IsSpaceLike(c))
            {
                // .NET also accepts a space for a no-break-space group separator.
                if (value.IndexOfAny(' ', NoBreakSpace, NarrowNoBreakSpace) < 0) return;
            }
            else if (value.IndexOf(c) < 0)
            {
                return;
            }
        }
        else if (separator.Length == 0 || value.IndexOf(separator.AsSpan()) < 0)
        {
            return;
        }

        if (!IsValid(value, format, groupSizes))
        {
            ThrowMisplaced(format);
        }
    }

    /// <summary>
    /// True when every group separator in the integer part of <paramref name="value"/> sits between groups of digits.
    /// The integer part starts at the first digit (unless the decimal separator comes first) and ends at the first
    /// character that is neither a digit nor a group separator followed by a digit.
    /// </summary>
    internal static bool IsValid(ReadOnlySpan<char> value, NumberFormatInfo format, int[] sizes)
    {
        var separator = format.NumberGroupSeparator.AsSpan();
        var decimalSeparator = format.NumberDecimalSeparator.AsSpan();
        if (separator.Length == 0)
        {
            return true;
        }

        var start = 0;
        while (start < value.Length && !IsDigit(value[start]))
        {
            start++;
        }
        if (start == value.Length || (decimalSeparator.Length > 0 && value.Slice(0, start).IndexOf(decimalSeparator) >= 0))
        {
            // No integer part: a group separator elsewhere makes Parse fail on its own.
            return true;
        }

        // First pass: the end of the integer part and the number of separators in it.
        var end = start;
        var separators = 0;
        while (end < value.Length)
        {
            if (IsDigit(value[end]))
            {
                end++;
                continue;
            }
            if (decimalSeparator.Length > 0 && value.Slice(end).StartsWith(decimalSeparator))
            {
                break;
            }
            var length = SeparatorLength(value, end, separator);
            if (length == 0)
            {
                break;
            }
            if (end + length < value.Length && IsDigit(value[end + length]))
            {
                separators++;
                end += length;
                continue;
            }
            if (length == 1 && value[end] == ' ')
            {
                // A space after the digits is trailing white space, not a group separator.
                break;
            }
            // A separator at the end of the digits, or followed by another separator.
            return false;
        }

        if (separators == 0)
        {
            return true;
        }
        if (value[start] == '0')
        {
            // 0,125 is a decimal comma, not 125.
            return false;
        }

        // Second pass: the size of each group, counting positions from the right as NumberGroupSizes does.
        var position = separators;
        var digits = 0;
        var i = start;
        while (i < end)
        {
            if (IsDigit(value[i]))
            {
                digits++;
                i++;
                continue;
            }
            var size = SizeAt(sizes, position);
            var leftmost = position == separators;
            if (leftmost ? size != 0 && digits > size : digits != size || size == 0)
            {
                return false;
            }
            position--;
            digits = 0;
            i += SeparatorLength(value, i, separator);
        }
        return digits == SizeAt(sizes, 0) && digits != 0;
    }

    /// <summary>The size of the group at <paramref name="position"/>, 0 being the group next to the decimal separator.</summary>
    private static int SizeAt(int[] sizes, int position)
        => sizes.Length == 0 ? 0 : sizes[Math.Min(position, sizes.Length - 1)];

    /// <summary>The length of the group separator at <paramref name="index"/>, or 0 when there is none.</summary>
    private static int SeparatorLength(ReadOnlySpan<char> value, int index, ReadOnlySpan<char> separator)
    {
        if (separator.Length == 1 && IsSpaceLike(separator[0]))
        {
            var c = value[index];
            return c == ' ' || IsSpaceLike(c) ? 1 : 0;
        }
        return value.Slice(index).StartsWith(separator) ? separator.Length : 0;
    }

    /// <summary>
    /// The culture's group separator when it is a single character other than a no-break space, else <c>'\0'</c>. A
    /// value without that character needs no <see cref="Check"/>.
    /// </summary>
    public static char SimpleSeparator(NumberFormatInfo format)
        => format.NumberGroupSeparator is { Length: 1 } s && !IsSpaceLike(s[0]) ? s[0] : '\0';

    private static bool IsSpaceLike(char c) => c == NoBreakSpace || c == NarrowNoBreakSpace;

    private static bool IsDigit(char c) => (uint)(c - '0') <= 9;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowMisplaced(NumberFormatInfo format)
    {
        throw new FormatException(
            $"The group separator '{format.NumberGroupSeparator}' is not between groups of digits; the culture's numbers use {Describe(format.NumberGroupSizes)}.");
    }

    /// <summary>The group sizes in words, such as "groups of 3, then 2 digits".</summary>
    internal static string Describe(int[] sizes) => sizes.Length switch
    {
        0 => "no groups",
        1 when sizes[0] == 0 => "no groups",
        1 => $"groups of {sizes[0]} digits",
        _ => $"groups of {string.Join(", then ", sizes.Where(s => s != 0))} digits",
    };
}
