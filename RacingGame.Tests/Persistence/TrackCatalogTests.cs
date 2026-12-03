using RacingGame.Controller.Persistence;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Persistence;

/// <summary>Loading every level's track file in one go.</summary>
public sealed class TrackCatalogTests : IDisposable
{
    private const int Levels = 5;

    private readonly TempFolder _folder = new TempFolder();

    private string Tracks
    {
        get { return _folder.FullPath; }
    }

    public void Dispose()
    {
        _folder.Dispose();
    }

    [Theory]
    [InlineData(1, "level1.json")]
    [InlineData(5, "level5.json")]
    [InlineData(12, "level12.json")]
    public void FileNameFor_IsLevelThenTheNumber(int levelNumber, string expected)
    {
        Assert.Equal(expected, TrackCatalog.FileNameFor(levelNumber));
    }

    [Fact]
    public void LoadAll_GivesOneEntryPerLevelInOrder()
    {
        TestTracks.WriteAll(Tracks);

        IReadOnlyList<TrackCatalogEntry> entries = TrackCatalog.LoadAll(Tracks, Levels, new TrackLoader());

        Assert.Equal(Levels, entries.Count);
        for (int index = 0; index < entries.Count; index++)
        {
            TrackCatalogEntry entry = entries[index];
            Assert.Equal(index + 1, entry.LevelNumber);
            Assert.Equal($"level{index + 1}.json", entry.FileName);
            Assert.Equal(TestTracks.NameOf(index + 1), entry.Track!.Name);
            Assert.Null(entry.Error);
            Assert.Empty(entry.Warnings);
        }
    }

    [Fact]
    public void LoadAll_MissingAndBrokenFiles_BecomeEntriesWithAnError()
    {
        TestTracks.WriteAllExcept(Tracks, 2);
        TestTracks.Write(Tracks, 4, TestTracks.Level(4).Set("laps", "0"));

        IReadOnlyList<TrackCatalogEntry> entries = TrackCatalog.LoadAll(Tracks, Levels, new TrackLoader());

        Assert.Equal(Levels, entries.Count);

        Assert.Null(entries[1].Track);
        Assert.Equal(TrackLoader.FileField, entries[1].Error!.Field);
        Assert.Equal("level2.json", entries[1].Error!.FileName);
        Assert.Equal("level2.json", entries[1].FileName);
        Assert.Empty(entries[1].Warnings);

        Assert.Null(entries[3].Track);
        Assert.Equal("laps", entries[3].Error!.Field);

        Assert.NotNull(entries[0].Track);
        Assert.NotNull(entries[2].Track);
        Assert.NotNull(entries[4].Track);
    }

    [Fact]
    public void LoadAll_CarriesTheLoadersWarnings()
    {
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 1, TestTracks.Level(1).Text("background", "missing.png"));

        IReadOnlyList<TrackCatalogEntry> entries = TrackCatalog.LoadAll(Tracks, Levels, new TrackLoader());

        string warning = Assert.Single(entries[0].Warnings);
        Assert.Contains("missing.png", warning);
        Assert.NotNull(entries[0].Track);
        Assert.Null(entries[0].Error);
    }

    [Fact]
    public void LoadAll_UsesTheLoaderItIsGiven()
    {
        TestTracks.WriteAll(Tracks);
        var fastCar = new TrackLoader(new TrackLoaderOptions { MaxCarSpeed = 4000.0 });

        IReadOnlyList<TrackCatalogEntry> entries = TrackCatalog.LoadAll(Tracks, Levels, fastCar);

        Assert.All(entries, entry => Assert.Equal("cellSize", entry.Error!.Field));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void LoadAll_NoLevels_IsEmpty(int levelCount)
    {
        TestTracks.WriteAll(Tracks);

        Assert.Empty(TrackCatalog.LoadAll(Tracks, levelCount, new TrackLoader()));
    }
}
