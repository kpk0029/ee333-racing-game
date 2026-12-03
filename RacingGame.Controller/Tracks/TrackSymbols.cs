namespace RacingGame.Controller.Tracks;

/// <summary>The characters a track grid is drawn with.</summary>
internal static class TrackSymbols
{
    public const char Wall = '#';
    public const char Road = '.';
    public const char StartLine = 'S';
    public const char FirstCheckpoint = '1';
    public const char LastCheckpoint = '9';
    public const string Legend = "# wall, . road, S start/finish line, 1-9 checkpoints";

    public static bool IsCheckpoint(char symbol)
    {
        return symbol >= FirstCheckpoint && symbol <= LastCheckpoint;
    }

    public static bool IsLegal(char symbol)
    {
        return symbol == Wall || symbol == Road || symbol == StartLine || IsCheckpoint(symbol);
    }

    /// <summary>1 to 9 for a checkpoint character, otherwise 0.</summary>
    public static int CheckpointNumber(char symbol)
    {
        if (IsCheckpoint(symbol))
        {
            return symbol - '0';
        }
        else
        {
            return 0;
        }
    }

    public static TrackCell Classify(char symbol)
    {
        if (symbol == Road)
        {
            return TrackCell.Road;
        }

        if (symbol == StartLine)
        {
            return TrackCell.StartLine;
        }

        if (IsCheckpoint(symbol))
        {
            return TrackCell.Checkpoint;
        }

        return TrackCell.Wall;
    }
}
