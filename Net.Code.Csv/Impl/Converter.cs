using System.ComponentModel;
using System.Globalization;

namespace Net.Code.Csv.Impl;

/// <summary>
/// String to primitive conversion class. By default, uses the Convert.ToXXX methods or,
/// if not available, the [Primitive].Parse method.
/// </summary>
class Converter(CultureInfo cultureInfo)
{
    private readonly CultureInfo _cultureInfo = cultureInfo ?? CultureInfo.InvariantCulture;

    // Read once: NumberGroupSizes returns a new copy on every call, and the common case below needs only one char.
    private readonly NumberFormatInfo _numberFormat = (cultureInfo ?? CultureInfo.InvariantCulture).NumberFormat;
    private readonly int[] _groupSizes = (cultureInfo ?? CultureInfo.InvariantCulture).NumberFormat.NumberGroupSizes;
    // The group separator when it is one ordinary character, else '\0' (no separator, several characters, or a
    // no-break space, which also matches a space): then every value goes through NumberGroups.Check.
    private readonly char _groupChar = NumberGroups.SimpleSeparator((cultureInfo ?? CultureInfo.InvariantCulture).NumberFormat);

    // A number without the group separator costs one IndexOf; NumberGroups.Check is not inlined, so the converters
    // stay small.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private void CheckGroups(ReadOnlySpan<char> value)
    {
        if (_groupChar != '\0' && value.IndexOf(_groupChar) < 0)
        {
            return;
        }
        NumberGroups.Check(value, _numberFormat, _groupSizes);
    }

    internal CultureInfo Culture => _cultureInfo;

    // Other calendars read the year of an ISO date as their own.
    private readonly bool _gregorian = (cultureInfo ?? CultureInfo.InvariantCulture).DateTimeFormat.Calendar is GregorianCalendar;

