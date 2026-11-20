using RacingGame.Controller.Input;

namespace RacingGame.Tests.Input;

public class ControlInputTests
{
    [Fact]
    public void None_IsNeutral()
    {
        Assert.True(ControlInput.None.IsNeutral);
        Assert.Equal(0f, ControlInput.None.Throttle);
        Assert.Equal(0f, ControlInput.None.Brake);
        Assert.Equal(0f, ControlInput.None.Steer);
    }

    [Theory]
    [InlineData(0.5f, 0.5f)]
    [InlineData(2f, 1f)]
    [InlineData(-1f, 0f)]
    [InlineData(float.NaN, 0f)]
    public void Constructor_ClampsThrottleAndBrakeToZeroToOne(float given, float expected)
    {
        var input = new ControlInput(given, given, 0f);

        Assert.Equal(expected, input.Throttle);
        Assert.Equal(expected, input.Brake);
    }

    [Theory]
    [InlineData(0.25f, 0.25f)]
    [InlineData(-0.25f, -0.25f)]
    [InlineData(5f, 1f)]
    [InlineData(-5f, -1f)]
    [InlineData(float.NaN, 0f)]
    public void Constructor_ClampsSteerToMinusOneToOne(float given, float expected)
    {
        var input = new ControlInput(0f, 0f, given);

        Assert.Equal(expected, input.Steer);
    }

    [Fact]
    public void WithSteer_ChangesOnlySteer()
    {
        var input = new ControlInput(1f, 0.5f, 0f);

        ControlInput changed = input.WithSteer(-0.75f);

        Assert.Equal(1f, changed.Throttle);
        Assert.Equal(0.5f, changed.Brake);
        Assert.Equal(-0.75f, changed.Steer);
    }

    [Fact]
    public void Equality_ComparesValues()
    {
        Assert.Equal(new ControlInput(1f, 0f, -1f), new ControlInput(1f, 0f, -1f));
        Assert.False(new ControlInput(1f, 0f, -1f).IsNeutral);
    }
}
