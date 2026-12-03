using System.Text;
using RacingGame.Controller.Persistence;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Persistence;

/// <summary>Reading track files from disk, and looking for the background image beside them.</summary>
public sealed class TrackLoaderFileTests : IDisposable
{
    private readonly TempFolder _folder = new TempFolder();

    public void Dispose()
    {
        _folder.Dispose();
    }

    [Fact]
    public void ValidFile_Loads()
    {
        string path = _folder.Write("level1.json", new TrackFileBuilder().Build());

        TrackLoadResult result = new TrackLoader().Load(path);

        Assert.Equal("Test Track", result.Track.Name);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void FileWithAByteOrderMark_Loads()
    {
        string path = _folder.PathTo("bom.json");
        File.WriteAllText(path, new TrackFileBuilder().Build(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        Assert.Equal("Test Track", new TrackLoader().Load(path).Track.Name);
    }

    [Fact]
    public void Errors_NameTheFileWithoutItsFolder()
    {
        string path = _folder.Write("broken.json", new TrackFileBuilder().Set("laps", "0").Build());

        TrackValidationException error = Assert.Throws<TrackValidationException>(() => new TrackLoader().Load(path));

        Assert.Equal("broken.json", error.FileName);
        Assert.Equal("laps", error.Field);
        Assert.StartsWith("broken.json: laps: ", error.Message);
    }

    [Fact]
    public void MissingFile_IsReportedAgainstFile()
    {
        string path = _folder.PathTo("level7.json");

        TrackValidationException error = Assert.Throws<TrackValidationException>(() => new TrackLoader().Load(path));

        Assert.Equal(TrackLoader.FileField, error.Field);
        Assert.Equal("level7.json", error.FileName);
        Assert.Contains("not found", error.Reason);
    }

    [Fact]
    public void MissingFolder_IsReportedAgainstFile()
    {
        string path = _folder.PathTo("no-such-folder", "level1.json");

        TrackValidationException error = Assert.Throws<TrackValidationException>(() => new TrackLoader().Load(path));

        Assert.Equal(TrackLoader.FileField, error.Field);
    }

    [Fact]
    public void FolderInsteadOfAFile_IsReportedAgainstFile()
    {
        TrackValidationException error = Assert.Throws<TrackValidationException>(
            () => new TrackLoader().Load(_folder.FullPath));

        Assert.Equal(TrackLoader.FileField, error.Field);
    }

    [Fact]
    public void FileLockedByAnotherProgram_IsReportedAgainstFile()
    {
        string path = _folder.Write("locked.json", new TrackFileBuilder().Build());

        TrackValidationException error;
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            error = Assert.Throws<TrackValidationException>(() => new TrackLoader().Load(path));
        }

        Assert.Equal(TrackLoader.FileField, error.Field);
        Assert.Contains("could not be read", error.Reason);
        Assert.NotNull(error.InnerException);

        // The view may show this to the player as it is, and the folder is under the player's own name.
        Assert.DoesNotContain(_folder.FullPath, error.Message);
    }

    [Fact]
    public void EmptyFile_IsReportedAgainstJson()
    {
        string path = _folder.Write("empty.json", string.Empty);

        TrackValidationException error = Assert.Throws<TrackValidationException>(() => new TrackLoader().Load(path));

        Assert.Equal(TrackLoader.JsonField, error.Field);
    }

    [Fact]
    public void FileOverTheSizeLimit_IsRefused()
    {
        string path = _folder.Write("big.json", new TrackFileBuilder().Build());
        var loader = new TrackLoader(new TrackLoaderOptions { MaxFileBytes = 64 });

        TrackValidationException error = Assert.Throws<TrackValidationException>(() => loader.Load(path));

        Assert.Equal(TrackLoader.FileField, error.Field);
        Assert.Contains("at most 64 bytes", error.Reason);
    }

    [Fact]
    public void FileExactlyAtTheSizeLimit_Loads()
    {
        string path = _folder.Write("exact.json", new TrackFileBuilder().Build());
        long size = new FileInfo(path).Length;
        var loader = new TrackLoader(new TrackLoaderOptions { MaxFileBytes = size });

        Assert.Equal("Test Track", loader.Load(path).Track.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankPath_IsRejected(string path)
    {
        Assert.Throws<ArgumentException>(() => new TrackLoader().Load(path));
    }

    // ----- background image

    [Fact]
    public void MissingBackground_IsAWarningAndTheTrackStillLoads()
    {
        string path = _folder.Write("level1.json", new TrackFileBuilder().Text("background", "track1.png").Build());

        TrackLoadResult result = new TrackLoader().Load(path);

        string warning = Assert.Single(result.Warnings);
        Assert.Contains("track1.png", warning);
        Assert.Null(result.Track.BackgroundImage);
        Assert.Equal("Test Track", result.Track.Name);
    }

    [Fact]
    public void BackgroundBesideTheTrackFile_IsKept()
    {
        _folder.Touch("track1.png");
        string path = _folder.Write("level1.json", new TrackFileBuilder().Text("background", "track1.png").Build());

        TrackLoadResult result = new TrackLoader().Load(path);

        Assert.Empty(result.Warnings);
        Assert.Equal("track1.png", result.Track.BackgroundImage);
    }

    [Theory]
    [InlineData("images/track1.png")]
    [InlineData("images\\track1.png")]
    public void BackgroundInASubfolder_IsFoundWithEitherSlash(string written)
    {
        _folder.Touch("images", "track1.png");
        string path = _folder.Write("level1.json", new TrackFileBuilder().Text("background", written).Build());

        TrackLoadResult result = new TrackLoader().Load(path);

        Assert.Empty(result.Warnings);
        Assert.Equal(written, result.Track.BackgroundImage);
    }

    [Fact]
    public void BackgroundIsLookedForBesideTheTrackFile_NotInTheCurrentFolder()
    {
        string tracks = _folder.PathTo("Tracks");
        Directory.CreateDirectory(tracks);
        _folder.Touch("track1.png"); // one folder up from the track file: the wrong place
        string path = Path.Combine(tracks, "level1.json");
        File.WriteAllText(path, new TrackFileBuilder().Text("background", "track1.png").Build());

        TrackLoadResult result = new TrackLoader().Load(path);

        Assert.Single(result.Warnings);
        Assert.Null(result.Track.BackgroundImage);
    }

    [Fact]
    public void Parse_WithAFolder_ChecksForTheBackgroundThere()
    {
        string json = new TrackFileBuilder().Text("background", "track1.png").Build();

        TrackLoadResult result = new TrackLoader().Parse(json, "level1.json", _folder.FullPath);

        Assert.Single(result.Warnings);
        Assert.Null(result.Track.BackgroundImage);
    }

    [Fact]
    public void FailedTrack_ReportsTheErrorNotTheBackgroundWarning()
    {
        string json = new TrackFileBuilder().Text("background", "track1.png").Set("laps", "0").Build();
        string path = _folder.Write("level1.json", json);

        TrackValidationException error = Assert.Throws<TrackValidationException>(() => new TrackLoader().Load(path));

        Assert.Equal("laps", error.Field);
    }
}
