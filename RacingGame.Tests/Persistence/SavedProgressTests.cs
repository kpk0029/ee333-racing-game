using RacingGame.Controller.Persistence;

namespace RacingGame.Tests.Persistence;

/// <summary>The record of progress that goes into and comes out of the progress file.</summary>
public class SavedProgressTests
{
    private static Dictionary<int, double> Times(params (int Level, double Seconds)[] times) =>
        times.ToDictionary(time => time.Level, time => time.Seconds);

    [Fact]
    public void Fresh_IsLevelOneUnlockedAndNothingFinished()
    {
        Assert.Equal(1, SavedProgress.Fresh.HighestUnlockedLevel);
        Assert.Empty(SavedProgress.Fresh.BestTimes);
        Assert.Null(SavedProgress.Fresh.BestTimeFor(1));
    }

    [Fact]
    public void Constructor_KeepsWhatItIsGiven()
    {
        var progress = new SavedProgress(3, Times((1, 61.25), (2, 48.5)));

        Assert.Equal(3, progress.HighestUnlockedLevel);
        Assert.Equal(2, progress.BestTimes.Count);
        Assert.Equal(61.25, progress.BestTimeFor(1));
        Assert.Equal(48.5, progress.BestTimeFor(2));
        Assert.Equal(48.5, progress.BestTimes[2]);
    }

    [Theory]
    [InlineData(3)] // unlocked but never finished
    [InlineData(4)] // still locked
    [InlineData(0)]
    [InlineData(99)]
    public void BestTimeFor_ALevelWithNoTime_IsNull(int levelNumber)
    {
        var progress = new SavedProgress(3, Times((1, 61.25), (2, 48.5)));

        Assert.Null(progress.BestTimeFor(levelNumber));
    }

    [Fact]
    public void BestTimes_AreListedInLevelOrder()
    {
        var progress = new SavedProgress(4, Times((3, 30.0), (1, 10.0), (2, 20.0)));

        Assert.Equal(new[] { 1, 2, 3 }, progress.BestTimes.Keys);
        Assert.Equal(new[] { 10.0, 20.0, 30.0 }, progress.BestTimes.Values);
    }

    [Fact]
    public void Constructor_CopiesTheBestTimes()
    {
        Dictionary<int, double> source = Times((1, 61.25));
        var progress = new SavedProgress(2, source);

        source[1] = 5.0;
        source[2] = 6.0;

        Assert.Equal(61.25, progress.BestTimeFor(1));
        Assert.Single(progress.BestTimes);
    }

    [Fact]
    public void Constructor_ABestTimeOnTheHighestUnlockedLevel_IsAllowed()
    {
        // The last level: finishing it earns nothing further, so it stays the highest.
        var progress = new SavedProgress(5, Times((5, 72.0)));

        Assert.Equal(72.0, progress.BestTimeFor(5));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_HighestUnlockedLevelBelowOne_Throws(int highestUnlockedLevel)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedProgress(highestUnlockedLevel, Times()));
    }

    [Fact]
    public void Constructor_NullBestTimes_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new SavedProgress(1, null!));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Constructor_BestTimeThatIsNotAPositiveNumber_Throws(double seconds)
    {
        Assert.Throws<ArgumentException>(() => new SavedProgress(2, Times((1, seconds))));
    }

    [Theory]
    [InlineData(3)] // one past the highest unlocked level
    [InlineData(0)]
    [InlineData(-2)]
    public void Constructor_BestTimeForALevelThatIsNotUnlocked_Throws(int levelNumber)
    {
        Assert.Throws<ArgumentException>(() => new SavedProgress(2, Times((levelNumber, 40.0))));
    }

    [Fact]
    public void ToJson_IsTheTextOfAProgressFile()
    {
        var progress = new SavedProgress(3, Times((2, 48.5), (1, 61.25)));

        const string expected =
            "{\n" +
            "  \"version\": 1,\n" +
            "  \"highestUnlockedLevel\": 3,\n" +
            "  \"bestTimes\": {\n" +
            "    \"1\": 61.25,\n" +
            "    \"2\": 48.5\n" +
            "  }\n" +
            "}\n";
        Assert.Equal(expected, progress.ToJson());
    }

    [Fact]
    public void ToJson_ForANewPlayer_HasNoBestTimes()
    {
        const string expected =
            "{\n" +
            "  \"version\": 1,\n" +
            "  \"highestUnlockedLevel\": 1,\n" +
            "  \"bestTimes\": {}\n" +
            "}\n";
        Assert.Equal(expected, SavedProgress.Fresh.ToJson());
    }
}
