using RacingGame.Controller.Persistence;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Persistence;

/// <summary>Loader settings and the no-tunneling rule they feed.</summary>
public class TrackLoaderOptionsTests
{
    // 512 pixels per second at 1/16 s per step is exactly 32 pixels per step.
    private static readonly TrackLoaderOptions ThirtyTwoPerStep =
        new TrackLoaderOptions { MaxCarSpeed = 512.0, StepSeconds = 0.0625 };

    private static string TrackWithCellSize(string cellSize)
    {
        return new TrackFileBuilder().Set("cellSize", cellSize).Build();
    }

    [Fact]
    public void Defaults_AreThePlaceholderSpeedSixtyStepsASecondAndOneMebibyte()
    {
        var options = new TrackLoaderOptions();

        Assert.Equal(600.0, options.MaxCarSpeed);
        Assert.Equal(1.0 / 60.0, options.StepSeconds);
        Assert.Equal(1024L * 1024L, options.MaxFileBytes);
    }

    [Theory]
    [InlineData(0.0, 0.0625, 1024L)]
    [InlineData(-1.0, 0.0625, 1024L)]
    [InlineData(double.NaN, 0.0625, 1024L)]
    [InlineData(double.PositiveInfinity, 0.0625, 1024L)]
    [InlineData(512.0, 0.0, 1024L)]
    [InlineData(512.0, -0.5, 1024L)]
    [InlineData(512.0, double.NaN, 1024L)]
    [InlineData(512.0, 0.0625, 0L)]
    [InlineData(512.0, 0.0625, -1L)]
    public void UnusableOptions_AreRejected(double maxCarSpeed, double stepSeconds, long maxFileBytes)
    {
        var options = new TrackLoaderOptions
        {
            MaxCarSpeed = maxCarSpeed,
            StepSeconds = stepSeconds,
            MaxFileBytes = maxFileBytes,
        };

        // The same exception the game controller raises for a countdown that is out of range.
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrackLoader(options));
    }

    [Theory]
    [InlineData("32")]
    [InlineData("31.999")]
    [InlineData("16")]
    public void CellNoLargerThanOneStepAtTopSpeed_IsAnError(string cellSize)
    {
        var loader = new TrackLoader(ThirtyTwoPerStep);

        TrackValidationException error = Assert.Throws<TrackValidationException>(
            () => loader.Parse(TrackWithCellSize(cellSize), "test.json"));

        Assert.Equal("cellSize", error.Field);
        Assert.Contains("greater than 32", error.Reason);
    }

    [Theory]
    [InlineData("32.001")]
    [InlineData("64")]
    public void CellLargerThanOneStepAtTopSpeed_IsAccepted(string cellSize)
    {
        var loader = new TrackLoader(ThirtyTwoPerStep);

        TrackLoadResult result = loader.Parse(TrackWithCellSize(cellSize), "test.json");

        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void FasterCar_MakesTheSameFileFail()
    {
        string json = TrackWithCellSize("32");
        var slow = new TrackLoader(new TrackLoaderOptions { MaxCarSpeed = 600.0 });
        var fast = new TrackLoader(new TrackLoaderOptions { MaxCarSpeed = 4000.0 });

        Assert.Equal(32.0, slow.Parse(json, "test.json").Track.CellSize);
        TrackValidationException error = Assert.Throws<TrackValidationException>(() => fast.Parse(json, "test.json"));
        Assert.Equal("cellSize", error.Field);
    }

    [Fact]
    public void GridProblems_AreReportedBeforeTheNoTunnelingRule()
    {
        string json = new TrackFileBuilder().Set("cellSize", "4").SmallGridRow(1, "#.....1#").Build();

        TrackValidationException error = Assert.Throws<TrackValidationException>(
            () => new TrackLoader(ThirtyTwoPerStep).Parse(json, "test.json"));

        Assert.Equal("grid", error.Field);
    }
}
