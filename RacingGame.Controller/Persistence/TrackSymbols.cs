namespace RacingGame.Controller.Persistence;

/// <summary>The characters a track grid is drawn with.</summary>
internal static class TrackSymbols
{
    public const char Wall = '#';
    public const char Road = '.';
    public const char StartLine = 'S';
    public const char FirstCheckpoint = '1';
    public const char LastCheckpoint = '9';
    public const string Legend = "# wall, . road, S start/finish line, 1-9 checkpoints";

    public static bool IsCheckpoint(char symbol) => symbol >= FirstCheckpoint && symbol <= LastCheckpoint;

    public static bool IsLegal(char symbol) =>
        symbol == Wall || symbol == Road || symbol == StartLine || IsCheckpoint(symbol);

    /// <summary>1 to 9 for a checkpoint character, otherwise 0.</summary>
    public static int CheckpointNumber(char symbol) => IsCheckpoint(symbol) ? symbol - '0' : 0;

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

        return IsCheckpoint(symbol) ? TrackCell.Checkpoint : TrackCell.Wall;
    }
}
