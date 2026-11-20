namespace RacingGame.Controller.Persistence;

/// <summary>What a wall hit does on a track. A track file names one of these in <c>crashPolicy</c>.</summary>
public enum CrashRule
{
    /// <summary>A wall hit ends the attempt and the level restarts.</summary>
    RestartOnCrash = 0,

    /// <summary>A wall hit stops the car and the race carries on.</summary>
    StopAtWall,
}
