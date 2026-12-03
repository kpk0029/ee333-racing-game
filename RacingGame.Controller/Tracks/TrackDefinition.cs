namespace RacingGame.Controller.Tracks;

/// <summary>
/// A validated, immutable track. Only created by <see cref="Persistence.TrackLoader"/>.
/// </summary>
/// <remarks>Placeholder for the model's Track. Pixel coords: x right, y down.</remarks>
public sealed class TrackDefinition
{
    private readonly string[] _grid;
    private readonly IReadOnlyList<GridPosition> _startLine;
    private readonly IReadOnlyList<GridPosition>[] _checkpoints;

    internal TrackDefinition(
        string name,
        double cellSize,
        int laps,
        double timeLimitSeconds,
        CrashRule crashRule,
        string? backgroundImage,
        GridPosition startCell,
        double startHeadingDegrees,
        string[] grid,
        IReadOnlyList<GridPosition> startLine,
        IReadOnlyList<GridPosition>[] checkpoints)
    {
        Name = name;
        CellSize = cellSize;
        Laps = laps;
        TimeLimitSeconds = timeLimitSeconds;
        CrashRule = crashRule;
        BackgroundImage = backgroundImage;
        StartCell = startCell;
        StartHeadingDegrees = startHeadingDegrees;

        _grid = (string[])grid.Clone();
        GridRows = Array.AsReadOnly(_grid);
        Rows = _grid.Length;
        Columns = _grid[0].Length;
        _startLine = startLine;
        _checkpoints = (IReadOnlyList<GridPosition>[])checkpoints.Clone();
    }

    /// <summary>The level's display name.</summary>
    public string Name { get; }

    /// <summary>The side of one square grid cell, in pixels.</summary>
    public double CellSize { get; }

    /// <summary>How many laps finish the race.</summary>
    public int Laps { get; }

    /// <summary>The time limit for the whole race, in seconds.</summary>
    public double TimeLimitSeconds { get; }

    /// <summary>What a wall hit does on this track.</summary>
    public CrashRule CrashRule { get; }

    /// <summary>Background image path (relative), or null to draw the grid.</summary>
    public string? BackgroundImage { get; }

    /// <summary>The cell the car starts in.</summary>
    public GridPosition StartCell { get; }

    /// <summary>Start heading in degrees (as in the file).</summary>
    public double StartHeadingDegrees { get; }

    /// <summary>The starting heading in radians.</summary>
    public double StartHeadingRadians
    {
        get { return StartHeadingDegrees * Math.PI / 180.0; }
    }

    /// <summary>The x of the centre of the start cell, in pixels.</summary>
    public double StartX
    {
        get { return (StartCell.Col + 0.5) * CellSize; }
    }

    /// <summary>The y of the centre of the start cell, in pixels.</summary>
    public double StartY
    {
        get { return (StartCell.Row + 0.5) * CellSize; }
    }

    /// <summary>The number of cells across.</summary>
    public int Columns { get; }

    /// <summary>The number of cells down.</summary>
    public int Rows { get; }

    /// <summary>The track's width in pixels.</summary>
    public double Width
    {
        get { return Columns * CellSize; }
    }

    /// <summary>The track's height in pixels.</summary>
    public double Height
    {
        get { return Rows * CellSize; }
    }

    /// <summary>Raw grid rows, top first.</summary>
    public IReadOnlyList<string> GridRows { get; }

    /// <summary>The cells of the start/finish line, in reading order.</summary>
    public IReadOnlyList<GridPosition> StartLineCells
    {
        get { return _startLine; }
    }

    /// <summary>How many checkpoints a lap has. Always at least 1.</summary>
    public int CheckpointCount
    {
        get { return _checkpoints.Length; }
    }

    /// <summary>The cells of one checkpoint, in reading order.</summary>
    /// <param name="number">The checkpoint number, from 1 to <see cref="CheckpointCount"/>.</param>
    public IReadOnlyList<GridPosition> CheckpointCells(int number)
    {
        if (number < 1 || number > _checkpoints.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(number), number, $"Checkpoint numbers on this track run from 1 to {_checkpoints.Length}.");
        }

        return _checkpoints[number - 1];
    }

    /// <summary>Cell type. Out of bounds is a wall.</summary>
    public TrackCell CellAt(int col, int row)
    {
        if (IsInside(col, row))
        {
            return TrackSymbols.Classify(_grid[row][col]);
        }
        else
        {
            return TrackCell.Wall;
        }
    }

    /// <summary>Checkpoint number (1-9), or 0.</summary>
    public int CheckpointAt(int col, int row)
    {
        if (IsInside(col, row))
        {
            return TrackSymbols.CheckpointNumber(_grid[row][col]);
        }
        else
        {
            return 0;
        }
    }

    /// <summary>True when the cell is a wall or lies outside the grid.</summary>
    public bool IsWall(int col, int row)
    {
        return CellAt(col, row) == TrackCell.Wall;
    }

    private bool IsInside(int col, int row)
    {
        return row >= 0 && row < Rows && col >= 0 && col < Columns;
    }
}
