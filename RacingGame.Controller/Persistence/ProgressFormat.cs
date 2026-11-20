using System.Globalization;
using System.Text;
using System.Text.Json;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// The text of a progress file: writes it, and reads it back with every value checked.
/// </summary>
/// <remarks>
/// <code>
/// {
///   "version": 1,
///   "highestUnlockedLevel": 2,
///   "bestTimes": {
///     "1": 61.25
///   }
/// }
/// </code>
/// The game writes this file itself, so unlike a track file it must be plain JSON: no comments
/// and no trailing commas. A field the game does not know is ignored.
/// </remarks>
internal static class ProgressFormat
{
    /// <summary>The format this version of the game writes, and the only one it reads.</summary>
    public const int Version = 1;

    public const string VersionField = "version";
    public const string HighestUnlockedField = "highestUnlockedLevel";
    public const string BestTimesField = "bestTimes";

    /// <summary>The field reported when the text is not a JSON object.</summary>
    public const string JsonField = "json";

    private const int LongestNameShown = 32;

    /// <summary>The text of a progress file. The same progress always gives the same text, on every system.</summary>
    public static string Write(SavedProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
        {
            writer.WriteStartObject();
            writer.WriteNumber(VersionField, Version);
            writer.WriteNumber(HighestUnlockedField, progress.HighestUnlockedLevel);
            writer.WriteStartObject(BestTimesField);
            foreach ((int level, double seconds) in progress.BestTimes)
            {
                writer.WriteNumber(level.ToString(CultureInfo.InvariantCulture), seconds);
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray()) + "\n";
    }

    /// <summary>Reads and checks the text of a progress file. The first problem found is the one reported.</summary>
    /// <param name="json">The text of the file.</param>
    /// <param name="levelCount">How many levels the game has.</param>
    /// <exception cref="ProgressFormatException">The text fails a check.</exception>
    public static SavedProgress Read(string json, int levelCount)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new ProgressFormatException(JsonField, "The file is not valid JSON. " + ex.Message, ex);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new ProgressFormatException(
                    JsonField, $"The top level must be a JSON object, but it is {TrackFields.Describe(root)}.");
            }

            var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (!fields.TryAdd(property.Name, property.Value))
                {
                    throw new ProgressFormatException(Shorten(property.Name), "The field appears more than once.");
                }
            }

            int version = RequireWhole(fields, VersionField);
            if (version > Version)
            {
                throw new ProgressFormatException(
                    VersionField,
                    $"The file was written by a newer version of the game (format {version}; this version reads format {Version}).");
            }

            if (version != Version)
            {
                throw new ProgressFormatException(VersionField, $"Must be {Version} (found {version}).");
            }

            int highestUnlocked = RequireWhole(fields, HighestUnlockedField);
            if (highestUnlocked < 1 || highestUnlocked > levelCount)
            {
                throw new ProgressFormatException(
                    HighestUnlockedField,
                    $"Must be between 1 and {levelCount}, the number of levels (found {highestUnlocked}).");
            }

            JsonElement bestTimes = Require(fields, BestTimesField);
            if (bestTimes.ValueKind != JsonValueKind.Object)
            {
                throw new ProgressFormatException(
                    BestTimesField,
                    $"Must be an object holding one best time per finished level, but it is {TrackFields.Describe(bestTimes)}.");
            }

            return new SavedProgress(highestUnlocked, ReadBestTimes(bestTimes, highestUnlocked, levelCount));
        }
    }

    private static Dictionary<int, double> ReadBestTimes(JsonElement bestTimes, int highestUnlocked, int levelCount)
    {
        var seconds = new Dictionary<int, double>();
        foreach (JsonProperty entry in bestTimes.EnumerateObject())
        {
            string field = BestTimesField + "." + Shorten(entry.Name);
            if (!TryReadLevelNumber(entry.Name, out int level))
            {
                throw new ProgressFormatException(
                    field, $"\"{Shorten(entry.Name)}\" is not a level number. Levels are written as 1 to {levelCount}.");
            }

            if (level > levelCount)
            {
                throw new ProgressFormatException(field, $"There is no level {level}. Levels run from 1 to {levelCount}.");
            }

            if (seconds.ContainsKey(level))
            {
                throw new ProgressFormatException(field, "The level appears more than once.");
            }

            JsonElement value = entry.Value;
            if (value.ValueKind != JsonValueKind.Number)
            {
                throw new ProgressFormatException(
                    field, $"Must be a time in seconds, but it is {TrackFields.Describe(value)}.");
            }

            if (!value.TryGetDouble(out double time) || !double.IsFinite(time))
            {
                throw new ProgressFormatException(field, $"Must be an ordinary number (found {TrackFields.Raw(value)}).");
            }

            if (!(time > 0))
            {
                throw new ProgressFormatException(field, $"Must be greater than 0 (found {TrackFields.Format(time)}).");
            }

            // A level can only be finished once it is unlocked.
            if (level > highestUnlocked)
            {
                throw new ProgressFormatException(
                    field,
                    $"Level {level} has a best time but {HighestUnlockedField} says only levels 1 to {highestUnlocked} are unlocked.");
            }

            seconds.Add(level, time);
        }

        return seconds;
    }

    private static JsonElement Require(Dictionary<string, JsonElement> fields, string field)
    {
        if (!fields.TryGetValue(field, out JsonElement value))
        {
            throw new ProgressFormatException(field, "The required field is missing.");
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            throw new ProgressFormatException(field, "The required field is null.");
        }

        return value;
    }

    private static int RequireWhole(Dictionary<string, JsonElement> fields, string field)
    {
        JsonElement value = Require(fields, field);
        if (value.ValueKind != JsonValueKind.Number)
        {
            throw new ProgressFormatException(field, $"Must be a whole number, but it is {TrackFields.Describe(value)}.");
        }

        if (!value.TryGetDouble(out double number)
            || !double.IsFinite(number)
            || number != Math.Floor(number)
            || Math.Abs(number) > int.MaxValue)
        {
            throw new ProgressFormatException(field, $"Must be a whole number (found {TrackFields.Raw(value)}).");
        }

        return (int)number;
    }

    /// <summary>True for "1", "2", "10"; false for "0", "01", "+1", " 1", "1.0" and anything else.</summary>
    private static bool TryReadLevelNumber(string name, out int level)
    {
        level = 0;
        if (name.Length == 0 || name.Length > 9 || name[0] == '0')
        {
            return false;
        }

        foreach (char digit in name)
        {
            if (digit < '0' || digit > '9')
            {
                return false;
            }

            level = (level * 10) + (digit - '0');
        }

        return true;
    }

    private static string Shorten(string name) =>
        name.Length <= LongestNameShown ? name : name.Substring(0, LongestNameShown) + "...";
}

/// <summary>The text of a progress file failed a check.</summary>
internal sealed class ProgressFormatException : Exception
{
    public ProgressFormatException(string field, string reason, Exception? innerException = null)
        : base($"{field}: {reason}", innerException)
    {
        Field = field;
        Reason = reason;
    }

    /// <summary>The field at fault. <c>json</c> means the text is not a JSON object; <c>file</c> means it could not be read.</summary>
    public string Field { get; }

    /// <summary>What is wrong, as a sentence.</summary>
    public string Reason { get; }
}
