using RacingGame.Controller.Input;

namespace RacingGame.Controller;

/// <summary>
/// State for one attempt at a level: countdown, clock, laps, input.
/// </summary>
/// <remarks>
/// Recreated on every start/restart so nothing leaks between attempts. Car state from M5
/// should go here too.
/// </remarks>
internal sealed class RaceAttempt
{
    /// <param name="level">Level being played.</param>
    /// <param name="countdownSteps">Countdown length in steps (0 = none).</param>
    /// <param name="timeLimitSteps">Time limit in whole steps.</param>
    public RaceAttempt(LevelSlot level, long countdownSteps, long timeLimitSteps)
    {
        Level = level;
        BestTimeAtStart = level.BestTimeSeconds;
        CountdownStepsLeft = countdownSteps;
        TimeLimitSteps = timeLimitSteps;
    }

    public LevelSlot Level { get; }

    /// <summary>Best time when this attempt started.</summary>
    public double? BestTimeAtStart { get; }

    /// <summary>Last allowed step; the race fails after this.</summary>
    public long TimeLimitSteps { get; }

    public long CountdownStepsLeft { get; set; }

    // Count whole steps so timing is exact and deterministic.
    public long RaceSteps { get; set; }

    public long RaceStepsAtLapStart { get; set; }

    public int LapsCompleted { get; set; }

    /// <summary>Input from the last step (steering smoothed).</summary>
    public ControlInput Input { get; set; } = ControlInput.None;

    public SteeringRamp Steering { get; } = new SteeringRamp();
}
