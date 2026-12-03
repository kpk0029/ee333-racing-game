using System.Globalization;
using System.Text;
using System.Text.Json;

namespace RacingGame.Tests.TestDoubles;

/// <summary>
/// Writes the text of a track file. It starts as a small valid track, and a test changes only
/// the one thing it is about.
/// </summary>
internal sealed class TrackFileBuilder
{
    /// <summary>A one-cell-wide loop: start/finish line at (2,1), checkpoint 1 at (6,1), checkpoint 2 at (3,3).</summary>
    public static readonly string[] SmallGrid =
    {
        "########",
        "#.S...1#",
        "#.####.#",
        "#..2...#",
        "########",
    };

    /// <summary>
    /// A two-cell-wide loop, so the start/finish line and both checkpoints are two cells long:
    /// S at (3,1) and (3,2), checkpoint 1 at (7,3) and (8,3), checkpoint 2 at (4,5) and (4,6).
    /// </summary>
    public static readonly string[] WideGrid =
    {
        "##########",
        "#..S.....#",
        "#..S.....#",
        "#..####11#",
        "#..####..#",
        "#...2....#",
        "#...2....#",
        "##########",
    };

    private readonly List<KeyValuePair<string, string>> _fields = new List<KeyValuePair<string, string>>();

    public TrackFileBuilder()
    {
        Set("name", "\"Test Track\"");
        Set("cellSize", "32");
        Set("laps", "3");
        Set("timeLimitSeconds", "90");
        Set("crashPolicy", "\"StopAtWall\"");
        Start(3, 1, 0);
        Grid(SmallGrid);
    }

    /// <summary>The valid two-cell-wide track, starting at (4,1).</summary>
    public static TrackFileBuilder Wide()
    {
        return new TrackFileBuilder().Grid(WideGrid).Start(4, 1, 0);
    }

    /// <summary>Sets a field to a value written as raw JSON, for example <c>"32"</c> or <c>"\"text\""</c>.</summary>
    public TrackFileBuilder Set(string field, string rawJson)
    {
        int index = _fields.FindIndex(pair => pair.Key == field);
        var entry = new KeyValuePair<string, string>(field, rawJson);
        if (index >= 0)
        {
            _fields[index] = entry;
        }
        else
        {
            _fields.Add(entry);
        }

        return this;
    }

    /// <summary>Writes the field a second time, which a track file must not do.</summary>
    public TrackFileBuilder Duplicate(string field, string rawJson)
    {
        _fields.Add(new KeyValuePair<string, string>(field, rawJson));
        return this;
    }

    public TrackFileBuilder Remove(string field)
    {
        _fields.RemoveAll(pair => pair.Key == field);
        return this;
    }

    public TrackFileBuilder Rename(string field, string newName)
    {
        int index = _fields.FindIndex(pair => pair.Key == field);
        _fields[index] = new KeyValuePair<string, string>(newName, _fields[index].Value);
        return this;
    }

    public TrackFileBuilder Text(string field, string value)
    {
        return Set(field, JsonSerializer.Serialize(value));
    }

    public TrackFileBuilder Start(int col, int row, double headingDegrees)
    {
        string heading = headingDegrees.ToString("R", CultureInfo.InvariantCulture);
        return Set("start", $"{{ \"col\": {col}, \"row\": {row}, \"headingDegrees\": {heading} }}");
    }

    public TrackFileBuilder Grid(params string[] rows)
    {
        var text = new StringBuilder("[");
        for (int index = 0; index < rows.Length; index++)
        {
            if (index == 0)
            {
                text.Append("\n    ");
            }
            else
            {
                text.Append(",\n    ");
            }

            text.Append(JsonSerializer.Serialize(rows[index]));
        }

        return Set("grid", text.Append("\n  ]").ToString());
    }

    /// <summary>The small grid with one row replaced.</summary>
    public TrackFileBuilder SmallGridRow(int row, string text)
    {
        string[] rows = (string[])SmallGrid.Clone();
        rows[row] = text;
        return Grid(rows);
    }

    public string Build()
    {
        var text = new StringBuilder("{");
        for (int index = 0; index < _fields.Count; index++)
        {
            if (index == 0)
            {
                text.Append("\n  ");
            }
            else
            {
                text.Append(",\n  ");
            }

            text.Append(JsonSerializer.Serialize(_fields[index].Key))
                .Append(": ")
                .Append(_fields[index].Value);
        }

        return text.Append("\n}\n").ToString();
    }
}
