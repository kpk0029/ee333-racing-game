using RacingGame.Controller.Input;

namespace RacingGame.Controller;

/// <summary>
/// Everything the view needs to draw one frame of a race. It is a read-only copy, so the
/// view can keep it, draw from it and never change the game by accident.
/// </summary>
/// <remarks>
/// Units: positions in track pixels with y growing downward, speed in pixels per second,
/// times in seconds, heading in radians with 0 facing right and positive turning clockwise
/// on screen.
/// </remarks>
public sealed record RaceSnapshot
{
    /// <summary>The game state at the moment this snapshot was taken.</summary>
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

    /// <summary>
    /// The driving input used for the latest step, with steering already smoothed.
    /// Handy for a pedal or wheel indicator, and for checking that keys arrive.
    /// </summary>
    public ControlInput Input { get; init; }

    /// <summary>Race time so far. Stands still in every state except <see cref="GameState.Racing"/>.</summary>
    public double ElapsedSeconds { get; init; }

    /// <summary>The level's time limit.</summary>
    public required double TimeLimitSeconds { get; init; }

    /// <summary>
    /// Time left on the 3-2-1, or 0 once the race has started.
    /// Round up to get the number to show: 2.4 displays as 3.
    /// </summary>
    public double CountdownSecondsRemaining { get; init; }

    /// <summary>The lap being driven, from 1 to <see cref="TotalLaps"/>.</summary>
    public required int CurrentLap { get; init; }

    /// <summary>Laps needed to finish the level.</summary>
    public required int TotalLaps { get; init; }

    /// <summary>
    /// Best finishing time on record when this attempt started, or null if the level had
    /// never been finished. In <see cref="GameState.Finished"/>, an
    /// <see cref="ElapsedSeconds"/> below this value (or a null here) means a new record.
    /// </summary>
    public double? BestTimeSeconds { get; init; }

    /// <summary><see cref="CarHeadingRadians"/> in degrees, the unit Graphics.RotateTransform takes.</summary>
    public double CarHeadingDegrees => CarHeadingRadians * (180.0 / Math.PI);

    /// <summary>Time left before the limit. Never negative.</summary>
    public double RemainingSeconds => Math.Max(0.0, TimeLimitSeconds - ElapsedSeconds);
}
