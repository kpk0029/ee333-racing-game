using System.Globalization;
using System.Text.Json;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// Shared JSON error wording for the track loader and progress reader.
/// </summary>
internal static class JsonText
{
    /// <summary>Field name for malformed JSON.</summary>
    public const string JsonField = "json";

    /// <summary>Max characters of a value shown in a message.</summary>
    public const int LongestTextShown = 32;

    /// <summary>
    /// Message for when reading a string throws, e.g. a lone surrogate like <c>\uD800</c>
    /// that Parse accepts but GetString rejects.
    /// </summary>
    public static string UnreadableText(InvalidOperationException ex)
    {
        return "The text in the file could not be read. " + ex.Message;
    }

    /// <summary>Plain-English value kind ("a list", "text", "a number").</summary>
    public static string Describe(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                return "an object";
            case JsonValueKind.Array:
                return "a list";
            case JsonValueKind.String:
                return "text";
            case JsonValueKind.Number:
                return "a number";
            case JsonValueKind.True:
            case JsonValueKind.False:
                return "true/false";
            case JsonValueKind.Null:
                return "null";
            default:
                return "not a value";
        }
    }

    /// <summary>Raw value text, truncated.</summary>
    public static string Raw(JsonElement value)
    {
        return Shorten(value.GetRawText());
    }

    /// <summary>Truncates to <see cref="LongestTextShown"/> characters.</summary>
    public static string Shorten(string text)
    {
        if (text.Length <= LongestTextShown)
        {
            return text;
        }
        else
        {
            return text.Substring(0, LongestTextShown) + "...";
        }
    }

    /// <summary>Culture-invariant number formatting.</summary>
    public static string Format(double number)
    {
        string format;
        if (Math.Abs(number) < 1e15)
        {
            format = "0.###";
        }
        else
        {
            format = "G6";
        }

        return number.ToString(format, CultureInfo.InvariantCulture);
    }
}
