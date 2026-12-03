using RacingGame.Controller;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>Countdown, race clock, pause and the time limit.</summary>
public class GameControllerClockTests
{
    private const double Step = ControllerRig.Step;
    private const int LimitSteps = (int)TestTracks.TimeLimitSeconds * ControllerRig.StepsPerSecond;

    private static GameControllerOptions NoCountdown
    {
        get { return new GameControllerOptions { CountdownSeconds = 0.0 }; }
    }

    [Fact]
    public void Countdown_LastsExactlyThreeSeconds()
    {
        var rig = new ControllerRig();
        rig.Controller.StartLevel(1);

        rig.RunSteps(179);
        Assert.Equal(GameState.Countdown, rig.Controller.State);

        rig.RunSteps(1);
        Assert.Equal(GameState.Racing, rig.Controller.State);
    }

    [Fact]
    public void Countdown_CountsDownWhileTheRaceClockWaits()
    {
        var rig = new ControllerRig();
        rig.Controller.StartLevel(1);

        rig.RunSeconds(1);

        Assert.Equal(2.0, rig.LastFrame.CountdownSecondsRemaining, 9);
        Assert.Equal(0.0, rig.LastFrame.ElapsedSeconds);
    }

    [Fact]
    public void Countdown_AtZero_RaceStartsWithTheClockAtZero()
    {
        var rig = new ControllerRig();
        rig.Controller.StartLevel(1);
        rig.RunSteps(179);
        rig.Log.Clear();

        rig.RunSteps(1);

        Assert.Equal(new[] { "State Countdown>Racing", "Frame" }, rig.Log);
        Assert.Equal(GameState.Racing, rig.LastFrame.State);
        Assert.Equal(0.0, rig.LastFrame.CountdownSecondsRemaining);
        Assert.Equal(0.0, rig.LastFrame.ElapsedSeconds);
    }

    [Fact]
    public void CountdownTurnedOff_StartLevel_GoesStraightToRacing()
    {
        var rig = new ControllerRig(NoCountdown);

        rig.Controller.StartLevel(1);

        Assert.Equal(GameState.Racing, rig.Controller.State);
        Assert.Equal(new[] { "State MainMenu>Racing", "Frame" }, rig.Log);
    }

    [Fact]
    public void ShortCountdown_RoundsUpToAWholeStep()
    {
        var rig = new ControllerRig(new GameControllerOptions { CountdownSeconds = 0.001 });

        rig.Controller.StartLevel(1);
        Assert.Equal(GameState.Countdown, rig.Controller.State);

        rig.RunSteps(1);
        Assert.Equal(GameState.Racing, rig.Controller.State);
    }

    [Fact]
    public void Racing_ClockAdvancesOneStepPerStep()
    {
        var rig = new ControllerRig();
        rig.StartRace();

        rig.RunSteps(60);
        Assert.Equal(1.0, rig.LastFrame.ElapsedSeconds, 9);

        rig.RunSteps(30);
        Assert.Equal(1.5, rig.LastFrame.ElapsedSeconds, 9);
        Assert.Equal(88.5, rig.LastFrame.RemainingSeconds, 9);
    }

    [Fact]
    public void Racing_OneFramePerTick()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        int framesBefore = rig.Frames.Count;

        rig.RunSteps(10);

