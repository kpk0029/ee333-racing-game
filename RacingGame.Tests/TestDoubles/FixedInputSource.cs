using RacingGame.Controller.Input;

namespace RacingGame.Tests.TestDoubles;

/// <summary>An input source that always reports the value it was given. Stands in for a joystick.</summary>
public sealed class FixedInputSource : IInputSource
{
    public FixedInputSource(float throttle, float brake, float steer)
    {
        Value = new ControlInput(throttle, brake, steer);
    }

    public ControlInput Value { get; set; }

    public ControlInput Poll()
    {
        return Value;
    }
}
