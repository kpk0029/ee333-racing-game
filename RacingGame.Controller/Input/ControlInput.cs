namespace RacingGame.Controller.Input;

/// <summary>
/// One sample of driving input, already normalised.
/// </summary>
/// <remarks>
/// Floats so an analog joystick can plug in later (keyboard is just 0/1). Values are
/// clamped and NaN becomes 0.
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
    public static ControlInput None
    {
        get { return default; }
    }

    /// <summary>True when throttle, brake and steer are all zero.</summary>
    public bool IsNeutral
    {
        get { return Throttle == 0f && Brake == 0f && Steer == 0f; }
    }

    /// <summary>Returns a copy with a different steer value (clamped like the constructor).</summary>
    public ControlInput WithSteer(float steer)
    {
        return new ControlInput(Throttle, Brake, steer);
    }

    private static float Clamp(float value, float min, float max)
    {
        if (float.IsNaN(value))
        {
            return 0f;
        }
        else
        {
            return Math.Clamp(value, min, max);
        }
    }
}
