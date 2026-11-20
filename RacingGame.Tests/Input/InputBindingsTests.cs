using RacingGame.Controller.Input;

namespace RacingGame.Tests.Input;

public class InputBindingsTests
{
    [Theory]
    [InlineData(InputKey.W, InputAction.Accelerate)]
    [InlineData(InputKey.S, InputAction.Brake)]
    [InlineData(InputKey.A, InputAction.SteerLeft)]
    [InlineData(InputKey.D, InputAction.SteerRight)]
    [InlineData(InputKey.Escape, InputAction.Pause)]
    [InlineData(InputKey.Enter, InputAction.Confirm)]
    [InlineData(InputKey.Space, InputAction.Confirm)]
    public void Wasd_MapsKeyToAction(InputKey key, InputAction expected)
    {
        bool found = InputBindings.Wasd.TryGetAction(key, out InputAction action);

        Assert.True(found);
        Assert.Equal(expected, action);
    }

    [Theory]
    [InlineData(InputKey.Up)]
    [InlineData(InputKey.Down)]
    [InlineData(InputKey.Left)]
    [InlineData(InputKey.Right)]
    [InlineData(InputKey.None)]
    public void Wasd_DoesNotBindOtherKeys(InputKey key)
    {
        Assert.False(InputBindings.Wasd.IsBound(key));
        Assert.False(InputBindings.Wasd.TryGetAction(key, out _));
    }

    [Theory]
    [InlineData(InputKey.Up, InputAction.Accelerate)]
    [InlineData(InputKey.Down, InputAction.Brake)]
    [InlineData(InputKey.Left, InputAction.SteerLeft)]
    [InlineData(InputKey.Right, InputAction.SteerRight)]
    public void Arrows_MapsKeyToAction(InputKey key, InputAction expected)
    {
        bool found = InputBindings.Arrows.TryGetAction(key, out InputAction action);

        Assert.True(found);
        Assert.Equal(expected, action);
    }

    [Fact]
    public void Constructor_SameKeyTwice_Throws()
    {
        Assert.Throws<ArgumentException>(() => new InputBindings(
            (InputKey.W, InputAction.Accelerate),
            (InputKey.W, InputAction.Brake)));
    }

    [Fact]
    public void Constructor_NoneKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => new InputBindings(
            (InputKey.None, InputAction.Accelerate)));
    }

    [Fact]
    public void Constructor_UndefinedKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => new InputBindings(
            ((InputKey)999, InputAction.Accelerate)));
    }

    [Fact]
    public void Count_IsNumberOfBoundKeys()
    {
        Assert.Equal(7, InputBindings.Wasd.Count);
        Assert.Equal(4, InputBindings.Arrows.Count);
    }
}
