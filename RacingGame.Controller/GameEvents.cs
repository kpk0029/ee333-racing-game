namespace RacingGame.Controller;

/// <summary>Data for <see cref="IGameController.StateChanged"/>.</summary>
public sealed class GameStateChangedEventArgs : EventArgs
{
    public GameStateChangedEventArgs(GameState previous, GameState current, RaceSnapshot? snapshot)
    {
        Previous = previous;
        Current = current;
        Snapshot = snapshot;
    }

    /// <summary>The state the game just left.</summary>
    public GameState Previous { get; }

    /// <summary>The state the game is in now.</summary>
    public GameState Current { get; }

    /// <summary>
    /// Race snapshot at the moment of the change (e.g. final time on Finished).
    /// Null when no level is loaded.
    /// </summary>
    public RaceSnapshot? Snapshot { get; }
}

/// <summary>Data for <see cref="IGameController.FrameReady"/>.</summary>
public sealed class RaceFrameEventArgs : EventArgs
{
    public RaceFrameEventArgs(RaceSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Snapshot = snapshot;
    }

    /// <summary>The frame to draw.</summary>
    public RaceSnapshot Snapshot { get; }
}

/// <summary>Data for <see cref="IGameController.LapCompleted"/>.</summary>
public sealed class LapCompletedEventArgs : EventArgs
{
    public LapCompletedEventArgs(int lapNumber, int totalLaps, double lapSeconds, double totalSeconds)
    {
        LapNumber = lapNumber;
        TotalLaps = totalLaps;
        LapSeconds = lapSeconds;
        TotalSeconds = totalSeconds;
    }

    /// <summary>Lap just completed (1-based).</summary>
    public int LapNumber { get; }

    /// <summary>Laps needed to finish the level.</summary>
    public int TotalLaps { get; }

    /// <summary>Time for this lap.</summary>
    public double LapSeconds { get; }

    /// <summary>Total race time at the end of this lap.</summary>
    public double TotalSeconds { get; }

    /// <summary>True if this was the final lap.</summary>
    public bool IsFinalLap
    {
        get { return LapNumber >= TotalLaps; }
    }
}

/// <summary>Data for <see cref="IGameController.WallHit"/>.</summary>
public sealed class WallHitEventArgs : EventArgs
{
    public WallHitEventArgs(double x, double y, bool restartRequired)
    {
        X = x;
        Y = y;
        RestartRequired = restartRequired;
    }

    /// <summary>Car centre at the moment of the hit, x.</summary>
    public double X { get; }

    /// <summary>Car centre at the moment of the hit, y.</summary>
    public double Y { get; }

    /// <summary>
    /// True if the crash ended the attempt (state is now Crashed). False if the car just
    /// stopped and the race continues.
    /// </summary>
    public bool RestartRequired { get; }
}

/// <summary>How serious a reported problem is.</summary>
public enum ErrorSeverity
{
    /// <summary>Non-fatal; the game continues.</summary>
    Warning,

    /// <summary>The requested action failed.</summary>
    Error,
}

/// <summary>Data for <see cref="IGameController.ErrorOccurred"/>.</summary>
public sealed class ControllerErrorEventArgs : EventArgs
{
    public ControllerErrorEventArgs(ErrorSeverity severity, string message, string? sourceFile = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        Severity = severity;
        Message = message;
        SourceFile = sourceFile;
    }

    public ErrorSeverity Severity { get; }

    /// <summary>Display-ready message.</summary>
    public string Message { get; }

    /// <summary>Related file name, if any.</summary>
    public string? SourceFile { get; }
}
