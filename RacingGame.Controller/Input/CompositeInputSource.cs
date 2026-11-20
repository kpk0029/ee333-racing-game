namespace RacingGame.Controller.Input;

/// <summary>
/// Merges several input sources into one, so that any of them can drive the car
/// (for example keyboard and joystick at the same time).
/// </summary>
/// <remarks>
/// Throttle and brake take the largest value from any source. Steer takes the value
/// furthest from centre; on an exact tie the source listed first wins.
/// </remarks>
public sealed class CompositeInputSource : IInputSource
{
    private readonly IInputSource[] _sources;

    public CompositeInputSource(params IInputSource[] sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        foreach (IInputSource source in sources)
        {
            if (source is null)
            {
                throw new ArgumentException("An input source is null.", nameof(sources));
            }
        }

        // Copy, so later changes to the caller's array cannot affect this object.
        _sources = (IInputSource[])sources.Clone();
    }

    /// <inheritdoc />
    public ControlInput Poll()
    {
        float throttle = 0f;
        float brake = 0f;
        float steer = 0f;

        foreach (IInputSource source in _sources)
        {
            ControlInput input = source.Poll();

            throttle = Math.Max(throttle, input.Throttle);
            brake = Math.Max(brake, input.Brake);

            if (Math.Abs(input.Steer) > Math.Abs(steer))
            {
                steer = input.Steer;
            }
        }

        return new ControlInput(throttle, brake, steer);
    }
}
