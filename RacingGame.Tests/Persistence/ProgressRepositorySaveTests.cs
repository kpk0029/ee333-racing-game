using RacingGame.Controller.Persistence;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Persistence;

/// <summary>
/// Writing the progress file, and the repository's own set-up. A save either replaces the
/// file completely or leaves the old one exactly as it was.
/// </summary>
public sealed class ProgressRepositorySaveTests : IDisposable
{
    private const int Levels = 5;

    private readonly TempFolder _folder = new TempFolder();

    private string ProgressPath
    {
        get { return _folder.PathTo("progress.json"); }
    }

    private string TempPath
    {
        get { return _folder.PathTo("progress.json.tmp"); }
    }

    public void Dispose()
    {
        _folder.Dispose();
    }

    private ProgressRepository Repository()
    {
        return new ProgressRepository(ProgressPath, Levels);
    }

    private static SavedProgress Progress(int highestEarnedLevel, params (int Level, double Seconds)[] times)
    {
        return new SavedProgress(highestEarnedLevel, times.ToDictionary(time => time.Level, time => time.Seconds));
    }

    private string[] FilesInTheFolder()
    {
        return Directory.EnumerateFileSystemEntries(_folder.FullPath).Select(path => Path.GetFileName(path)).Order().ToArray();
    }

    private void AssertComesBackTheSame(SavedProgress saved)
    {
        ProgressRepository repository = Repository();

        repository.Save(saved);
        ProgressLoadResult loaded = repository.Load();

        Assert.Equal(ProgressLoadOutcome.Loaded, loaded.Outcome);
        Assert.Equal(saved.HighestEarnedLevel, loaded.Progress.HighestEarnedLevel);
        Assert.Equal(saved.BestTimes, loaded.Progress.BestTimes);
    }

    // ----- saving

    [Fact]
    public void Save_ThenLoad_ANewPlayer_ComesBackTheSame()
    {
        AssertComesBackTheSame(SavedProgress.Fresh);
    }

    [Fact]
    public void Save_ThenLoad_PartWayThroughTheGame_ComesBackTheSame()
    {
        AssertComesBackTheSame(Progress(3, (1, 61.25), (2, 3605 / 60.0)));
    }

    [Fact]
    public void Save_ThenLoad_EveryLevelFinished_ComesBackTheSame()
    {
        AssertComesBackTheSame(Progress(5, (1, 10.5), (2, 20.25), (3, 30.125), (4, 40.0), (5, 0.1 + 0.2)));
    }

    [Fact]
    public void Save_WritesTheFileAsPlainUtf8Text()
    {
        Repository().Save(Progress(2, (1, 61.25)));

        const string expected =
            "{\n" +
            "  \"version\": 1,\n" +
            "  \"highestEarnedLevel\": 2,\n" +
            "  \"bestTimes\": {\n" +
            "    \"1\": 61.25\n" +
            "  }\n" +
            "}\n";
        Assert.Equal(expected, File.ReadAllText(ProgressPath));

        // No byte order mark in front: the file starts with its opening brace.
        Assert.Equal((byte)'{', File.ReadAllBytes(ProgressPath)[0]);
    }

    [Fact]
    public void Save_CreatesTheFolderWhenItIsMissing()
    {
        string path = _folder.PathTo("RacingGame", "saves", "progress.json");
        var repository = new ProgressRepository(path, Levels);

        repository.Save(Progress(2, (1, 61.25)));

        Assert.True(File.Exists(path));
        Assert.Equal(2, repository.Load().Progress.HighestEarnedLevel);
    }

    [Fact]
    public void Save_ReplacesTheFileThatIsThere_AndLeavesNothingElseBehind()
    {
        ProgressRepository repository = Repository();
        repository.Save(Progress(2, (1, 61.25)));

        repository.Save(Progress(3, (1, 55.0), (2, 48.5)));

        Assert.Equal(new[] { "progress.json" }, FilesInTheFolder());
        SavedProgress onDisk = repository.Load().Progress;
        Assert.Equal(3, onDisk.HighestEarnedLevel);
        Assert.Equal(55.0, onDisk.BestTimeFor(1));
        Assert.Equal(48.5, onDisk.BestTimeFor(2));
    }

    [Fact]
    public void Save_WritesOverATempFileLeftByAnInterruptedSave()
    {
        _folder.Write("progress.json.tmp", "half a file, from a save that never fini");

        Repository().Save(Progress(2, (1, 61.25)));

        Assert.Equal(new[] { "progress.json" }, FilesInTheFolder());
        Assert.Equal(61.25, Repository().Load().Progress.BestTimeFor(1));
    }

    [Fact]
    public void Save_LeavesABackupAlone()
    {
        _folder.Write("progress.json.bak", "set aside earlier");

        Repository().Save(Progress(2, (1, 61.25)));

        Assert.Equal(new[] { "progress.json", "progress.json.bak" }, FilesInTheFolder());
        Assert.Equal("set aside earlier", File.ReadAllText(_folder.PathTo("progress.json.bak")));
    }

