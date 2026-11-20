namespace RacingGame.Controller.Input;

/// <summary>
/// One sample of driving input, already normalised.
/// </summary>
/// <remarks>
/// Values are floats, not booleans, so an analog joystick fits later without changing
/// any game rule. The keyboard is the special case where every value is 0 or 1.
/// Out-of-range values are clamped and NaN becomes 0, so a bad sample from any
/// source can never reach the physics.
/// </remarks>
public readonly record struct ControlInput
{
    public ControlInput(float throttle, float brake, float steer)
    {
        Throttle = Clamp(throttle, 0f, 1f);
        Brake = Clamp(brake, 0f, 1f);
        Steer = Clamp(steer, -1f, 1f);
    }

    /// <summary>0 (released) to 1 (full throttle).</summary>
    public float Throttle { get; }

    /// <summary>0 (released) to 1 (full brake, then reverse).</summary>
    public float Brake { get; }

    /// <summary>-1 (full left) to 1 (full right).</summary>
    public float Steer { get; }

    /// <summary>Nothing pressed.</summary>
    public static ControlInput None => default;

    /// <summary>True when throttle, brake and steer are all zero.</summary>
    public bool IsNeutral => Throttle == 0f && Brake == 0f && Steer == 0f;

    /// <summary>Returns a copy with a different steer value (clamped like the constructor).</summary>
    public ControlInput WithSteer(float steer) => new(Throttle, Brake, steer);

    private static float Clamp(float value, float min, float max) =>
        float.IsNaN(value) ? 0f : Math.Clamp(value, min, max);
}
