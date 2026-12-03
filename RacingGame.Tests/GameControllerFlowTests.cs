using RacingGame.Controller;
using RacingGame.Controller.Input;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>Menu/start/restart/quit behavior in each state.</summary>
public class GameControllerFlowTests
{
    private static readonly GameTrigger[] PlayerCalls =
    {
        GameTrigger.ShowControls, GameTrigger.StartLevel, GameTrigger.Pause,
        GameTrigger.Resume, GameTrigger.RestartLevel, GameTrigger.ReturnToMenu,
    };

    public static TheoryData<GameState, GameTrigger> EveryCallInEveryState()
    {
        var data = new TheoryData<GameState, GameTrigger>();
        foreach (GameState state in Enum.GetValues<GameState>())
        {
            foreach (GameTrigger call in PlayerCalls)
            {
                data.Add(state, call);
            }
        }

        return data;
    }

    [Fact]
    public void NewController_StartsInTheMainMenuWithTheClockStopped()
    {
        var rig = new ControllerRig();

        Assert.Equal(GameState.MainMenu, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
        Assert.Empty(rig.Log);
    }

    [Fact]
    public void Levels_FiveLevels_OnlyTheFirstUnlocked()
    {
        IReadOnlyList<LevelInfo> levels = new ControllerRig().Controller.Levels;

        Assert.Equal(5, levels.Count);
        for (int i = 0; i < levels.Count; i++)
        {
            Assert.Equal(i + 1, levels[i].Number);
            Assert.False(string.IsNullOrWhiteSpace(levels[i].Name));
            Assert.Equal(i == 0, levels[i].IsUnlocked);
            Assert.Null(levels[i].BestTimeSeconds);
        }
    }

    [Fact]
    public void Constructor_NullTickSource_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new GameController(null!));
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Constructor_CountdownNotZeroOrPositive_Throws(double countdownSeconds)
    {
        var options = new GameControllerOptions { CountdownSeconds = countdownSeconds };

        Assert.Throws<ArgumentOutOfRangeException>(() => new GameController(new ManualTickSource(), options));
    }

    [Theory]
    [MemberData(nameof(EveryCallInEveryState))]
    public void PlayerCall_InAnyState_DoesWhatTheStateMachineTableSays(GameState state, GameTrigger call)
    {
        var rig = new ControllerRig();
        rig.Reach(state);
        rig.Log.Clear();
        GameState? target = GameStateMachine.Next(state, call);

        switch (call)
        {
            case GameTrigger.ShowControls:
                rig.Controller.ShowControls();
                break;
            case GameTrigger.StartLevel:
                rig.Controller.StartLevel(1);
                break;
            case GameTrigger.Pause:
                rig.Controller.Pause();
                break;
            case GameTrigger.Resume:
                rig.Controller.Resume();
                break;
            case GameTrigger.RestartLevel:
                rig.Controller.RestartLevel();
                break;
            case GameTrigger.ReturnToMenu:
                rig.Controller.ReturnToMenu();
                break;
        }

        GameState expected;
        if (target is null)
        {
            expected = state;
        }
        else
        {
            expected = target.Value;
        }

        Assert.Equal(expected, rig.Controller.State);

        // The tick source runs exactly when there is something to simulate.
        Assert.Equal(expected == GameState.Countdown || expected == GameState.Racing, rig.Ticks.IsRunning);

        if (target is null)
        {
            // A call that is not allowed here is ignored without a sound.
            Assert.Empty(rig.Log);
        }
        else if (target != state)
        {
            Assert.Equal($"State {state}>{expected}", rig.Log[0]);
        }
    }

    [Fact]
    public void ShowControls_FromTheMainMenu_OpensTheControlsScreen()
    {
        var rig = new ControllerRig();

        rig.Controller.ShowControls();

        Assert.Equal(GameState.Controls, rig.Controller.State);
        Assert.Equal(new[] { "State MainMenu>Controls" }, rig.Log);
        Assert.Null(rig.StateChanges[0].Snapshot);
    }

    [Fact]
    public void StartLevel_FromTheMainMenu_StartsTheCountdownAndSendsAFirstFrame()
    {
        var rig = new ControllerRig();

        rig.Controller.StartLevel(1);

        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.True(rig.Ticks.IsRunning);
        Assert.Equal(new[] { "State MainMenu>Countdown", "Frame" }, rig.Log);

        RaceSnapshot first = rig.LastFrame;
        Assert.Equal(GameState.Countdown, first.State);
        Assert.Equal(1, first.LevelNumber);
        Assert.Equal(0.0, first.ElapsedSeconds);
        Assert.Equal(3.0, first.CountdownSecondsRemaining, 9);
        Assert.Equal(1, first.CurrentLap);
        Assert.Equal(TestTracks.Laps, first.TotalLaps);
        Assert.Equal(TestTracks.TimeLimitSeconds, first.TimeLimitSeconds);
        Assert.Null(first.BestTimeSeconds);
        Assert.True(first.Input.IsNeutral);
    }

