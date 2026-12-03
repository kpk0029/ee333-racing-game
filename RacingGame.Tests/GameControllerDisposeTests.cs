using RacingGame.Controller;
using RacingGame.Controller.Input;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>
/// After Dispose: clock stopped, unsubscribed from ticks, all calls ignored.
/// </summary>
public class GameControllerDisposeTests
{
    private const double Step = ControllerRig.Step;

    public static TheoryData<string> PlayerCalls
    {
        get
        {
            return new TheoryData<string>
            {
                "ShowControls", "StartLevel", "StartLevelThatDoesNotExist", "Pause", "Resume", "RestartLevel", "ReturnToMenu", "Escape",
            };
        }
    }

    private static void Make(IGameController controller, string call)
    {
        switch (call)
        {
            case "ShowControls":
                controller.ShowControls();
                break;
            case "StartLevel":
                controller.StartLevel(1);
                break;
            case "StartLevelThatDoesNotExist":
                controller.StartLevel(99);
                break;
            case "Pause":
                controller.Pause();
                break;
            case "Resume":
                controller.Resume();
                break;
            case "RestartLevel":
                controller.RestartLevel();
                break;
            case "ReturnToMenu":
                controller.ReturnToMenu();
                break;
            case "Escape":
                controller.KeyDown(InputKey.Escape);
                controller.KeyUp(InputKey.Escape);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(call), call, "Not a call this test knows.");
        }
    }

    [Fact]
    public void Dispose_DuringARace_StopsTheClockAndRaisesNothing()
    {
        var rig = new ControllerRig();
        rig.Reach(GameState.Racing);
        rig.Log.Clear();

        rig.Controller.Dispose();

        Assert.False(rig.Ticks.IsRunning);
        Assert.Empty(rig.Log);
    }

    [Fact]
    public void Dispose_StopsListeningToTheTickSource()
    {
        var rig = new ControllerRig();
        rig.Reach(GameState.Racing);
        rig.RunSteps(5);
        rig.Controller.Dispose();
        rig.Log.Clear();

        // The tick source belongs to the view, which may go on using it for something else.
        rig.Ticks.Start();
        rig.RunSteps(60);

        Assert.Empty(rig.Log);
        Assert.True(rig.Ticks.IsRunning);
    }

    [Theory]
    [InlineData(GameState.MainMenu)]
    [InlineData(GameState.Paused)]
    [InlineData(GameState.Finished)]
    public void Dispose_WhenTheClockIsNotRunning_LeavesTheTickSourceAsItIs(GameState state)
    {
        var rig = new ControllerRig();
        rig.Reach(state);

        // Something other than this controller has started the source.
        rig.Ticks.Start();
        rig.Controller.Dispose();

        Assert.True(rig.Ticks.IsRunning);
    }

    [Fact]
    public void Dispose_Twice_IsHarmless()
    {
        var rig = new ControllerRig();
        rig.Reach(GameState.Countdown);

        rig.Controller.Dispose();
        rig.Ticks.Start();
        rig.Controller.Dispose();

        // The second call did not stop a source the first one had already let go of.
        Assert.True(rig.Ticks.IsRunning);
    }

    [Theory]
    [MemberData(nameof(PlayerCalls))]
    public void AfterDispose_InTheMenu_EveryCallIsIgnored(string call)
    {
        var rig = new ControllerRig();
        rig.Controller.Dispose();

        Make(rig.Controller, call);

        Assert.Empty(rig.Log);
        Assert.Equal(GameState.MainMenu, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
    }

    [Theory]
    [MemberData(nameof(PlayerCalls))]
    public void AfterDispose_DuringARace_EveryCallIsIgnored(string call)
    {
        var rig = new ControllerRig();
        rig.Reach(GameState.Racing);
        rig.Controller.Dispose();
        rig.Log.Clear();

        Make(rig.Controller, call);

        Assert.Empty(rig.Log);
        Assert.False(rig.Ticks.IsRunning);
    }

    [Fact]
    public void AfterDispose_WhilePaused_ResumeIsIgnored()
    {
        var rig = new ControllerRig();
        rig.Reach(GameState.Paused);
        rig.Controller.Dispose();
        rig.Log.Clear();

        rig.Controller.Resume();

        Assert.Empty(rig.Log);
        Assert.Equal(GameState.Paused, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
    }

    [Fact]
    public void AfterDispose_WhatTheRaceRulesReportIsIgnoredToo()
    {
        var rig = new ControllerRig();
        rig.Reach(GameState.Racing);
        rig.RunSteps(1);
        rig.Controller.Dispose();
        rig.Log.Clear();

        rig.Controller.ReportWallHit(restartRequired: true);
        rig.CompleteLaps(TestTracks.Laps);

        Assert.Empty(rig.Log);
        Assert.Null(rig.Controller.Levels[0].BestTimeSeconds);
        Assert.False(rig.Controller.Levels[1].IsUnlocked);
    }

    [Fact]
    public void Dispose_FromInsideAHandler_RaisesNothingMore()
    {
        var rig = new ControllerRig();
        rig.Controller.StateChanged += (_, e) =>
        {
            if (e.Current == GameState.Countdown)
            {
                rig.Controller.Dispose();
            }
        };

        rig.Controller.StartLevel(1);

        // The state change had already reached the view. The frame queued behind it is dropped.
        Assert.Equal(new[] { "State MainMenu>Countdown" }, rig.Log);
        Assert.False(rig.Ticks.IsRunning);
    }

    [Fact]
    public void ANewControllerOnTheSameTickSource_IsNotDisturbedByTheOneBeforeIt()
    {
        var ticks = new ManualTickSource();
        var options = new GameControllerOptions
        {
            TracksFolder = TestTracks.Folder,
            ProgressFile = null,
            CountdownSeconds = 0.0,
        };

        var first = new GameController(ticks, options);
        int framesFromTheFirst = 0;
        first.StartLevel(1);
        first.FrameReady += (_, _) => framesFromTheFirst++;
        first.Dispose();

        // The view starts a new game on the timer it already has.
        using IGameController second = new GameController(ticks, options);
        RaceSnapshot? latest = null;
        second.FrameReady += (_, e) => latest = e.Snapshot;
        second.StartLevel(1);
        for (int tick = 0; tick < 10; tick++)
        {
            ticks.Fire(Step);
        }

        Assert.Equal(0, framesFromTheFirst);
        Assert.NotNull(latest);
        Assert.Equal(10 * Step, latest.ElapsedSeconds, 9);
        Assert.True(ticks.IsRunning);
    }
}
