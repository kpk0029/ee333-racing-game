namespace RacingGame.Controller.Input;

/// <summary>
/// Rate-limits steering so A/D ramps smoothly instead of snapping to full lock.
/// </summary>
/// <remarks>
/// S = S + clamp(target - S, -r*dt, r*dt), r = <see cref="RatePerSecond"/>. Called once per
/// step before physics.
/// </remarks>
public sealed class SteeringRamp
{
    /// <summary>Default: center to full lock in 0.2 s (tunable).</summary>
    public const float DefaultRatePerSecond = 5f;

    /// <param name="ratePerSecond">Max change per second (&gt; 0).</param>
    public SteeringRamp(float ratePerSecond = DefaultRatePerSecond)
    {
        if (!(ratePerSecond > 0f) || float.IsInfinity(ratePerSecond))
        {
            throw new ArgumentOutOfRangeException(
                nameof(ratePerSecond), ratePerSecond, "The steer rate must be a positive, finite number.");
        }

        RatePerSecond = ratePerSecond;
    }

    /// <summary>Max steer change per second.</summary>
    public float RatePerSecond { get; }

    /// <summary>Smoothed steer value, -1 to 1.</summary>
    public float Value { get; private set; }

    /// <summary>
    /// Moves toward <paramref name="target"/> by one step.
    /// </summary>
    /// <param name="target">Target steer, -1 to 1.</param>
    /// <param name="deltaSeconds">Step length. No change if &lt;= 0 or NaN.</param>
    /// <returns>New value.</returns>
    public float Step(float target, double deltaSeconds)
    {
        if (!(deltaSeconds > 0.0))
        {
            return Value;
        }

        if (float.IsNaN(target))
        {
            target = 0f;
        }
        else
        {
            target = Math.Clamp(target, -1f, 1f);
        }

        float maxChange = (float)(RatePerSecond * deltaSeconds);
        float difference = target - Value;

        // Snap to target when in reach to avoid overshoot/rounding drift.
        if (Math.Abs(difference) <= maxChange)
        {
            Value = target;
        }
        else
        {
            Value = Value + (Math.Sign(difference) * maxChange);
        }

        return Value;
    }

    /// <summary>Resets to center.</summary>
    public void Reset()
    {
        Value = 0f;
    }
}
