using RacingGame.Controller;
using RacingGame.Controller.Input;
using RacingGame.Controller.Persistence;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>
/// Best times and unlocked levels are kept in the progress file: read when the controller is
/// created, saved when a finish changes them. A file that cannot be read or written costs a
/// warning, never the game.
/// </summary>
public sealed class GameControllerProgressTests : IDisposable
{
    private const int Laps = TestTracks.Laps;

    private readonly TempFolder _folder = new TempFolder();

    /// <summary>In a folder that does not exist until the first save.</summary>
    private string ProgressPath
    {
        get { return _folder.PathTo("saves", "progress.json"); }
    }

    private string BackupPath
    {
        get { return ProgressPath + ".bak"; }
    }

    public void Dispose()
    {
        _folder.Dispose();
    }

    /// <summary>A controller on this test's progress file: the game being opened.</summary>
    private ControllerRig Open(string? tracksFolder = null)
    {
        return new ControllerRig(tracksFolder: tracksFolder, progressFile: ProgressPath);
    }

    /// <summary>A tracks folder with a valid file for every level except the ones named.</summary>
    private string TracksWithout(params int[] missingLevels)
    {
        string folder = _folder.PathTo("tracks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        TestTracks.WriteAllExcept(folder, missingLevels);
        return folder;
    }

    private void PutOnDisk(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProgressPath)!);
        File.WriteAllText(ProgressPath, text);
    }

    private void PutOnDisk(int highestEarnedLevel, params (int Level, double Seconds)[] times)
    {
        PutOnDisk(new SavedProgress(highestEarnedLevel, times.ToDictionary(t => t.Level, t => t.Seconds)).ToJson());
    }

    private SavedProgress OnDisk()
    {
        ProgressLoadResult result = new ProgressRepository(ProgressPath, GameController.LevelCount).Load();
        Assert.Equal(ProgressLoadOutcome.Loaded, result.Outcome);
        return result.Progress;
    }

    private static void Finish(ControllerRig rig, int level, double seconds)
    {
        rig.StartRace(level);
        rig.RunSeconds(seconds);
        rig.CompleteLaps(Laps);
        Assert.Equal(GameState.Finished, rig.Controller.State);
    }

    // ----- settings

    [Fact]
    public void DefaultProgressFile_IsTheOneInApplicationData()
    {
        Assert.Equal(ProgressRepository.DefaultFilePath, new GameControllerOptions().ProgressFile);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankProgressFile_Throws(string progressFile)
    {
        var options = new GameControllerOptions { TracksFolder = TestTracks.Folder, ProgressFile = progressFile };

        var ex = Assert.Throws<ArgumentException>(() => new GameController(new ManualTickSource(), options));

        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public void NoProgressFile_KeepsProgressInMemoryOnly()
    {
        var rig = new ControllerRig(progressFile: null);

        Finish(rig, level: 1, seconds: 60);

        Assert.Empty(rig.Errors);
        Assert.Equal(60.0, rig.Controller.Levels[0].BestTimeSeconds!.Value, 9);
        Assert.True(rig.Controller.Levels[1].IsUnlocked);
    }

    // ----- a new player

    [Fact]
    public void NewPlayer_StartsWithLevelOneAndNoFile()
    {
        ControllerRig rig = Open();

        Assert.Empty(rig.Log);
        Assert.All(rig.Controller.Levels, level =>
        {
            Assert.Equal(level.Number == 1, level.IsUnlocked);
            Assert.Null(level.BestTimeSeconds);
        });
        Assert.False(Directory.Exists(_folder.PathTo("saves")));
    }

    [Fact]
    public void NothingIsSaved_UntilALevelIsFinished()
    {
        ControllerRig rig = Open();

        rig.StartRace();
        rig.RunSeconds(10);
        rig.CompleteLaps(Laps - 1);
        rig.Controller.RestartLevel();
        rig.Controller.ReturnToMenu();

        Assert.False(File.Exists(ProgressPath));
        Assert.Empty(rig.Errors);
    }

    // ----- saving

    [Fact]
    public void Finish_SavesTheBestTimeAndTheLevelItEarned()
    {
        ControllerRig rig = Open();

        Finish(rig, level: 1, seconds: 60);

        SavedProgress saved = OnDisk();
        Assert.Equal(2, saved.HighestEarnedLevel);
        Assert.Single(saved.BestTimes);
        Assert.Equal(60.0, saved.BestTimeFor(1)!.Value, 9);
        Assert.Empty(rig.Errors);
    }

    [Fact]
    public void Finish_SavesExactlyTheTimeTheLevelListShows()
    {
        ControllerRig rig = Open();

        Finish(rig, level: 1, seconds: 61.7);

        Assert.Equal(rig.Controller.Levels[0].BestTimeSeconds, OnDisk().BestTimeFor(1));
    }

    [Fact]
    public void Finish_FasterRun_ReplacesTheSavedTime()
    {
        ControllerRig rig = Open();
        Finish(rig, level: 1, seconds: 60);

        Finish(rig, level: 1, seconds: 40);

        Assert.Equal(40.0, OnDisk().BestTimeFor(1)!.Value, 9);
        Assert.Equal(2, OnDisk().HighestEarnedLevel);
    }

    [Fact]
    public void Finish_ThatChangesNothing_DoesNotWriteTheFile()
    {
        ControllerRig rig = Open();
        Finish(rig, level: 1, seconds: 40);

        // If the file were written again, this text would be replaced.
        const string marker = "left alone";
        File.WriteAllText(ProgressPath, marker);

        Finish(rig, level: 1, seconds: 50);

        Assert.Equal(marker, File.ReadAllText(ProgressPath));
    }

    [Fact]
    public void Finish_EarlierLevelAgain_KeepsTheHighestLevelAlreadyEarned()
    {
        PutOnDisk(4, (1, 60.0), (2, 60.0), (3, 60.0));
        ControllerRig rig = Open();

        Finish(rig, level: 1, seconds: 30);

        SavedProgress saved = OnDisk();
        Assert.Equal(4, saved.HighestEarnedLevel);
        Assert.Equal(30.0, saved.BestTimeFor(1)!.Value, 9);
        Assert.Equal(60.0, saved.BestTimeFor(2));
        Assert.Equal(60.0, saved.BestTimeFor(3));
    }

    [Fact]
    public void Finish_ThatOnlyEarnsALevel_IsSaved()
    {
        // Level 3 already has a time that will not be beaten, but the level after it was never earned.
        PutOnDisk(3, (1, 10.0), (2, 10.0), (3, 20.0));
        ControllerRig rig = Open();

        Finish(rig, level: 3, seconds: 50);

        SavedProgress saved = OnDisk();
        Assert.Equal(4, saved.HighestEarnedLevel);
        Assert.Equal(20.0, saved.BestTimeFor(3));
    }

    [Fact]
    public void Finish_LastLevel_SavesItsTimeAndStaysOnTheLastLevel()
    {
        PutOnDisk(5);
        ControllerRig rig = Open();

        Finish(rig, level: 5, seconds: 30);

        SavedProgress saved = OnDisk();
        Assert.Equal(GameController.LevelCount, saved.HighestEarnedLevel);
        Assert.Equal(30.0, saved.BestTimeFor(5)!.Value, 9);
        Assert.Empty(rig.Errors);
    }

    // ----- opening the game again

    [Fact]
    public void Progress_IsStillThereWhenTheGameIsOpenedAgain()
    {
        ControllerRig first = Open();
        Finish(first, level: 1, seconds: 60);
        Finish(first, level: 2, seconds: 45.5);

        ControllerRig second = Open();

        Assert.Empty(second.Log);
        IReadOnlyList<LevelInfo> levels = second.Controller.Levels;
        Assert.Equal(first.Controller.Levels[0].BestTimeSeconds, levels[0].BestTimeSeconds);
        Assert.Equal(first.Controller.Levels[1].BestTimeSeconds, levels[1].BestTimeSeconds);
        Assert.Null(levels[2].BestTimeSeconds);
        Assert.Equal(new[] { true, true, true, false, false }, levels.Select(level => level.IsUnlocked));

        second.Controller.StartLevel(3);
        Assert.Equal(GameState.Countdown, second.Controller.State);
        Assert.Empty(second.Errors);
    }

    [Fact]
    public void SavedProgress_IsWhatTheLevelListShows()
    {
        PutOnDisk(3, (1, 61.25), (2, 48.5));

        IReadOnlyList<LevelInfo> levels = Open().Controller.Levels;

        Assert.Equal(new double?[] { 61.25, 48.5, null, null, null }, levels.Select(level => level.BestTimeSeconds));
        Assert.Equal(new[] { true, true, true, false, false }, levels.Select(level => level.IsUnlocked));
    }

    [Fact]
    public void SavedProgress_WithEveryLevelEarned_UnlocksThemAll()
    {
        PutOnDisk(5);

        Assert.All(Open().Controller.Levels, level => Assert.True(level.IsUnlocked));
    }

    [Fact]
    public void SavedBestTime_IsTheRecordARaceStartsWith()
    {
        PutOnDisk(2, (1, 61.25));
        ControllerRig rig = Open();

        rig.Controller.StartLevel(1);

        Assert.Equal(61.25, rig.LastFrame.BestTimeSeconds);
    }

    [Fact]
    public void SavedBestTime_IsOnlyBeatenByAFasterRun()
    {
        PutOnDisk(2, (1, 40.0));
        ControllerRig rig = Open();

        Finish(rig, level: 1, seconds: 50);
        Assert.Equal(40.0, rig.Controller.Levels[0].BestTimeSeconds);

        Finish(rig, level: 1, seconds: 30);
        Assert.Equal(30.0, rig.Controller.Levels[0].BestTimeSeconds!.Value, 9);
    }

    [Fact]
    public void OpeningTheGame_DoesNotChangeAGoodFile()
    {
        PutOnDisk(3, (1, 61.25), (2, 48.5));
        string before = File.ReadAllText(ProgressPath);

        Open();

        Assert.Equal(before, File.ReadAllText(ProgressPath));
        Assert.False(File.Exists(BackupPath));
    }

    // ----- saved progress and track files that are missing

    [Fact]
    public void SavedUnlock_ForALevelWhoseTrackFileIsMissing_IsKeptAndTheNextLevelOpensInstead()
    {
        PutOnDisk(3, (1, 60.0), (2, 60.0));
        string before = File.ReadAllText(ProgressPath);

        ControllerRig rig = Open(TracksWithout(3));

        IReadOnlyList<LevelInfo> levels = rig.Controller.Levels;
        Assert.False(levels[2].IsAvailable);
        Assert.Equal(new[] { true, true, true, true, false }, levels.Select(level => level.IsUnlocked));

        rig.Controller.StartLevel(4);
        Assert.Equal(GameState.Countdown, rig.Controller.State);

        // Opening the game changed nothing on disk: level 4 is open for this run only.
        Assert.Equal(before, File.ReadAllText(ProgressPath));
    }

    [Fact]
    public void LevelOpenedOnlyToGetPastAMissingTrack_IsNotSaved()
    {
        string withoutLevelTwo = TracksWithout(2);
        ControllerRig rig = Open(withoutLevelTwo);

        Finish(rig, level: 1, seconds: 60);

        // In this run level 3 is open, because level 2 cannot be played.
        Assert.True(rig.Controller.Levels[2].IsUnlocked);

        // What was earned is level 2, and that is what the file says.
        Assert.Equal(2, OnDisk().HighestEarnedLevel);

        // With level 2 back, level 3 has to be earned the usual way.
        Assert.Equal(
            new[] { true, true, false, false, false },
            Open().Controller.Levels.Select(level => level.IsUnlocked));

        // With level 2 still missing, level 3 is open again.
        Assert.Equal(
            new[] { true, true, true, false, false },
            Open(withoutLevelTwo).Controller.Levels.Select(level => level.IsUnlocked));
    }

    [Fact]
    public void FinishingALevelReachedPastAMissingTrack_EarnsTheLevelAfterIt()
    {
        ControllerRig rig = Open(TracksWithout(2));
        Finish(rig, level: 1, seconds: 60);

        Finish(rig, level: 3, seconds: 50);

        SavedProgress saved = OnDisk();
        Assert.Equal(4, saved.HighestEarnedLevel);
        Assert.Equal(new[] { 1, 3 }, saved.BestTimes.Keys);

        // Earned for good: it stays open when level 2 comes back.
        Assert.Equal(
            new[] { true, true, true, true, false },
            Open().Controller.Levels.Select(level => level.IsUnlocked));
    }

    [Fact]
    public void BestTime_OfALevelWhoseTrackFileIsMissing_IsShownAndSurvivesTheNextSave()
    {
        PutOnDisk(3, (1, 50.0), (2, 45.0));
        ControllerRig rig = Open(TracksWithout(2));

        LevelInfo missing = rig.Controller.Levels[1];
        Assert.False(missing.IsAvailable);
        Assert.Equal(45.0, missing.BestTimeSeconds);

        Finish(rig, level: 1, seconds: 30);

        SavedProgress saved = OnDisk();
        Assert.Equal(45.0, saved.BestTimeFor(2));
        Assert.Equal(30.0, saved.BestTimeFor(1)!.Value, 9);
        Assert.Equal(3, saved.HighestEarnedLevel);
    }

    // ----- a progress file that cannot be used

    [Fact]
    public void UnusableFile_OpeningTheGameRaisesNothingAndProgressStartsAgain()
    {
        PutOnDisk("this is not a progress file");

        ControllerRig rig = Open();

        Assert.Empty(rig.Log);
        Assert.Equal(GameState.MainMenu, rig.Controller.State);
        Assert.All(rig.Controller.Levels, level =>
        {
            Assert.Equal(level.Number == 1, level.IsUnlocked);
            Assert.Null(level.BestTimeSeconds);
        });

        // The file was set aside, not deleted.
        Assert.False(File.Exists(ProgressPath));
        Assert.Equal("this is not a progress file", File.ReadAllText(BackupPath));
    }

    [Fact]
    public void UnusableFile_WithTextThatCannotBeRead_IsSetAsideLikeAnyOther()
    {
        // "\uD800" is half of a character written in two parts: the file is valid JSON, but the name cannot be read.
        const string text = "{ \"version\": 1, \"highestEarnedLevel\": 3, \"bestTimes\": { \"\\uD800\": 40 } }";
        PutOnDisk(text);

        ControllerRig rig = Open();

        Assert.Empty(rig.Log);
        Assert.All(rig.Controller.Levels, level => Assert.Equal(level.Number == 1, level.IsUnlocked));
        Assert.False(File.Exists(ProgressPath));
        Assert.Equal(text, File.ReadAllText(BackupPath));

        rig.Controller.StartLevel(1);

        ControllerErrorEventArgs warning = Assert.Single(rig.Errors);
        Assert.StartsWith(
            "Saved progress could not be used, so progress starts again from level 1. "
            + "The old file was kept as progress.json.bak. "
            + "progress.json: json: The text in the file could not be read.",
            warning.Message);
    }

    [Fact]
    public void UnusableFile_IsReportedOnce_WhenALevelIsFirstAskedFor()
    {
        PutOnDisk("{ \"version\": 2, \"highestEarnedLevel\": 3, \"bestTimes\": {} }");
        ControllerRig rig = Open();

        rig.Controller.StartLevel(1);

        Assert.Equal(new[] { "Warning", "State MainMenu>Countdown", "Frame" }, rig.Log);
        ControllerErrorEventArgs warning = Assert.Single(rig.Errors);
        Assert.Equal(ErrorSeverity.Warning, warning.Severity);
        Assert.Equal("progress.json", warning.SourceFile);
        Assert.Equal(
            "Saved progress could not be used, so progress starts again from level 1. "
            + "The old file was kept as progress.json.bak. "
            + "progress.json: version: The file was written by a newer version of the game "
            + "(format 2; this version reads format 1).",
            warning.Message);

        rig.Controller.ReturnToMenu();
        rig.Controller.StartLevel(1);

        Assert.Single(rig.Errors);
        Assert.Equal(GameState.Countdown, rig.Controller.State);
    }

    [Fact]
    public void UnusableFile_IsReportedBeforeALockedLevelIsRefused()
    {
        PutOnDisk("[]");
        ControllerRig rig = Open();

        rig.Controller.StartLevel(2);

        Assert.Equal(GameState.MainMenu, rig.Controller.State);
        Assert.Equal(new[] { "Warning", "Warning" }, rig.Log);
        Assert.StartsWith("Saved progress could not be used", rig.Errors[0].Message);
        Assert.Equal("progress.json", rig.Errors[0].SourceFile);
        Assert.Equal("Level 2 is locked. Finish level 1 to unlock it.", rig.Errors[1].Message);
        Assert.Null(rig.Errors[1].SourceFile);
    }

    [Fact]
    public void UnusableFile_IsNotReportedByCallsThatDoNotAskForALevel()
    {
        PutOnDisk("[]");
        ControllerRig rig = Open();

        rig.Controller.ShowControls();
        rig.Controller.KeyDown(InputKey.Escape);
        rig.Controller.KeyUp(InputKey.Escape);
        rig.Controller.Pause();
        rig.Controller.RestartLevel();
        rig.Controller.ReturnToMenu();

        Assert.Empty(rig.Errors);
        Assert.Equal(new[] { "State MainMenu>Controls", "State Controls>MainMenu" }, rig.Log);
    }

    [Fact]
    public void UnusableFile_ThatCannotBeSetAside_IsReplacedByTheNextSave()
    {
        PutOnDisk("this is not a progress file");

        // A folder with something in it sits where the backup would go.
        Directory.CreateDirectory(BackupPath);
        File.WriteAllText(Path.Combine(BackupPath, "in-the-way.txt"), string.Empty);
        ControllerRig rig = Open();

        Finish(rig, level: 1, seconds: 60);

        ControllerErrorEventArgs warning = Assert.Single(rig.Errors);
        Assert.StartsWith(
            "Saved progress could not be used, so progress starts again from level 1. "
            + "The old file could not be set aside and will be replaced at the next save. "
            + "progress.json: json: ",
            warning.Message);
        Assert.Equal(2, OnDisk().HighestEarnedLevel);
    }

    [Fact]
    public void AfterAnUnusableFile_TheNextFinishStartsANewOne()
    {
        PutOnDisk("this is not a progress file");
        ControllerRig rig = Open();

        Finish(rig, level: 1, seconds: 60);

        SavedProgress saved = OnDisk();
        Assert.Equal(2, saved.HighestEarnedLevel);
        Assert.Equal(60.0, saved.BestTimeFor(1)!.Value, 9);
        Assert.Equal("this is not a progress file", File.ReadAllText(BackupPath));
    }

    // ----- a progress file that cannot be read at all

    /// <summary>The game being opened while another program has the progress file open and is not sharing it.</summary>
    private ControllerRig OpenWhileTheFileIsLocked()
    {
        using (new FileStream(ProgressPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            return Open();
        }
    }

    [Fact]
    public void UnreadableFile_IsLeftAlone_AndThisSessionIsNotSavedOverIt()
    {
        PutOnDisk(4, (1, 61.25), (2, 48.5), (3, 70.0));
        string before = File.ReadAllText(ProgressPath);

        ControllerRig rig = OpenWhileTheFileIsLocked();

        // Nothing could be read, so this session starts from level 1.
        Assert.Empty(rig.Log);
        Assert.All(rig.Controller.Levels, level =>
        {
            Assert.Equal(level.Number == 1, level.IsUnlocked);
            Assert.Null(level.BestTimeSeconds);
        });

        Finish(rig, level: 1, seconds: 60);

        // The finish counts for as long as the game stays open...
        Assert.True(rig.Controller.Levels[1].IsUnlocked);
        Assert.Equal(60.0, rig.Controller.Levels[0].BestTimeSeconds!.Value, 9);

        // ...but what the player had on disk is not replaced by it, nor set aside.
        Assert.Equal(before, File.ReadAllText(ProgressPath));
        Assert.False(File.Exists(BackupPath));
        Assert.Equal(4, OnDisk().HighestEarnedLevel);
    }

    [Fact]
    public void UnreadableFile_IsReportedOnce_WhenALevelIsFirstAskedFor()
    {
        PutOnDisk(2, (1, 61.25));
        ControllerRig rig = OpenWhileTheFileIsLocked();

        rig.Controller.StartLevel(1);

        Assert.Equal(new[] { "Warning", "State MainMenu>Countdown", "Frame" }, rig.Log);
        ControllerErrorEventArgs warning = Assert.Single(rig.Errors);
        Assert.Equal(ErrorSeverity.Warning, warning.Severity);
        Assert.Equal("progress.json", warning.SourceFile);
        Assert.StartsWith(
            "Saved progress could not be read, so this session starts from level 1 and will not be saved. "
            + "The file was left as it is. "
            + "progress.json: file: The file could not be read. ",
            warning.Message);
        Assert.DoesNotContain(_folder.FullPath, warning.Message);

        rig.Controller.ReturnToMenu();
        rig.Controller.StartLevel(1);

        Assert.Single(rig.Errors);
    }

    [Fact]
    public void UnreadableFile_FinishingLevelsRaisesNoFurtherWarnings()
    {
        PutOnDisk(2, (1, 61.25));
        ControllerRig rig = OpenWhileTheFileIsLocked();

        Finish(rig, level: 1, seconds: 60);
        Finish(rig, level: 2, seconds: 50);

        // The one warning said the session would not be saved. Not saving is then not a failure.
        Assert.Single(rig.Errors);
        Assert.StartsWith("Saved progress could not be read", rig.Errors[0].Message);
    }

    [Fact]
    public void UnreadableFile_TheNextTimeTheGameOpens_TheProgressIsBack()
    {
        PutOnDisk(3, (1, 61.25));
        ControllerRig unlucky = OpenWhileTheFileIsLocked();
        Finish(unlucky, level: 1, seconds: 50);

        ControllerRig next = Open();
        next.Controller.StartLevel(3);

        Assert.Empty(next.Errors);
        Assert.Equal(GameState.Countdown, next.Controller.State);
        Assert.Equal(61.25, next.Controller.Levels[0].BestTimeSeconds);
    }

    // ----- a save that fails

    /// <summary>A progress path that cannot be written: a file sits where its folder would have to be.</summary>
    private string BlockedProgressPath()
    {
        _folder.Touch("blocker");
        return _folder.PathTo("blocker", "progress.json");
    }

    [Fact]
    public void SaveThatFails_IsAWarningAndTheRaceStillFinishes()
    {
        var rig = new ControllerRig(progressFile: BlockedProgressPath());
        rig.StartRace();
        rig.RunSeconds(60);
        rig.Log.Clear();

        rig.CompleteLaps(Laps);

        Assert.Equal(new[] { "Lap 1", "Lap 2", "Lap 3", "Warning", "State Racing>Finished" }, rig.Log);
        ControllerErrorEventArgs warning = Assert.Single(rig.Errors);
        Assert.Equal(ErrorSeverity.Warning, warning.Severity);
        Assert.Equal("progress.json", warning.SourceFile);
        Assert.StartsWith(
            "Progress could not be saved. It will be tried again the next time a level is finished. "
            + "progress.json: The file could not be saved. ",
            warning.Message);

        // Nothing is lost for as long as the game stays open.
        Assert.Equal(GameState.Finished, rig.Controller.State);
        Assert.Equal(60.0, rig.Controller.Levels[0].BestTimeSeconds!.Value, 9);
        Assert.True(rig.Controller.Levels[1].IsUnlocked);
    }

    [Fact]
    public void SaveThatFailed_IsTriedAgainAtTheNextFinish_EvenOneThatChangesNothing()
    {
        string path = BlockedProgressPath();
        var rig = new ControllerRig(progressFile: path);
        Finish(rig, level: 1, seconds: 60);
        Assert.Single(rig.Errors);

        // Whatever was in the way is gone. A slower run changes nothing, but there is still a save owed.
        File.Delete(_folder.PathTo("blocker"));
        Finish(rig, level: 1, seconds: 70);

        Assert.Single(rig.Errors);
        ProgressLoadResult saved = new ProgressRepository(path, GameController.LevelCount).Load();
        Assert.Equal(ProgressLoadOutcome.Loaded, saved.Outcome);
        Assert.Equal(2, saved.Progress.HighestEarnedLevel);
        Assert.Equal(60.0, saved.Progress.BestTimeFor(1)!.Value, 9);
    }

    [Fact]
    public void SaveThatKeepsFailing_WarnsEachTime()
    {
        var rig = new ControllerRig(progressFile: BlockedProgressPath());

        Finish(rig, level: 1, seconds: 60);
        Finish(rig, level: 1, seconds: 70);

        Assert.Equal(2, rig.Errors.Count);
        Assert.All(rig.Errors, warning => Assert.StartsWith("Progress could not be saved.", warning.Message));
    }
}
