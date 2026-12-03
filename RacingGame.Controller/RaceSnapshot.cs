using RacingGame.Controller.Input;

namespace RacingGame.Controller;

/// <summary>Read-only data for drawing one frame.</summary>
/// <remarks>
/// Units: pixels (y down), px/s, seconds, radians (0 = right, positive = clockwise).
/// </remarks>
public sealed record RaceSnapshot
{
    /// <summary>State when the snapshot was taken.</summary>
    public required GameState State { get; init; }

    /// <summary>Number of the loaded level, starting at 1.</summary>
    public required int LevelNumber { get; init; }

    /// <summary>Car centre, x.</summary>
    public double CarX { get; init; }

    /// <summary>Car centre, y.</summary>
    public double CarY { get; init; }

    /// <summary>Direction the car points, in radians. See <see cref="CarHeadingDegrees"/> for drawing.</summary>
    public double CarHeadingRadians { get; init; }

    /// <summary>Signed speed: negative while reversing.</summary>
    public double CarSpeed { get; init; }

    /// <summary>Input from the last step (steering smoothed). Useful for a HUD/debug.</summary>
    public ControlInput Input { get; init; }

    /// <summary>Race time. Only advances while Racing.</summary>
    public double ElapsedSeconds { get; init; }

    /// <summary>The level's time limit.</summary>
    public required double TimeLimitSeconds { get; init; }

    /// <summary>Countdown time left, 0 once racing. Round up for display (2.4 -> 3).</summary>
    public double CountdownSecondsRemaining { get; init; }

    /// <summary>The lap being driven, from 1 to <see cref="TotalLaps"/>.</summary>
    public required int CurrentLap { get; init; }

    /// <summary>Laps needed to finish the level.</summary>
    public required int TotalLaps { get; init; }

    /// <summary>Best time when the attempt started, or null. Beat it in Finished = new record.</summary>
    public double? BestTimeSeconds { get; init; }

    /// <summary>Heading in degrees (for Graphics.RotateTransform).</summary>
    public double CarHeadingDegrees
    {
        get { return CarHeadingRadians * (180.0 / Math.PI); }
    }

    /// <summary>Time left before the limit. Never negative.</summary>
    public double RemainingSeconds
    {
        get { return Math.Max(0.0, TimeLimitSeconds - ElapsedSeconds); }
    }
}
