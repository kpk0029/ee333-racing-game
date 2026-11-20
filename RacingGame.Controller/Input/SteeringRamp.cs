namespace RacingGame.Controller.Input;

/// <summary>
/// Moves the steer value toward its target at a limited rate, so tapping A or D
/// turns the wheel smoothly instead of snapping from 0 to full lock.
/// </summary>
/// <remarks>
/// Each step: S = S + clamp(target - S, -r * dt, +r * dt), where r is
/// <see cref="RatePerSecond"/>. The game loop calls <see cref="Step"/> once per fixed step,
/// before the physics.
/// </remarks>
public sealed class SteeringRamp
{
    /// <summary>Default rate: centre to full lock in 0.2 s. A tuning number, not a rule.</summary>
    public const float DefaultRatePerSecond = 5f;

    /// <param name="ratePerSecond">How far the steer value may move per second. Must be positive.</param>
    public SteeringRamp(float ratePerSecond = DefaultRatePerSecond)
    {
        if (!(ratePerSecond > 0f) || float.IsInfinity(ratePerSecond))
        {
            throw new ArgumentOutOfRangeException(
                nameof(ratePerSecond), ratePerSecond, "The steer rate must be a positive, finite number.");
        }

        RatePerSecond = ratePerSecond;
    }

    /// <summary>Largest change in steer per second.</summary>
    public float RatePerSecond { get; }

    /// <summary>The current, smoothed steer value, from -1 to 1.</summary>
    public float Value { get; private set; }

    /// <summary>
    /// Advances the smoothed value toward <paramref name="target"/> by one time step.
    /// </summary>
    /// <param name="target">Where the driver wants the wheel, from -1 to 1.</param>
    /// <param name="deltaSeconds">Length of the step. Zero, negative or NaN leaves the value unchanged.</param>
    /// <returns>The new smoothed value.</returns>
    public float Step(float target, double deltaSeconds)
    {
        if (!(deltaSeconds > 0.0))
        {
            return Value;
        }

        target = float.IsNaN(target) ? 0f : Math.Clamp(target, -1f, 1f);

        float maxChange = (float)(RatePerSecond * deltaSeconds);
        float difference = target - Value;

        // Land exactly on the target when it is within reach, so the value
        // never overshoots and never hovers a rounding error away from it.
        Value = Math.Abs(difference) <= maxChange
            ? target
            : Value + (Math.Sign(difference) * maxChange);

        return Value;
    }

    /// <summary>Snaps the wheel back to centre, for example when a level restarts.</summary>
    public void Reset() => Value = 0f;
}
