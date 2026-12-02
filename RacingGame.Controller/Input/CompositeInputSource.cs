namespace RacingGame.Controller.Input;

/// <summary>
/// Combines input sources (e.g. keyboard + joystick).
/// </summary>
/// <remarks>
/// Throttle/brake use the max; steer uses whichever is furthest from center (first wins ties).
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

        // Defensive copy.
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