        Assert.Equal(framesBefore + 10, rig.Frames.Count);
    }

    [Fact]
    public void Racing_TickTooShortForAStep_SendsNoFrame()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSteps(1);
        int framesBefore = rig.Frames.Count;

        rig.Ticks.Fire(Step / 4);

        Assert.Equal(framesBefore, rig.Frames.Count);
    }

    [Fact]
    public void Pause_FreezesTheClockAndStopsTheTicks()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(2);
        int framesBefore = rig.Frames.Count;

        rig.Controller.Pause();

        Assert.Equal(GameState.Paused, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
        RaceSnapshot atPause = rig.StateChanges[rig.StateChanges.Count - 1].Snapshot!;
        Assert.Equal(GameState.Paused, atPause.State);
        Assert.Equal(2.0, atPause.ElapsedSeconds, 9);

        // Time going by on a source that something else keeps running changes nothing.
        rig.Ticks.Start();
        rig.RunSeconds(30);
        Assert.Equal(framesBefore, rig.Frames.Count);
        Assert.Equal(GameState.Paused, rig.Controller.State);
    }

    [Fact]
    public void Resume_CarriesOnFromTheSameTime()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(2);
        rig.Controller.Pause();

        rig.Controller.Resume();
        rig.RunSeconds(1);

        Assert.Equal(GameState.Racing, rig.Controller.State);
        Assert.True(rig.Ticks.IsRunning);
        Assert.Equal(3.0, rig.LastFrame.ElapsedSeconds, 9);
    }

    [Fact]
    public void FirstTickAfterAStart_CountsForOneStepAtMost()
    {
        var rig = new ControllerRig(NoCountdown);
        rig.Controller.StartLevel(1);

        // A real timer may report a long gap on its first tick.
        rig.Ticks.Fire(0.25);
        Assert.Equal(Step, rig.LastFrame.ElapsedSeconds, 9);

        // Later ticks count in full: 0.25 s is 15 steps.
        rig.Ticks.Fire(0.25);
        Assert.Equal(16 * Step, rig.LastFrame.ElapsedSeconds, 9);
    }

    [Fact]
    public void FirstTickAfterAResume_CountsForOneStepAtMost()
    {
        var rig = new ControllerRig(NoCountdown);
        rig.Controller.StartLevel(1);
        rig.RunSteps(10);
        rig.Controller.Pause();
        rig.Controller.Resume();

        rig.Ticks.Fire(0.25);

        Assert.Equal(11 * Step, rig.LastFrame.ElapsedSeconds, 9);
    }

    [Fact]
    public void LongStall_IsCappedAtAQuarterSecond()
    {
        var rig = new ControllerRig(NoCountdown);
        rig.Controller.StartLevel(1);
        rig.RunSteps(1);

        rig.Ticks.Fire(5.0);

        Assert.Equal(16 * Step, rig.LastFrame.ElapsedSeconds, 9);
    }

    [Fact]
    public void TimeLimit_ExactlyOnTheLimit_IsStillRacing()
    {
        var rig = new ControllerRig();
        rig.StartRace();

        rig.RunSteps(LimitSteps);

        Assert.Equal(GameState.Racing, rig.Controller.State);
        Assert.Equal(TestTracks.TimeLimitSeconds, rig.LastFrame.ElapsedSeconds, 6);
    }

    [Fact]
    public void TimeLimit_OneStepPast_FailsTheRace()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSteps(LimitSteps);
        rig.Log.Clear();

        rig.RunSteps(1);

        Assert.Equal(GameState.Failed, rig.Controller.State);
        Assert.False(rig.Ticks.IsRunning);
        Assert.Equal(new[] { "State Racing>Failed", "Frame" }, rig.Log);

        RaceSnapshot atFailure = rig.StateChanges[rig.StateChanges.Count - 1].Snapshot!;
        Assert.Equal(GameState.Failed, atFailure.State);
        Assert.True(atFailure.ElapsedSeconds > atFailure.TimeLimitSeconds);
        Assert.Equal(0.0, atFailure.RemainingSeconds);
        Assert.Equal(atFailure, rig.LastFrame);
    }

    [Fact]
    public void TimeLimit_ReachedInsideACatchUpTick_StopsTheClockOnThatStep()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSteps(LimitSteps - 5);

        // 15 steps in one tick; the sixth one crosses the limit and the rest do nothing.
        rig.Ticks.Fire(0.25);

        Assert.Equal(GameState.Failed, rig.Controller.State);
        Assert.Equal((LimitSteps + 1) * Step, rig.LastFrame.ElapsedSeconds, 9);
    }

    [Fact]
    public void TimeSpentPaused_DoesNotCountTowardTheLimit()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(89);
        rig.Controller.Pause();
        rig.Ticks.Start();
        rig.RunSeconds(60);

        rig.Controller.Resume();
        rig.RunSeconds(0.5);
        Assert.Equal(GameState.Racing, rig.Controller.State);

        rig.RunSeconds(0.6);
        Assert.Equal(GameState.Failed, rig.Controller.State);
    }

    [Fact]
    public void TimeSpentInTheCountdown_DoesNotCountTowardTheLimit()
    {
        var rig = new ControllerRig();
        rig.StartRace();

        rig.RunSteps(LimitSteps - 1);

        Assert.Equal(GameState.Racing, rig.Controller.State);
    }

    [Fact]
    public void HandlerThatRestartsWhenTimeRunsOut_SeesEventsInOrder()
    {
        var rig = new ControllerRig();
        rig.Controller.StateChanged += (_, e) =>
        {
            if (e.Current == GameState.Failed)
            {
                rig.Controller.RestartLevel();
            }
        };
        rig.StartRace();
        rig.RunSteps(LimitSteps);
        rig.Log.Clear();

        rig.RunSteps(1);

        Assert.Equal(
            new[] { "State Racing>Failed", "Frame", "State Failed>Countdown", "Frame" },
            rig.Log);
        Assert.Equal(GameState.Failed, rig.Frames[rig.Frames.Count - 2].State);
        Assert.Equal(GameState.Countdown, rig.Frames[rig.Frames.Count - 1].State);
        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.True(rig.Ticks.IsRunning);
    }
}
