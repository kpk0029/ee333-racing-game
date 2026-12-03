using RacingGame.Controller;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>
/// The level list comes from the track files. A file that is missing or fails a check costs
/// only its own level; the rest of the game stays playable.
/// </summary>
public sealed class GameControllerLevelsTests : IDisposable
{
    private readonly TempFolder _folder = new TempFolder();

    private string Tracks
    {
        get { return _folder.FullPath; }
    }

    public void Dispose()
    {
        _folder.Dispose();
    }

    /// <summary>A controller whose levels are whatever the test wrote into its own folder.</summary>
    private ControllerRig Rig()
    {
        return new ControllerRig(tracksFolder: Tracks);
    }

    // ----- what the track files provide

    [Fact]
    public void Levels_TakeTheirNamesFromTheTrackFiles()
    {
        IReadOnlyList<LevelInfo> levels = new ControllerRig().Controller.Levels;

        Assert.Equal(GameController.LevelCount, levels.Count);
        Assert.All(levels, level =>
        {
            Assert.Equal(TestTracks.NameOf(level.Number), level.Name);
            Assert.True(level.IsAvailable);
            Assert.Null(level.UnavailableReason);
        });
    }

    [Fact]
    public void Race_UsesTheLapCountOfItsTrackFile()
    {
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 1, TestTracks.Level(1).Set("laps", "5"));
        ControllerRig rig = Rig();

        rig.StartRace();
        Assert.Equal(5, rig.LastFrame.TotalLaps);

        rig.RunSteps(1);
        rig.CompleteLaps(4);
        Assert.Equal(GameState.Racing, rig.Controller.State);

