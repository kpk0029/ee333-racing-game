using RacingGame.Controller.Input;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Input;

public class CompositeInputSourceTests
{
    [Fact]
    public void Poll_NoSources_IsNeutral()
    {
        var composite = new CompositeInputSource();

        Assert.True(composite.Poll().IsNeutral);
    }

    [Fact]
    public void Poll_TakesLargestThrottleAndBrake()
    {
        var composite = new CompositeInputSource(
            new FixedInputSource(throttle: 0.3f, brake: 0.9f, steer: 0f),
            new FixedInputSource(throttle: 0.8f, brake: 0.1f, steer: 0f));

        ControlInput input = composite.Poll();

        Assert.Equal(0.8f, input.Throttle);
        Assert.Equal(0.9f, input.Brake);
    }

    [Fact]
    public void Poll_SteerFurthestFromCentreWins()
    {
        var composite = new CompositeInputSource(
            new FixedInputSource(0f, 0f, steer: 0.2f),
            new FixedInputSource(0f, 0f, steer: -0.7f));

        Assert.Equal(-0.7f, composite.Poll().Steer);
    }

    [Fact]
    public void Poll_SteerTie_FirstSourceWins()
    {
        var composite = new CompositeInputSource(
            new FixedInputSource(0f, 0f, steer: 1f),
            new FixedInputSource(0f, 0f, steer: -1f));

        Assert.Equal(1f, composite.Poll().Steer);
    }

    [Fact]
    public void Poll_KeyboardAndSecondSource_EitherOneDrives()
    {
        var keyboard = new KeyboardInputSource();
        var joystick = new FixedInputSource(0f, 0f, 0f);
        var composite = new CompositeInputSource(keyboard, joystick);

        keyboard.KeyDown(InputKey.W);
        Assert.Equal(1f, composite.Poll().Throttle);

        keyboard.ReleaseAll();
        joystick.Value = new ControlInput(0.6f, 0f, 0.4f);
        Assert.Equal(new ControlInput(0.6f, 0f, 0.4f), composite.Poll());
    }

    [Fact]
    public void Constructor_NullSource_Throws()
    {
        Assert.Throws<ArgumentException>(() => new CompositeInputSource(new KeyboardInputSource(), null!));
    }
}
