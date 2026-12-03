using RacingGame.Controller;

namespace RacingGame.Tests;

public class RaceSnapshotTests
{
    private static RaceSnapshot Snapshot(double elapsedSeconds = 0.0, double carHeading = 0.0)
    {
        return new RaceSnapshot
        {
            State = GameState.Racing,
            LevelNumber = 1,
            TimeLimitSeconds = 90.0,
            CurrentLap = 1,
            TotalLaps = 3,
            ElapsedSeconds = elapsedSeconds,
            CarHeadingRadians = carHeading,
        };
    }

    [Fact]
    public void RemainingSeconds_IsLimitMinusElapsed()
    {
        Assert.Equal(60.0, Snapshot(elapsedSeconds: 30.0).RemainingSeconds, 9);
    }

    [Fact]
    public void RemainingSeconds_PastTheLimit_IsZeroNotNegative()
    {
        Assert.Equal(0.0, Snapshot(elapsedSeconds: 90.5).RemainingSeconds);
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(Math.PI / 2, 90.0)]
    [InlineData(Math.PI, 180.0)]
    [InlineData(-Math.PI / 2, -90.0)]
    public void CarHeadingDegrees_ConvertsFromRadians(double radians, double degrees)
    {
        Assert.Equal(degrees, Snapshot(carHeading: radians).CarHeadingDegrees, 9);
    }

    [Fact]
    public void Snapshots_WithTheSameValues_AreEqual()
    {
        Assert.Equal(Snapshot(elapsedSeconds: 12.5), Snapshot(elapsedSeconds: 12.5));
        Assert.NotEqual(Snapshot(elapsedSeconds: 12.5), Snapshot(elapsedSeconds: 12.6));
    }
}