        rig.CompleteLaps(1);
        Assert.Equal(GameState.Finished, rig.Controller.State);
    }

    [Fact]
    public void Race_UsesTheTimeLimitOfItsTrackFile()
    {
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 1, TestTracks.Level(1).Set("timeLimitSeconds", "45"));
        ControllerRig rig = Rig();

        rig.StartRace();
        Assert.Equal(45.0, rig.LastFrame.TimeLimitSeconds);

        rig.RunSeconds(45);
        Assert.Equal(GameState.Racing, rig.Controller.State);

        rig.RunSteps(1);
        Assert.Equal(GameState.Failed, rig.Controller.State);
    }

    [Fact]
    public void DefaultTracksFolder_IsTheTracksFolderBesideTheProgram()
    {
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "Tracks"), new GameControllerOptions().TracksFolder);
    }

    [Fact]
    public void DefaultOptions_LoadTheLevelsThatShipWithTheGame()
    {
        // The default tracks folder, but not the default progress file: a test leaves the real one alone.
        var controller = new GameController(new ManualTickSource(), new GameControllerOptions { ProgressFile = null });

        LevelInfo first = controller.Levels[0];
        Assert.True(first.IsAvailable, first.UnavailableReason);
        Assert.Equal("Level 1 - Oval", first.Name);
        Assert.True(first.IsUnlocked);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankTracksFolder_Throws(string tracksFolder)
    {
        var options = new GameControllerOptions { TracksFolder = tracksFolder };

        Assert.Throws<ArgumentException>(() => new GameController(new ManualTickSource(), options));
    }

    // ----- files that cannot be used

    [Fact]
    public void Constructor_WithUnusableTrackFiles_RaisesNothing()
    {
        TestTracks.WriteAllExcept(Tracks, 2);
        TestTracks.Write(Tracks, 3, TestTracks.Level(3).Set("laps", "0"));

        ControllerRig rig = Rig();

        Assert.Empty(rig.Log);
        Assert.Equal(GameState.MainMenu, rig.Controller.State);
    }

    [Fact]
    public void MissingTrackFile_CostsOnlyItsOwnLevel()
    {
        TestTracks.WriteAllExcept(Tracks, 3);

        IReadOnlyList<LevelInfo> levels = Rig().Controller.Levels;

        Assert.Equal(GameController.LevelCount, levels.Count);
        LevelInfo missing = levels[2];
        Assert.False(missing.IsAvailable);
        Assert.Equal("Level 3", missing.Name);
        Assert.Equal("level3.json: file: The file was not found.", missing.UnavailableReason);
        Assert.All(levels.Where(level => level.Number != 3), level => Assert.True(level.IsAvailable));
    }

    [Fact]
    public void TrackFileThatFailsACheck_MakesItsLevelUnavailableAndSaysWhy()
    {
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 2, TestTracks.Level(2).Set("laps", "0"));

        LevelInfo broken = Rig().Controller.Levels[1];

        Assert.False(broken.IsAvailable);
        Assert.Equal("Level 2", broken.Name);
        Assert.StartsWith("level2.json: laps: ", broken.UnavailableReason);
    }

    [Fact]
    public void TrackFileWithTextThatCannotBeRead_CostsOnlyItsOwnLevel()
    {
        // "\uD800" is half of a character written in two parts: the file is valid JSON, but its text cannot be read.
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 2, TestTracks.Level(2).Set("name", "\"Level \\uD800\""));

        IReadOnlyList<LevelInfo> levels = Rig().Controller.Levels;

        LevelInfo broken = levels[1];
        Assert.False(broken.IsAvailable);
        Assert.Equal("Level 2", broken.Name);
        Assert.StartsWith("level2.json: json: The text in the file could not be read.", broken.UnavailableReason);
        Assert.All(levels.Where(level => level.Number != 2), level => Assert.True(level.IsAvailable));
    }

    [Fact]
    public void TrackWithCellsTheCarCouldSkipOver_IsUnavailable()
    {
        // At the stand-in top speed the car covers 10 pixels a step, so 8-pixel cells break the no-tunneling rule.
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 1, TestTracks.Level(1).Set("cellSize", "8"));

        LevelInfo tooFine = Rig().Controller.Levels[0];

        Assert.False(tooFine.IsAvailable);
        Assert.StartsWith("level1.json: cellSize: ", tooFine.UnavailableReason);
    }

    [Fact]
    public void TracksFolderThatDoesNotExist_LeavesEveryLevelUnavailable()
    {
        var rig = new ControllerRig(tracksFolder: _folder.PathTo("no-such-folder"));

        Assert.Equal(GameController.LevelCount, rig.Controller.Levels.Count);
        Assert.All(rig.Controller.Levels, level => Assert.False(level.IsAvailable));
        Assert.Equal(GameState.MainMenu, rig.Controller.State);
    }

    [Fact]
    public void StartLevel_UnavailableLevel_ReportsAnErrorAndStaysInTheMenu()
    {
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 1, TestTracks.Level(1).Set("cellSize", "0"));
        ControllerRig rig = Rig();

        rig.Controller.StartLevel(1);

        Assert.Equal(GameState.MainMenu, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
        Assert.Empty(rig.StateChanges);
        Assert.Empty(rig.Frames);
        ControllerErrorEventArgs error = Assert.Single(rig.Errors);
        Assert.Equal(ErrorSeverity.Error, error.Severity);
        Assert.StartsWith("Level 1 is unavailable. level1.json: cellSize: ", error.Message);
        Assert.Equal("level1.json", error.SourceFile);
    }

    [Fact]
    public void StartLevel_UnavailableLevelThatIsAlsoLocked_ReportsItAsUnavailable()
    {
        TestTracks.WriteAllExcept(Tracks, 4);
        ControllerRig rig = Rig();
        Assert.False(rig.Controller.Levels[3].IsUnlocked);

        rig.Controller.StartLevel(4);

        ControllerErrorEventArgs error = Assert.Single(rig.Errors);
        Assert.Equal(ErrorSeverity.Error, error.Severity);
        Assert.Contains("unavailable", error.Message);
    }

    [Fact]
    public void StartLevel_UnavailableLevel_DuringARace_IsIgnoredLikeAnyOtherLevel()
    {
        TestTracks.WriteAllExcept(Tracks, 3);
        ControllerRig rig = Rig();
        rig.Reach(GameState.Racing);
        rig.Log.Clear();

        rig.Controller.StartLevel(3);

        Assert.Empty(rig.Log);
        Assert.Equal(GameState.Racing, rig.Controller.State);
    }

    // ----- unlocking around a level that cannot be played

    [Fact]
    public void UnavailableFirstLevel_LeavesTheNextOneUnlocked()
    {
        TestTracks.WriteAllExcept(Tracks, 1);
        ControllerRig rig = Rig();

        Assert.True(rig.Controller.Levels[1].IsUnlocked);
        Assert.False(rig.Controller.Levels[2].IsUnlocked);

        rig.Controller.StartLevel(2);

        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.Equal(2, rig.LastFrame.LevelNumber);
        Assert.Empty(rig.Errors);
    }

    [Fact]
    public void Finish_PassesOverAnUnavailableLevelWhenUnlocking()
    {
        TestTracks.WriteAllExcept(Tracks, 2);
        ControllerRig rig = Rig();
        Assert.False(rig.Controller.Levels[2].IsUnlocked);

        rig.Reach(GameState.Finished);

        IReadOnlyList<LevelInfo> levels = rig.Controller.Levels;
        Assert.False(levels[1].IsAvailable);
        Assert.NotNull(levels[1].UnavailableReason);
        Assert.True(levels[2].IsUnlocked);
        Assert.False(levels[3].IsUnlocked);

        rig.Controller.StartLevel(3);

        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.Equal(3, rig.LastFrame.LevelNumber);
    }

    [Fact]
    public void Finish_LastPlayableLevel_UnlocksTheUnavailableOnesAfterItAndStops()
    {
        TestTracks.WriteAllExcept(Tracks, 4, 5);
        ControllerRig rig = Rig();

        for (int level = 1; level <= 3; level++)
        {
            rig.StartRace(level);
            rig.RunSteps(1);
            rig.CompleteLaps(TestTracks.Laps);
            Assert.Equal(GameState.Finished, rig.Controller.State);
        }

        Assert.Empty(rig.Errors);
        Assert.All(rig.Controller.Levels, level => Assert.True(level.IsUnlocked));
    }

    [Theory]
    [InlineData(2, 1)] // nothing in between
    [InlineData(4, 2)] // level 3 has no file, so level 2 is the one to finish
    [InlineData(5, 4)]
    public void StartLevel_LockedLevel_NamesTheLevelToFinishFirst(int locked, int toFinish)
    {
        TestTracks.WriteAllExcept(Tracks, 3);
        ControllerRig rig = Rig();

        rig.Controller.StartLevel(locked);

        ControllerErrorEventArgs warning = Assert.Single(rig.Errors);
        Assert.Equal(ErrorSeverity.Warning, warning.Severity);
        Assert.Equal($"Level {locked} is locked. Finish level {toFinish} to unlock it.", warning.Message);
        Assert.Null(warning.SourceFile);
    }

    // ----- loader warnings

    [Fact]
    public void TrackWarnings_AreRaisedOnceWhenTheLevelFirstStarts()
    {
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 1, TestTracks.Level(1).Text("background", "missing.png"));
        ControllerRig rig = Rig();

        rig.Controller.StartLevel(1);

        Assert.Equal(new[] { "Warning", "State MainMenu>Countdown", "Frame" }, rig.Log);
        ControllerErrorEventArgs warning = Assert.Single(rig.Errors);
        Assert.Equal(ErrorSeverity.Warning, warning.Severity);
        Assert.Contains("missing.png", warning.Message);
        Assert.Equal("level1.json", warning.SourceFile);

        rig.Controller.RestartLevel();
        rig.Controller.ReturnToMenu();
        rig.Controller.StartLevel(1);

        Assert.Single(rig.Errors);
        Assert.Equal(GameState.Countdown, rig.Controller.State);
    }

    [Fact]
    public void TrackWarnings_WaitUntilTheirLevelActuallyStarts()
    {
        TestTracks.WriteAll(Tracks);
        TestTracks.Write(Tracks, 2, TestTracks.Level(2).Text("author", "Keller"));
        ControllerRig rig = Rig();

        rig.Controller.StartLevel(2); // still locked

        ControllerErrorEventArgs refused = Assert.Single(rig.Errors);
        Assert.Contains("locked", refused.Message);

        rig.Reach(GameState.Finished);
        rig.Controller.StartLevel(2);

        Assert.Equal(2, rig.Errors.Count);
        Assert.Equal(ErrorSeverity.Warning, rig.Errors[1].Severity);
        Assert.Contains("author", rig.Errors[1].Message);
        Assert.Equal("level2.json", rig.Errors[1].SourceFile);
        Assert.Equal(2, rig.LastFrame.LevelNumber);
    }
}
