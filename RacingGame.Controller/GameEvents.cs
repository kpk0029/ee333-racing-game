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
    /// The race exactly as it stood at the change, for example the final time when
    /// <see cref="Current"/> is <see cref="GameState.Finished"/>.
    /// Null when no level is loaded (main menu and controls screen).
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

    /// <summary>The lap that was just completed, starting at 1.</summary>
    public int LapNumber { get; }

    /// <summary>Laps needed to finish the level.</summary>
    public int TotalLaps { get; }

    /// <summary>Time taken for this lap alone.</summary>
    public double LapSeconds { get; }

    /// <summary>Race time from the start to the end of this lap.</summary>
    public double TotalSeconds { get; }

    /// <summary>True when this lap finished the race.</summary>
    public bool IsFinalLap => LapNumber >= TotalLaps;
}

/// <summary>Data for <see cref="IGameController.Crashed"/>.</summary>
public sealed class CrashEventArgs : EventArgs
{
    public CrashEventArgs(double x, double y, bool restartRequired)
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
    /// True when the level's crash rule ends the attempt: the state is now
    /// <see cref="GameState.Crashed"/>. False when the car was only stopped at the wall
    /// and the race carries on.
    /// </summary>
    public bool RestartRequired { get; }
}

/// <summary>How serious a reported problem is.</summary>
public enum ErrorSeverity
{
    /// <summary>Worth a line in the status strip.</summary>
    Info,

    /// <summary>Something was refused or worked around; the game carries on.</summary>
    Warning,

    /// <summary>Something the player asked for could not be done.</summary>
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

    /// <summary>A sentence the view can show to the player as it is.</summary>
    public string Message { get; }

    /// <summary>The file the problem came from, when there is one (a track or the progress file).</summary>
    public string? SourceFile { get; }
}
