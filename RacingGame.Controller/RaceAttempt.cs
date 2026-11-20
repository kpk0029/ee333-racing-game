using RacingGame.Controller.Input;

namespace RacingGame.Controller;

/// <summary>
/// Everything that belongs to one attempt at a level: the countdown, the race clock, the laps
/// and the driving input.
/// </summary>
/// <remarks>
/// A new one is made every time a level starts or restarts, so nothing from the attempt
/// before can be left behind by mistake. What milestone 5 adds for the car (where it is, how
/// fast it is going, which checkpoint comes next) belongs here for the same reason.
/// </remarks>
internal sealed class RaceAttempt
{
    /// <param name="level">The level being attempted.</param>
    /// <param name="countdownSteps">How many steps the countdown lasts. Zero means there is none.</param>
    /// <param name="timeLimitSteps">How many whole steps fit inside the level's time limit.</param>
    public RaceAttempt(LevelSlot level, long countdownSteps, long timeLimitSteps)
    {
        Level = level;
        BestTimeAtStart = level.BestTimeSeconds;
        CountdownStepsLeft = countdownSteps;
        TimeLimitSteps = timeLimitSteps;
    }

    public LevelSlot Level { get; }

    /// <summary>The record when this attempt started, which this attempt may go on to beat.</summary>
    public double? BestTimeAtStart { get; }

    /// <summary>The race fails on the first step past this one.</summary>
    public long TimeLimitSteps { get; }

    public long CountdownStepsLeft { get; set; }

    // Time is counted in whole steps, so pausing freezes the clock exactly and the same
    // inputs always give the same race time.
    public long RaceSteps { get; set; }

    public long RaceStepsAtLapStart { get; set; }

    public int LapsCompleted { get; set; }

    /// <summary>The driving input used for the latest step, with steering already smoothed.</summary>
    public ControlInput Input { get; set; } = ControlInput.None;

    public SteeringRamp Steering { get; } = new();
}