    [Fact]
    public void Save_NullProgress_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Repository().Save(null!));
    }

    [Fact]
    public void Save_ProgressForALevelTheGameDoesNotHave_ThrowsAndWritesNothing()
    {
        var threeLevelGame = new ProgressRepository(ProgressPath, levelCount: 3);

        Assert.Throws<ArgumentException>(() => threeLevelGame.Save(Progress(4, (1, 61.25))));

        Assert.Empty(FilesInTheFolder());
    }

    [Fact]
    public void Save_ProgressUpToTheLastLevel_IsAccepted()
    {
        var threeLevelGame = new ProgressRepository(ProgressPath, levelCount: 3);

        threeLevelGame.Save(Progress(3, (3, 61.25)));

        Assert.Equal(61.25, threeLevelGame.Load().Progress.BestTimeFor(3));
    }

    // ----- saves that fail

    [Fact]
    public void Save_WhenTheFolderCannotBeMade_ThrowsNamingTheFile()
    {
        // A file sits where the folder would have to be.
        _folder.Touch("blocker");
        var repository = new ProgressRepository(_folder.PathTo("blocker", "progress.json"), Levels);

        var ex = Assert.Throws<ProgressSaveException>(() => repository.Save(Progress(2, (1, 61.25))));

        Assert.Equal("progress.json", ex.FileName);
        Assert.StartsWith("The file could not be saved. ", ex.Reason);
        Assert.Equal($"progress.json: {ex.Reason}", ex.Message);
        Assert.NotNull(ex.InnerException);

        // The view may show this to the player as it is, and the folder is under the player's own name.
        Assert.DoesNotContain(_folder.FullPath, ex.Message);
    }

    [Fact]
    public void Save_WhenTheFileCannotBeReplaced_ThrowsAndCleansUpItsTempFile()
    {
        // A folder with something in it sits where the progress file goes, so the last step, the move, fails.
        _folder.Touch("progress.json", "in-the-way.txt");

        var ex = Assert.Throws<ProgressSaveException>(() => Repository().Save(Progress(2, (1, 61.25))));

        Assert.DoesNotContain(_folder.FullPath, ex.Message);
        Assert.False(File.Exists(TempPath));
        Assert.Equal(new[] { "progress.json" }, FilesInTheFolder());
        Assert.True(File.Exists(Path.Combine(ProgressPath, "in-the-way.txt")));
    }

    [Fact]
    public void Save_WhenItFails_TheProgressAlreadyOnDiskIsUntouched()
    {
        ProgressRepository repository = Repository();
        repository.Save(Progress(2, (1, 61.25)));
        string before = File.ReadAllText(ProgressPath);

        // A folder sits where the temporary file goes, so the new text cannot even be written.
        _folder.Touch("progress.json.tmp", "in-the-way.txt");

        Assert.Throws<ProgressSaveException>(() => repository.Save(Progress(3, (1, 50.0), (2, 48.5))));

        Assert.Equal(before, File.ReadAllText(ProgressPath));
        ProgressLoadResult loaded = repository.Load();
        Assert.Equal(ProgressLoadOutcome.Loaded, loaded.Outcome);
        Assert.Equal(2, loaded.Progress.HighestEarnedLevel);
        Assert.Equal(61.25, loaded.Progress.BestTimeFor(1));
    }

    // ----- set-up

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankPath_Throws(string path)
    {
        Assert.Throws<ArgumentException>(() => new ProgressRepository(path, Levels));
    }

    [Fact]
    public void Constructor_NullPath_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ProgressRepository(null!, Levels));
    }

    [Fact]
    public void Constructor_PathThatNamesAFolder_Throws()
    {
        string folderPath = _folder.PathTo("saves") + Path.DirectorySeparatorChar;

        Assert.Throws<ArgumentException>(() => new ProgressRepository(folderPath, Levels));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_LevelCountBelowOne_Throws(int levelCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProgressRepository(ProgressPath, levelCount));
    }

    [Fact]
    public void Constructor_WorksOutTheNamesItUses()
    {
        var repository = new ProgressRepository(Path.Combine("saves", "my-progress.json"), Levels);

        Assert.Equal(Path.GetFullPath(Path.Combine("saves", "my-progress.json")), repository.FilePath);
        Assert.Equal("my-progress.json", repository.FileName);
        Assert.Equal(repository.FilePath + ".bak", repository.BackupPath);
    }

    [Fact]
    public void Constructor_ReadsAndWritesNothing()
    {
        _ = new ProgressRepository(_folder.PathTo("saves", "progress.json"), Levels);

        Assert.Empty(FilesInTheFolder());
    }

    [Fact]
    public void DefaultFilePath_IsTheGamesOwnFolderInApplicationData()
    {
        string path = ProgressRepository.DefaultFilePath;

        Assert.True(Path.IsPathFullyQualified(path), path);
        Assert.EndsWith(Path.Combine("RacingGame", "progress.json"), path);

        string appData = Environment.GetFolderPath(
            Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        if (appData.Length > 0)
        {
            Assert.Equal(Path.Combine(appData, "RacingGame", "progress.json"), path);
        }
    }
}
