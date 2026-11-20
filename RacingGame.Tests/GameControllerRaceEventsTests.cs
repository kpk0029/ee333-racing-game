using RacingGame.Controller;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>
/// Laps, finishing and crashing. The rules that detect these arrive in milestone 5; until
/// then the tests report them through the same hooks those rules will use.
/// </summary>
public class GameControllerRaceEventsTests
{
    private const int Laps = TestTracks.Laps;

    [Fact]
    public void LapCompleted_CarriesTheLapTimeAndTheRunningTotal()
    {
        var rig = new ControllerRig();
        rig.StartRace();

        rig.RunSeconds(20);
        rig.Controller.ReportLapCompleted();
        rig.RunSeconds(25);
        rig.Controller.ReportLapCompleted();

        Assert.Equal(2, rig.Laps.Count);

        Assert.Equal(1, rig.Laps[0].LapNumber);
        Assert.Equal(Laps, rig.Laps[0].TotalLaps);
        Assert.Equal(20.0, rig.Laps[0].LapSeconds, 9);
        Assert.Equal(20.0, rig.Laps[0].TotalSeconds, 9);
        Assert.False(rig.Laps[0].IsFinalLap);

        Assert.Equal(2, rig.Laps[1].LapNumber);
        Assert.Equal(25.0, rig.Laps[1].LapSeconds, 9);
        Assert.Equal(45.0, rig.Laps[1].TotalSeconds, 9);

        Assert.Equal(GameState.Racing, rig.Controller.State);
    }

    [Fact]
    public void CurrentLap_CountsUpWithEachCompletedLap()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSteps(1);
        Assert.Equal(1, rig.LastFrame.CurrentLap);

        rig.Controller.ReportLapCompleted();
        rig.RunSteps(1);
        Assert.Equal(2, rig.LastFrame.CurrentLap);

