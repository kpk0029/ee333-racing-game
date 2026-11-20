using RacingGame.Controller.Input;

namespace RacingGame.Tests.Input;

public class SteeringRampTests
{
    private const double Step = 1.0 / 60.0;

    [Fact]
    public void Value_StartsAtCentre()
    {
        Assert.Equal(0f, new SteeringRamp().Value);
    }

    [Fact]
    public void Step_MovesTowardTargetAtTheRate()
    {
        var ramp = new SteeringRamp(ratePerSecond: 5f);

        float value = ramp.Step(target: 1f, deltaSeconds: 0.1);

        Assert.Equal(0.5, value, 5);
        Assert.Equal(value, ramp.Value);
    }

    [Fact]
    public void Step_FullLockTakesOneOverRateSeconds()
    {
        var ramp = new SteeringRamp(ratePerSecond: 5f);

        // 0.2 s at 60 steps per second.
        for (int i = 0; i < 12; i++)
        {
            ramp.Step(1f, Step);
        }

        Assert.InRange(ramp.Value, 0.999f, 1f);

        ramp.Step(1f, Step);

        Assert.Equal(1f, ramp.Value);
    }

    [Fact]
    public void Step_NeverOvershootsTheTarget()
    {
        var ramp = new SteeringRamp(ratePerSecond: 5f);

        for (int i = 0; i < 600; i++)
        {
            float value = ramp.Step(1f, Step);
            Assert.InRange(value, 0f, 1f);
        }

        Assert.Equal(1f, ramp.Value);
    }

    [Fact]
    public void Step_KeyReleased_ReturnsExactlyToCentre()
    {
        var ramp = new SteeringRamp(ratePerSecond: 5f);
        ramp.Step(1f, 1.0);
        Assert.Equal(1f, ramp.Value);

        for (int i = 0; i < 20; i++)
        {
            ramp.Step(0f, Step);
        }

        Assert.Equal(0f, ramp.Value);
    }

    [Fact]
    public void Step_OppositeLock_PassesThroughCentre()
    {
        var ramp = new SteeringRamp(ratePerSecond: 5f);
        ramp.Step(1f, 1.0);

        // Half of the 0.4 s it takes to go from +1 to -1.
        for (int i = 0; i < 12; i++)
        {
            ramp.Step(-1f, Step);
        }

        Assert.InRange(ramp.Value, -0.001f, 0.001f);

        for (int i = 0; i < 13; i++)
        {
            ramp.Step(-1f, Step);
        }

        Assert.Equal(-1f, ramp.Value);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    public void Step_NoTimePassed_LeavesValueUnchanged(double deltaSeconds)
    {
        var ramp = new SteeringRamp();
        ramp.Step(1f, 0.05);
        float before = ramp.Value;

        float after = ramp.Step(1f, deltaSeconds);

        Assert.Equal(before, after);
    }

    [Theory]
    [InlineData(5f, 1f)]
    [InlineData(-5f, -1f)]
    [InlineData(float.NaN, 0f)]
    public void Step_TargetOutOfRange_IsClamped(float target, float expected)
    {
        var ramp = new SteeringRamp();

        ramp.Step(target, 10.0);

        Assert.Equal(expected, ramp.Value);
    }

    [Fact]
    public void Reset_SnapsToCentre()
    {
        var ramp = new SteeringRamp();
        ramp.Step(1f, 1.0);

        ramp.Reset();

        Assert.Equal(0f, ramp.Value);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Constructor_RateNotPositiveAndFinite_Throws(float rate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SteeringRamp(rate));
    }
}
