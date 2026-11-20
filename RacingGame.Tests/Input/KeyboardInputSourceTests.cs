using RacingGame.Controller.Input;

namespace RacingGame.Tests.Input;

public class KeyboardInputSourceTests
{
    [Fact]
    public void Poll_NothingHeld_IsNeutral()
    {
        var keyboard = new KeyboardInputSource();

        Assert.True(keyboard.Poll().IsNeutral);
    }

    [Fact]
    public void Poll_WHeld_IsFullThrottle()
    {
        var keyboard = new KeyboardInputSource();

        keyboard.KeyDown(InputKey.W);

        Assert.Equal(new ControlInput(1f, 0f, 0f), keyboard.Poll());
    }

    [Fact]
    public void Poll_SHeld_IsFullBrake()
    {
        var keyboard = new KeyboardInputSource();

        keyboard.KeyDown(InputKey.S);

        Assert.Equal(new ControlInput(0f, 1f, 0f), keyboard.Poll());
    }

    [Theory]
    [InlineData(InputKey.A, -1f)]
    [InlineData(InputKey.D, 1f)]
    public void Poll_SteerKeyHeld_SteersThatWay(InputKey key, float expectedSteer)
    {
        var keyboard = new KeyboardInputSource();

        keyboard.KeyDown(key);

        Assert.Equal(expectedSteer, keyboard.Poll().Steer);
    }

    [Fact]
    public void Poll_LeftAndRightHeld_SteerCancelsOut()
    {
        var keyboard = new KeyboardInputSource();

        keyboard.KeyDown(InputKey.A);
        keyboard.KeyDown(InputKey.D);

        Assert.Equal(0f, keyboard.Poll().Steer);
    }

    [Fact]
    public void Poll_ThrottleAndSteerHeld_ReportsBoth()
    {
        var keyboard = new KeyboardInputSource();

        keyboard.KeyDown(InputKey.W);
        keyboard.KeyDown(InputKey.D);

        Assert.Equal(new ControlInput(1f, 0f, 1f), keyboard.Poll());
    }

    [Fact]
    public void KeyDown_AutoRepeat_ChangesNothingExtra()
    {
        var keyboard = new KeyboardInputSource();

        bool first = keyboard.KeyDown(InputKey.W);
        bool repeat1 = keyboard.KeyDown(InputKey.W);
        bool repeat2 = keyboard.KeyDown(InputKey.W);

        Assert.True(first);
        Assert.False(repeat1);
        Assert.False(repeat2);
        Assert.Equal(1f, keyboard.Poll().Throttle);

        // One key-up releases it, no matter how many repeats arrived.
        Assert.True(keyboard.KeyUp(InputKey.W));
        Assert.True(keyboard.Poll().IsNeutral);
    }

    [Fact]
    public void KeyDown_PauseKey_IsFreshOncePerPressAndDoesNotDrive()
    {
        var keyboard = new KeyboardInputSource();

        Assert.True(keyboard.KeyDown(InputKey.Escape));
        Assert.False(keyboard.KeyDown(InputKey.Escape));
        Assert.True(keyboard.Poll().IsNeutral);

        keyboard.KeyUp(InputKey.Escape);

        Assert.True(keyboard.KeyDown(InputKey.Escape));
    }

    [Fact]
    public void KeyDown_UnboundKey_IsIgnored()
    {
        var keyboard = new KeyboardInputSource();

        bool pressed = keyboard.KeyDown(InputKey.Up);

        Assert.False(pressed);
        Assert.False(keyboard.IsHeld(InputKey.Up));
        Assert.True(keyboard.Poll().IsNeutral);
    }

    [Fact]
    public void KeyUp_KeyNotHeld_ReturnsFalse()
    {
        var keyboard = new KeyboardInputSource();

        Assert.False(keyboard.KeyUp(InputKey.W));
    }

    [Fact]
    public void ReleaseAll_ZeroesTheInput()
    {
        var keyboard = new KeyboardInputSource();
        keyboard.KeyDown(InputKey.W);
        keyboard.KeyDown(InputKey.D);

        keyboard.ReleaseAll();

        Assert.True(keyboard.Poll().IsNeutral);
        Assert.False(keyboard.IsHeld(InputKey.W));
        Assert.False(keyboard.IsHeld(InputKey.D));
    }

    [Fact]
    public void Constructor_NoBindings_UsesWasd()
    {
        var keyboard = new KeyboardInputSource();

        Assert.Same(InputBindings.Wasd, keyboard.Bindings);
    }

    [Fact]
    public void Poll_ArrowBindings_ArrowsDriveAndWasdDoesNot()
    {
        var keyboard = new KeyboardInputSource(InputBindings.Arrows);

        keyboard.KeyDown(InputKey.W);
        Assert.True(keyboard.Poll().IsNeutral);

        keyboard.KeyDown(InputKey.Up);
        keyboard.KeyDown(InputKey.Left);
        Assert.Equal(new ControlInput(1f, 0f, -1f), keyboard.Poll());
    }
}