    // Exactly yyyy-MM-dd and a valid date; anything else is for DateTime.Parse, which gives the same value more slowly.
    private static bool TryIsoDate(ReadOnlySpan<char> value, out DateTime date)
    {
        if (value.Length == 10 && value[4] == '-' && value[7] == '-'
            && TryTwoDigits(value, 0, out var century) && TryTwoDigits(value, 2, out var year)
            && TryTwoDigits(value, 5, out var month) && TryTwoDigits(value, 8, out var day))
        {
            year += century * 100;
            if (year >= 1 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month))
            {
                date = new DateTime(year, month, day);
                return true;
            }
        }
        date = default;
        return false;
    }

    // Exactly hh:mm:ss within a day; anything else is for TimeSpan.Parse.
    private static bool TryTime(ReadOnlySpan<char> value, out TimeSpan time)
    {
        if (value.Length == 8 && value[2] == ':' && value[5] == ':'
            && TryTwoDigits(value, 0, out var hours) && hours < 24
            && TryTwoDigits(value, 3, out var minutes) && minutes < 60
            && TryTwoDigits(value, 6, out var seconds) && seconds < 60)
        {
            time = new TimeSpan(hours, minutes, seconds);
            return true;
        }
        time = default;
        return false;
    }

    private static bool TryTwoDigits(ReadOnlySpan<char> value, int at, out int number)
    {
        var tens = (uint)(value[at] - '0');
        var ones = (uint)(value[at + 1] - '0');
        number = (int)(tens * 10 + ones);
        return tens <= 9 && ones <= 9;
    }

    public bool ToBoolean(ReadOnlySpan<char> value)
        => bool.Parse(value);
    public bool ToBoolean(ReadOnlySpan<char> value, string format)
    {
        // No format means the standard "true"/"false" parsing, consistent with ToDateTime/ToTimeSpan.
        if (string.IsNullOrEmpty(format))
        {
            return bool.Parse(value);
        }

        var formatSpan = format.AsSpan();
        var (@true, @false) = GetBooleanFormats(formatSpan);
        if (value.SequenceEqual(formatSpan[@true]))
        {
            return true;
        }
        if (value.SequenceEqual(formatSpan[@false]))
        {
            return false;
        }

        throw new FormatException($"Unrecognized value '{value.ToString()}' for true/false. Expected {@true} or {@false}.");
    }

    (Range @true, Range @false) GetBooleanFormats(ReadOnlySpan<char> format)
    {
        var i = format.IndexOf('|');
        if (i <= 0 || i == format.Length - 1)
            throw new FormatException($"Invalid format string '{format.ToString()}' for Boolean. Should be of the form \"[true]|[false]\", for example \"yes|no\"");
        Range @true = 0..i;
        Range @false = (i + 1)..format.Length;
        return (@true, @false);
    }
    public byte ToByte(ReadOnlySpan<char> value) => byte.Parse(value, NumberStyles.Integer, _cultureInfo);
    public char ToChar(ReadOnlySpan<char> value)
    {
        if (value.Length == 1)
        {
            return value[0];
        }
        throw new FormatException("String must be exactly one character long.");
    }
    public DateTime ToDateTime(ReadOnlySpan<char> value) => ToDateTime(value, null);
    public DateTime ToDateTime(ReadOnlySpan<char> value, string format) => format switch
    {
        not null => DateTime.ParseExact(value, format, _cultureInfo),
        _ => _gregorian && TryIsoDate(value, out var date) ? date : DateTime.Parse(value, _cultureInfo)
    };
    public DateTimeOffset ToDateTimeOffset(ReadOnlySpan<char> value, string format = null) => format switch
    {
        not null => DateTimeOffset.ParseExact(value, format, _cultureInfo),
        _ => DateTimeOffset.Parse(value, _cultureInfo)
    };
    public TimeSpan ToTimeSpan(ReadOnlySpan<char> value) => ToTimeSpan(value, null);
    public TimeSpan ToTimeSpan(ReadOnlySpan<char> value, string format) => format switch
    {
        not null => TimeSpan.ParseExact(value, format, _cultureInfo),
        _ => TryTime(value, out var time) ? time : TimeSpan.Parse(value, _cultureInfo)
    };
    public decimal ToDecimal(ReadOnlySpan<char> value)
    {
        CheckGroups(value);
        return decimal.Parse(value, NumberStyles.Number, _cultureInfo);
    }
    public Guid ToGuid(ReadOnlySpan<char> value) => Guid.Parse(value);
    public short ToInt16(ReadOnlySpan<char> value) => short.Parse(value, NumberStyles.Integer, _cultureInfo);
    public int ToInt32(ReadOnlySpan<char> value) => int.Parse(value, NumberStyles.Integer, _cultureInfo);
    public long ToInt64(ReadOnlySpan<char> value) => long.Parse(value, NumberStyles.Integer, _cultureInfo);
    public sbyte ToSByte(ReadOnlySpan<char> value) => sbyte.Parse(value, NumberStyles.Integer, _cultureInfo);
    public float ToSingle(ReadOnlySpan<char> value)
    {
        CheckGroups(value);
        return float.Parse(value, NumberStyles.Float | NumberStyles.AllowThousands, _cultureInfo);
    }
    public double ToDouble(ReadOnlySpan<char> value)
    {
        CheckGroups(value);
        return double.Parse(value, NumberStyles.Float | NumberStyles.AllowThousands, _cultureInfo);
    }
    public ushort ToUInt16(ReadOnlySpan<char> value) => ushort.Parse(value, NumberStyles.Integer, _cultureInfo);
    public uint ToUInt32(ReadOnlySpan<char> value) => uint.Parse(value, NumberStyles.Integer, _cultureInfo);
    public ulong ToUInt64(ReadOnlySpan<char> value) => ulong.Parse(value, NumberStyles.Integer, _cultureInfo);
    public object FromSpan(Type destinationType, ReadOnlySpan<char> value)
    {
        var converter = TypeDescriptor.GetConverter(destinationType);
        return converter.ConvertFromString(null, _cultureInfo, value.ToString());
    }
    public string ToString(object value, string format) => value switch
    {
        DateTime d => d.ToString(format ?? "O", _cultureInfo),
        DateTimeOffset d => d.ToString(format ?? "O", _cultureInfo),
        TimeSpan t => t.ToString(format ?? "c", _cultureInfo),
        bool b => format switch
        {
            null or "" => b.ToString(),
            _ =>
            b
                ? format[GetBooleanFormats(format.AsSpan()).@true]
                : format[GetBooleanFormats(format.AsSpan()).@false]
        },
        object o => TryToConvertToString(value) ?? Convert.ToString(o, _cultureInfo),
        null => string.Empty
    };

    internal string TryToConvertToString(object o)
    {
        var converter = TypeDescriptor.GetConverter(o);
        if (converter is not null && converter.CanConvertTo(typeof(string))) return converter.ConvertToString(null, _cultureInfo, o);
        return null;
    }

}
