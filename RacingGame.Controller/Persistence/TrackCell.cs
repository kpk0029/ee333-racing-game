namespace RacingGame.Controller.Persistence;

/// <summary>What one grid cell of a track is.</summary>
public enum TrackCell
{
    /// <summary>A rail. Written <c>#</c> in a track file. Everything outside the grid is also a wall.</summary>
    Wall = 0,

    /// <summary>Plain road. Written <c>.</c> in a track file.</summary>
    Road,

    /// <summary>Part of the start/finish line. Written <c>S</c> in a track file.</summary>
    StartLine,

    /// <summary>Part of a checkpoint. Written <c>1</c> to <c>9</c> in a track file.</summary>
    Checkpoint,
}