        rig.Controller.ReportLapCompleted();
        rig.RunSteps(1);
        Assert.Equal(3, rig.LastFrame.CurrentLap);
    }

    [Fact]
    public void FinalLap_FinishesTheRace()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(60);
        rig.CompleteLaps(Laps - 1);
        rig.Log.Clear();

        rig.Controller.ReportLapCompleted();

        Assert.Equal(GameState.Finished, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
        Assert.Equal(new[] { $"Lap {Laps}", "State Racing>Finished" }, rig.Log);
        Assert.True(rig.Laps[^1].IsFinalLap);

        RaceSnapshot atFinish = rig.StateChanges[^1].Snapshot!;
        Assert.Equal(GameState.Finished, atFinish.State);
        Assert.Equal(60.0, atFinish.ElapsedSeconds, 9);
        Assert.Equal(Laps, atFinish.CurrentLap);
    }

    [Fact]
    public void Finish_RecordsTheTimeAndUnlocksTheNextLevel()
    {
        var rig = new ControllerRig();
        IReadOnlyList<LevelInfo> before = rig.Controller.Levels;
        rig.StartRace();
        rig.RunSeconds(60);

        rig.CompleteLaps(Laps);

        IReadOnlyList<LevelInfo> after = rig.Controller.Levels;
        Assert.Equal(60.0, after[0].BestTimeSeconds!.Value, 9);
        Assert.True(after[1].IsUnlocked);
        Assert.False(after[2].IsUnlocked);

        // The list handed out earlier is a snapshot too: it did not change underneath the view.
        Assert.NotSame(before, after);
        Assert.Null(before[0].BestTimeSeconds);
        Assert.False(before[1].IsUnlocked);
    }

    [Fact]
    public void Finish_OnlyAFasterRunReplacesTheBestTime()
    {
        var rig = new ControllerRig();

        FinishLevelOneIn(rig, seconds: 60);
        Assert.Equal(60.0, rig.Controller.Levels[0].BestTimeSeconds!.Value, 9);

        FinishLevelOneIn(rig, seconds: 40);
        Assert.Equal(40.0, rig.Controller.Levels[0].BestTimeSeconds!.Value, 9);

        FinishLevelOneIn(rig, seconds: 50);
        Assert.Equal(40.0, rig.Controller.Levels[0].BestTimeSeconds!.Value, 9);
    }

    [Fact]
    public void Snapshot_BestTime_IsTheRecordFromBeforeThisAttempt()
    {
        var rig = new ControllerRig();

        FinishLevelOneIn(rig, seconds: 60);
        Assert.Null(rig.StateChanges[^1].Snapshot!.BestTimeSeconds);

        // Second attempt, faster: the snapshot still shows 60, so 40 < 60 reads as a new record.
        FinishLevelOneIn(rig, seconds: 40);
        RaceSnapshot atFinish = rig.StateChanges[^1].Snapshot!;
        Assert.Equal(60.0, atFinish.BestTimeSeconds!.Value, 9);
        Assert.True(atFinish.ElapsedSeconds < atFinish.BestTimeSeconds);
    }

    [Fact]
    public void StartLevel_AfterFinishing_StartsTheNewlyUnlockedLevel()
    {
        var rig = new ControllerRig();
        rig.Reach(GameState.Finished);

        rig.Controller.StartLevel(2);

        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.Equal(2, rig.LastFrame.LevelNumber);
        Assert.Empty(rig.Errors);
    }

    [Fact]
    public void FinishingEveryLevel_UnlocksThemAllAndStopsAtTheLastOne()
    {
        var rig = new ControllerRig();

        for (int level = 1; level <= GameController.LevelCount; level++)
        {
            rig.StartRace(level);
            rig.RunSeconds(10);
            rig.CompleteLaps(Laps);
            Assert.Equal(GameState.Finished, rig.Controller.State);
        }

        Assert.Empty(rig.Errors);
        Assert.All(rig.Controller.Levels, info =>
        {
            Assert.True(info.IsUnlocked);
            Assert.Equal(10.0, info.BestTimeSeconds!.Value, 9);
        });
    }

    [Theory]
    [InlineData(GameState.MainMenu)]
    [InlineData(GameState.Countdown)]
    [InlineData(GameState.Paused)]
    [InlineData(GameState.Finished)]
    [InlineData(GameState.Failed)]
    public void ReportLapCompleted_WhenNotRacing_IsIgnored(GameState state)
    {
        var rig = new ControllerRig();
        rig.Reach(state);
        rig.Log.Clear();

        rig.Controller.ReportLapCompleted();

        Assert.Equal(state, rig.Controller.State);
        Assert.Empty(rig.Log);
    }

    [Fact]
    public void WallHit_WhenTheCrashRuleRestarts_EndsTheAttempt()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(4);
        rig.Log.Clear();

        rig.Controller.ReportWallHit(restartRequired: true);

        Assert.Equal(GameState.Crashed, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
        Assert.Equal(new[] { "WallHit", "State Racing>Crashed" }, rig.Log);
        Assert.True(Assert.Single(rig.WallHits).RestartRequired);
        Assert.Equal(4.0, rig.StateChanges[^1].Snapshot!.ElapsedSeconds, 9);
    }

    [Fact]
    public void WallHit_WhenTheCrashRuleOnlyStopsTheCar_KeepsRacing()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Log.Clear();

        rig.Controller.ReportWallHit(restartRequired: false);

        Assert.Equal(GameState.Racing, rig.Controller.State);
        Assert.True(rig.Ticks.IsRunning);
        Assert.Equal(new[] { "WallHit" }, rig.Log);
        Assert.False(Assert.Single(rig.WallHits).RestartRequired);
    }

    [Theory]
    [InlineData(GameState.MainMenu)]
    [InlineData(GameState.Countdown)]
    [InlineData(GameState.Paused)]
    [InlineData(GameState.Crashed)]
    public void ReportWallHit_WhenNotRacing_IsIgnored(GameState state)
    {
        var rig = new ControllerRig();
        rig.Reach(state);
        rig.Log.Clear();

        rig.Controller.ReportWallHit(restartRequired: true);

        Assert.Equal(state, rig.Controller.State);
        Assert.Empty(rig.Log);
    }

    [Fact]
    public void HandlerThatRestartsStraightFromACrash_SeesEventsInOrder()
    {
        var rig = new ControllerRig();
        rig.Controller.WallHit += (_, _) => rig.Controller.RestartLevel();
        rig.StartRace();
        rig.Log.Clear();

        rig.Controller.ReportWallHit(restartRequired: true);

        // The restart was asked for in the middle of the crash being announced. The view
        // still hears about the crash first and the restart second.
        Assert.Equal(
            new[] { "WallHit", "State Racing>Crashed", "State Crashed>Countdown", "Frame" },
            rig.Log);
        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.True(rig.Ticks.IsRunning);
    }

    [Fact]
    public void SubscriberAddedAfterOneThatRestarts_StillSeesEventsInOrder()
    {
        var rig = new ControllerRig();
        var lateLog = new List<string>();
        rig.Controller.WallHit += (_, _) => rig.Controller.RestartLevel();
        rig.Controller.WallHit += (_, _) => lateLog.Add("WallHit");
        rig.Controller.StateChanged += (_, e) => lateLog.Add($"State {e.Previous}>{e.Current}");
        rig.StartRace();
        lateLog.Clear();

        rig.Controller.ReportWallHit(restartRequired: true);

        // Each event reaches all of its subscribers before the next one is raised, so a
        // second listener (a sound player, say) is not told about the restart before the crash.
        Assert.Equal(new[] { "WallHit", "State Racing>Crashed", "State Crashed>Countdown" }, lateLog);
    }

    [Fact]
    public void HandlerThatThrows_DoesNotLeaveOldEventsBehind()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        bool shouldThrow = true;
        rig.Controller.WallHit += (_, _) =>
        {
            if (shouldThrow)
            {
                throw new InvalidOperationException("view bug");
            }
        };

        Assert.Throws<InvalidOperationException>(() => rig.Controller.ReportWallHit(restartRequired: true));
        shouldThrow = false;
        rig.Log.Clear();

        // The controller itself is still consistent and the next call starts with a clean queue.
        Assert.Equal(GameState.Crashed, rig.Controller.State);
        rig.Controller.ReturnToMenu();
        Assert.Equal(new[] { "State Crashed>MainMenu" }, rig.Log);
    }

    private static void FinishLevelOneIn(ControllerRig rig, double seconds)
    {
        if (rig.Controller.State == GameState.Finished)
        {
            rig.Controller.RestartLevel();
            rig.RunSeconds(GameControllerOptions.DefaultCountdownSeconds);
        }
        else
        {
            rig.StartRace();
        }

        rig.RunSeconds(seconds);
        rig.CompleteLaps(Laps);
    }
}
