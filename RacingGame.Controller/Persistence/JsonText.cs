using System.Globalization;
using System.Text.Json;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// How a problem with a JSON file is put into words. The track loader and the progress file
/// reader both use it, so the same mistake reads the same way in either file.
/// </summary>
internal static class JsonText
{
    /// <summary>The field reported when the text is not a JSON object, or holds text that cannot be read.</summary>
    public const string JsonField = "json";

    /// <summary>A value or a name longer than this many characters is cut short before it goes into a message.</summary>
    public const int LongestTextShown = 32;

    /// <summary>
    /// The reason reported when reading a piece of text or a field name out of the JSON throws.
    /// That happens for an escape such as <c>\uD800</c>, half of a character that is written
    /// in two parts: <c>JsonDocument.Parse</c> accepts it, and only reading the text refuses it.
    /// </summary>
    public static string UnreadableText(InvalidOperationException ex) =>
        "The text in the file could not be read. " + ex.Message;

    /// <summary>What kind of value this is, in plain words: "a list", "text", "a number".</summary>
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

    /// <summary>The value exactly as it is written in the file, cut short if it is long.</summary>
    public static string Raw(JsonElement value) => Shorten(value.GetRawText());

    /// <summary>The text, cut off after <see cref="LongestTextShown"/> characters if it is longer.</summary>
    public static string Shorten(string text) =>
        text.Length <= LongestTextShown ? text : text.Substring(0, LongestTextShown) + "...";

    /// <summary>A number written the same way whatever the system language.</summary>
    public static string Format(double number) =>
        number.ToString(Math.Abs(number) < 1e15 ? "0.###" : "G6", CultureInfo.InvariantCulture);
}
