using System.Text.Json;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// Reads typed values out of a track file's JSON. Each method either returns a usable value or
/// throws a <see cref="TrackValidationException"/> naming the field and what is wrong with it.
/// </summary>
internal static class TrackFields
{
    public static Dictionary<string, JsonElement> ReadFields(
        JsonElement container, string fileName, string prefix, string[] knownFields, List<string> warnings)
    {
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonProperty property in container.EnumerateObject())
        {
            if (!fields.TryAdd(property.Name, property.Value))
            {
                throw new TrackValidationException(
                    fileName, prefix + property.Name, "The field appears more than once.");
            }

            if (Array.IndexOf(knownFields, property.Name) < 0)
            {
                warnings.Add($"Unknown field \"{prefix}{property.Name}\" was ignored.");
            }
        }

        return fields;
    }

    public static JsonElement Require(
        Dictionary<string, JsonElement> fields, string fileName, string key, string field)
    {
        if (fields.TryGetValue(key, out JsonElement value) && value.ValueKind != JsonValueKind.Null)
        {
            return value;
        }

        string reason;
        if (value.ValueKind == JsonValueKind.Null)
        {
            reason = "The required field is null.";
        }
        else
        {
            reason = "The required field is missing.";
        }

        foreach (string present in fields.Keys)
        {
            if (!string.Equals(present, key, StringComparison.Ordinal)
                && string.Equals(present, key, StringComparison.OrdinalIgnoreCase))
            {
                reason += $" Found \"{present}\"; field names are case-sensitive.";
                break;
            }
        }

        throw new TrackValidationException(fileName, field, reason);
    }

    public static string RequireText(Dictionary<string, JsonElement> fields, string fileName, string key)
    {
        JsonElement value = Require(fields, fileName, key, key);
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new TrackValidationException(fileName, key, $"Must be text in quotes, but it is {JsonText.Describe(value)}.");
        }

        string? text = value.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new TrackValidationException(fileName, key, "Must not be empty.");
        }

        return text.Trim();
    }

    public static double RequireNumber(
        Dictionary<string, JsonElement> fields, string fileName, string key, string field)
    {
        JsonElement value = Require(fields, fileName, key, field);
        if (value.ValueKind != JsonValueKind.Number)
        {
            throw new TrackValidationException(fileName, field, $"Must be a number, but it is {JsonText.Describe(value)}.");
        }

        if (!value.TryGetDouble(out double number) || !double.IsFinite(number))
        {
            throw new TrackValidationException(
                fileName, field, $"Must be an ordinary number (found {JsonText.Raw(value)}).");
        }

        return number;
    }

    public static double RequirePositive(
        Dictionary<string, JsonElement> fields, string fileName, string key, string field)
    {
        double number = RequireNumber(fields, fileName, key, field);
        if (!(number > 0))
        {
            throw new TrackValidationException(
                fileName, field, $"Must be greater than 0 (found {JsonText.Format(number)}).");
        }

        return number;
    }

    public static int RequireWhole(
        Dictionary<string, JsonElement> fields, string fileName, string key, string field, int minimum)
    {
        double number = RequireNumber(fields, fileName, key, field);
        if (number != Math.Floor(number) || number < minimum || number > int.MaxValue)
        {
            throw new TrackValidationException(
                fileName, field, $"Must be a whole number of at least {minimum} (found {JsonText.Format(number)}).");
        }

        return (int)number;
    }
}