    [Fact]
    public void StartLevel_StateChangeCarriesTheSameSnapshotAsTheFirstFrame()
    {
        var rig = new ControllerRig();

        rig.Controller.StartLevel(1);

        Assert.Equal(rig.LastFrame, rig.StateChanges[0].Snapshot);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void StartLevel_NoSuchLevel_Throws(int levelNumber)
    {
        var rig = new ControllerRig();

        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Controller.StartLevel(levelNumber));
        Assert.Equal(GameState.MainMenu, rig.Controller.State);
    }

    [Fact]
    public void StartLevel_LockedLevel_WarnsAndStaysInTheMenu()
    {
        var rig = new ControllerRig();

        rig.Controller.StartLevel(2);

        Assert.Equal(GameState.MainMenu, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
        ControllerErrorEventArgs warning = Assert.Single(rig.Errors);
        Assert.Equal(ErrorSeverity.Warning, warning.Severity);
        Assert.Contains("locked", warning.Message);
        Assert.Null(warning.SourceFile);
        Assert.Empty(rig.StateChanges);
    }

    [Fact]
    public void RestartLevel_AfterTimeRanOut_GoesBackToTheStartLine()
    {
        var rig = new ControllerRig();
        rig.Reach(GameState.Failed);

        rig.Controller.RestartLevel();

        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.Equal(0.0, rig.LastFrame.ElapsedSeconds);
        Assert.Equal(3.0, rig.LastFrame.CountdownSecondsRemaining, 9);
        Assert.Equal(1, rig.LastFrame.LevelNumber);
    }

    [Fact]
    public void RestartLevel_DuringARace_ResetsTheClockAndTheLaps()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(5);
        rig.CompleteLaps(1);

        rig.Controller.RestartLevel();
        rig.RunSeconds(3);
        rig.RunSeconds(1);

        Assert.Equal(GameState.Racing, rig.Controller.State);
        Assert.Equal(1.0, rig.LastFrame.ElapsedSeconds, 9);
        Assert.Equal(1, rig.LastFrame.CurrentLap);
    }

    [Fact]
    public void RestartLevel_LeavesNothingBehindFromTheAttemptBefore()
    {
        var rig = new ControllerRig();
        rig.Controller.StartLevel(1);
        RaceSnapshot freshStart = rig.LastFrame;

        // Use everything an attempt keeps: the countdown, the clock, a lap, held keys and the steering.
        rig.RunSeconds(GameControllerOptions.DefaultCountdownSeconds);
        rig.Controller.KeyDown(InputKey.W);
        rig.Controller.KeyDown(InputKey.D);
        rig.RunSeconds(10);
        rig.CompleteLaps(1);
        rig.RunSeconds(1);
        Assert.Equal(2, rig.LastFrame.CurrentLap);
        Assert.NotEqual(ControlInput.None, rig.LastFrame.Input);

        rig.Controller.RestartLevel();

        // A snapshot compares by value, so this covers every field the view is given.
        Assert.Equal(freshStart, rig.LastFrame);
    }

    [Fact]
    public void RestartLevel_DuringTheCountdown_StartsTheCountdownAgainWithoutAStateChange()
    {
        var rig = new ControllerRig();
        rig.Controller.StartLevel(1);
        rig.RunSeconds(2);
        rig.Log.Clear();

        rig.Controller.RestartLevel();

        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.Equal(new[] { "Frame" }, rig.Log);
        Assert.Equal(3.0, rig.LastFrame.CountdownSecondsRemaining, 9);
    }

    [Theory]
    [InlineData(GameState.Countdown)]
    [InlineData(GameState.Racing)]
    [InlineData(GameState.Paused)]
    [InlineData(GameState.Crashed)]
    [InlineData(GameState.Finished)]
    [InlineData(GameState.Failed)]
    public void ReturnToMenu_WithALevelLoaded_DropsTheLevel(GameState state)
    {
        var rig = new ControllerRig();
        rig.Reach(state);
        int framesBefore = rig.Frames.Count;

        rig.Controller.ReturnToMenu();

        Assert.Equal(GameState.MainMenu, rig.Controller.State);
        Assert.Null(rig.StateChanges[rig.StateChanges.Count - 1].Snapshot);

        // Even if something else keeps the tick source running, the menu simulates nothing.
        rig.Ticks.Start();
        rig.RunSteps(30);
        Assert.Equal(framesBefore, rig.Frames.Count);
        Assert.Equal(GameState.MainMenu, rig.Controller.State);
    }

    [Fact]
    public void Ticks_BeforeAnyLevelStarts_AreIgnored()
    {
        var rig = new ControllerRig();
        rig.Ticks.Start();

        rig.RunSteps(30);

        Assert.Equal(GameState.MainMenu, rig.Controller.State);
        Assert.Empty(rig.Log);
    }
}
