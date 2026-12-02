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
    public static string UnreadableText(InvalidOperationException ex) =>
        "The text in the file could not be read. " + ex.Message;

    /// <summary>Plain-English value kind ("a list", "text", "a number").</summary>
    public static string Describe(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => "an object",
        JsonValueKind.Array => "a list",
        JsonValueKind.String => "text",
        JsonValueKind.Number => "a number",
        JsonValueKind.True or JsonValueKind.False => "true/false",
        JsonValueKind.Null => "null",
        _ => "not a value",
    };

    /// <summary>Raw value text, truncated.</summary>
    public static string Raw(JsonElement value) => Shorten(value.GetRawText());

    /// <summary>Truncates to <see cref="LongestTextShown"/> characters.</summary>
    public static string Shorten(string text) =>
        text.Length <= LongestTextShown ? text : text.Substring(0, LongestTextShown) + "...";

    /// <summary>Culture-invariant number formatting.</summary>
    public static string Format(double number) =>
        number.ToString(Math.Abs(number) < 1e15 ? "0.###" : "G6", CultureInfo.InvariantCulture);
}
