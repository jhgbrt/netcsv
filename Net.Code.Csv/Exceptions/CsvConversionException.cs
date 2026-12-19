using System.Runtime.Serialization;

namespace Net.Code.Csv;

/// <summary>
/// The exception that is thrown when a field cannot be converted to the type it is read as. It says where the field
/// is, what was converted and how, and, for some frequent causes, gives a hint.
/// </summary>
/// <remarks>
/// Derives from <see cref="FormatException"/>, so existing <c>catch (FormatException)</c> blocks still handle it.
/// The original exception is the <see cref="Exception.InnerException"/>: the <see cref="FormatException"/> of the
/// conversion, or the <see cref="OverflowException"/> for a value out of range for the target type.
/// </remarks>
[Serializable]
public class CsvConversionException
    : FormatException
{
    internal const int MaxRawValueLengthInMessage = 100;

    internal CsvConversionException(
        long lineNumber,
        int fieldNumber,
        string columnName,
        string rawValue,
        Type targetType,
        string format,
        string culture,
        string hint,
        Exception innerException)
        : base(string.Empty, innerException)
    {
        LineNumber = lineNumber;
        FieldNumber = fieldNumber;
        ColumnName = columnName;
        RawValue = rawValue ?? string.Empty;
        TargetType = targetType;
        Format = format;
        Culture = culture;
        Hint = hint;
        Message = BuildMessage();
    }

    /// <summary>
    /// Initializes a new instance of the CsvConversionException class with serialized data.
    /// </summary>
    /// <param name="info">The <see cref="SerializationInfo"/> that holds the serialized object data about the exception being thrown.</param>
    /// <param name="context">The <see cref="StreamingContext"/> that contains contextual information about the source or destination.</param>
    protected CsvConversionException(SerializationInfo info, StreamingContext context)
        : base(info, context)
    {
        Message = info.GetString("MyMessage");
        LineNumber = info.GetInt64("LineNumber");
        FieldNumber = info.GetInt32("FieldNumber");
        ColumnName = info.GetString("ColumnName");
        RawValue = info.GetString("RawValue");
        var typeName = info.GetString("TargetType");
        TargetType = typeName is null ? null : Type.GetType(typeName, throwOnError: false);
        Format = info.GetString("Format");
        Culture = info.GetString("Culture");
        Hint = info.GetString("Hint");
    }

    /// <summary>The line where the record that holds the field starts, counting from 1, as in <see cref="MalformedCsvException.LineNumber"/>.</summary>
    public long LineNumber { get; }

    /// <summary>The position of the field in the line, counting from 0.</summary>
    public int FieldNumber { get; }

    /// <summary>The name of the column the field was read for.</summary>
    public string ColumnName { get; }

    /// <summary>The text of the field. The message shows at most 100 characters of it; this property has all of it.</summary>
    public string RawValue { get; }

    /// <summary>The type the field was converted to.</summary>
    public Type TargetType { get; }

    /// <summary>The format the conversion used, such as <c>dd/MM/yyyy</c> or <c>yes|no</c>; null when it used none.</summary>
    public string Format { get; }

    /// <summary>
    /// The name of the culture the conversion used; an empty string for the invariant culture, and null when the
    /// conversion is a function supplied by the caller, whose culture the reader cannot know.
    /// </summary>
    public string Culture { get; }

    /// <summary>A likely cause and fix, phrased as a suggestion; null when no rule matched.</summary>
    public string Hint { get; }

    /// <summary>Gets a message that describes the current exception.</summary>
    public override string Message { get; }

    /// <summary>
    /// When overridden in a derived class, sets the <see cref="SerializationInfo"/> with information about the exception.
    /// </summary>
    /// <param name="info">The <see cref="SerializationInfo"/> that holds the serialized object data about the exception being thrown.</param>
    /// <param name="context">The <see cref="StreamingContext"/> that contains contextual information about the source or destination.</param>
    public override void GetObjectData(SerializationInfo info, StreamingContext context)
    {
        base.GetObjectData(info, context);

        info.AddValue("MyMessage", Message);
        info.AddValue("LineNumber", LineNumber);
        info.AddValue("FieldNumber", FieldNumber);
        info.AddValue("ColumnName", ColumnName);
        info.AddValue("RawValue", RawValue);
        info.AddValue("TargetType", TargetType?.AssemblyQualifiedName);
        info.AddValue("Format", Format);
        info.AddValue("Culture", Culture);
        info.AddValue("Hint", Hint);
    }

    private string BuildMessage()
    {
        var value = RawValue.Length > MaxRawValueLengthInMessage
            ? RawValue.Substring(0, MaxRawValueLengthInMessage) + "..."
            : RawValue;
        var message = new StringBuilder();
        message.Append($"Cannot convert '{value}' to {TargetType?.Name ?? "the target type"} on line {LineNumber}, column '{ColumnName}' (field {FieldNumber})");
        if (Format is not null)
        {
            message.Append($", format '{Format}'");
        }
        if (Culture is not null)
        {
            message.Append(Culture.Length == 0 ? ", invariant culture" : $", culture '{Culture}'");
        }
        message.Append('.');
        if (Hint is not null)
        {
            message.Append(' ').Append(Hint);
        }
        return message.ToString();
    }
}
