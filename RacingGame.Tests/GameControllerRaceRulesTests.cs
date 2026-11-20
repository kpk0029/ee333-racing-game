using RacingGame.Controller;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>
/// What the race rules report from inside a step. The rules arrive in milestone 5; until then
/// <see cref="GameController.RaceRulesStandIn"/> lets a test report a lap or a wall hit at the
/// point in the step where the rules will run.
/// </summary>
public class GameControllerRaceRulesTests
{
    private const double Step = ControllerRig.Step;
    private const int Laps = TestTracks.Laps;
    private const int LimitSteps = (int)TestTracks.TimeLimitSeconds * ControllerRig.StepsPerSecond;

    // ----- when the rules run

    [Fact]
    public void Rules_RunOnceInEveryRaceStep_AndNeverDuringTheCountdownOrAPause()
    {
        var rig = new ControllerRig();
        int calls = 0;
        rig.Controller.RaceRulesStandIn = () => calls++;

        rig.StartRace();
        Assert.Equal(0, calls);

        rig.RunSteps(10);
        Assert.Equal(10, calls);

        rig.Controller.Pause();
        rig.Ticks.Start();
        rig.RunSteps(10);
        Assert.Equal(10, calls);
    }

    // ----- events are raised between steps, never inside one

    [Fact]
    public void LapReportedInsideAStep_ReachesTheViewOnlyWhenTheTickIsDone()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Log.Clear();
        int eventsSeenInsideTheStep = -1;
        rig.Controller.RaceRulesStandIn = () =>
        {
            rig.Controller.RaceRulesStandIn = null;
            rig.Controller.ReportLapCompleted();
            eventsSeenInsideTheStep = rig.Log.Count;
        };

        rig.RunSteps(1);

        Assert.Equal(0, eventsSeenInsideTheStep);
        Assert.Equal(new[] { "Lap 1", "Frame" }, rig.Log);
        Assert.Equal(Step, rig.Laps[0].TotalSeconds, 9);

        // The frame is the picture after the whole tick, so it already shows the next lap.
        Assert.Equal(2, rig.LastFrame.CurrentLap);
    }

    [Fact]
    public void WallHitThatEndsTheAttemptInsideAStep_TheRestOfTheTickDoesNothing()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSteps(1); // the first tick after a start counts for one step at most
        rig.Log.Clear();
        int calls = 0;
        rig.Controller.RaceRulesStandIn = () =>
        {
            calls++;
            rig.Controller.ReportWallHit(restartRequired: true);
        };

        rig.Ticks.Fire(0.25); // room for 15 steps

        Assert.Equal(1, calls);
        Assert.Equal(new[] { "WallHit", "State Racing>Crashed", "Frame" }, rig.Log);
        Assert.Equal(GameState.Crashed, rig.LastFrame.State);
        Assert.Equal(2 * Step, rig.LastFrame.ElapsedSeconds, 9);
    }

    [Fact]
    public void HandlerThatRestartsFromAWallHitReportedInsideAStep_RunsAfterTheTick()
    {
        var rig = new ControllerRig();
        rig.Controller.WallHit += (_, _) => rig.Controller.RestartLevel();
        rig.StartRace();
        rig.RunSteps(1);
        rig.Log.Clear();
        rig.Controller.RaceRulesStandIn = () =>
        {
            rig.Controller.RaceRulesStandIn = null;
            rig.Controller.ReportWallHit(restartRequired: true);
        };

        rig.Ticks.Fire(0.25);

        // The handler ran once the tick had finished, not in the middle of the step. So the
        // view gets the frame for the crash before it hears anything about the restart.
        Assert.Equal(
            new[] { "WallHit", "State Racing>Crashed", "Frame", "State Crashed>Countdown", "Frame" },
            rig.Log);
        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.Equal(GameControllerOptions.DefaultCountdownSeconds, rig.LastFrame.CountdownSecondsRemaining, 9);
    }

    [Fact]
    public void StepThatThrows_DoesNotLeaveItsEventsBehind()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSteps(1);
        rig.Controller.RaceRulesStandIn = () =>
        {
            rig.Controller.ReportWallHit(restartRequired: false);
            throw new InvalidOperationException("a mistake in the rules");
        };

        Assert.Throws<InvalidOperationException>(() => rig.RunSteps(1));
        rig.Controller.RaceRulesStandIn = null;
        rig.Log.Clear();

        // The wall hit belonged to a tick that never finished. The next call starts clean.
        rig.Controller.Pause();
        Assert.Equal(new[] { "State Racing>Paused" }, rig.Log);
    }

    // ----- the time limit

    [Fact]
    public void LapOnTheLastStepInsideTheLimit_FinishesTheRace()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSteps(LimitSteps - 1);
        rig.CompleteLaps(Laps - 1);
        rig.Controller.RaceRulesStandIn = () => rig.Controller.ReportLapCompleted();

        rig.RunSteps(1); // the last step the limit has room for

        Assert.Equal(GameState.Finished, rig.Controller.State);
        Assert.Equal(TestTracks.TimeLimitSeconds, rig.Controller.Levels[0].BestTimeSeconds!.Value, 9);
        Assert.True(rig.Controller.Levels[1].IsUnlocked);
    }

    [Fact]
    public void LapOnTheFirstStepPastTheLimit_IsTooLate()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSteps(LimitSteps);
        rig.CompleteLaps(Laps - 1);
        int calls = 0;
        rig.Controller.RaceRulesStandIn = () =>
        {
            calls++;
            rig.Controller.ReportLapCompleted();
        };
        rig.Log.Clear();

        rig.RunSteps(1); // one step past the limit

        // A step past the limit is not raced at all, so no lap can be completed on it and
        // no best time can ever be above the limit.
        Assert.Equal(GameState.Failed, rig.Controller.State);
        Assert.Equal(0, calls);
        Assert.Equal(new[] { "State Racing>Failed", "Frame" }, rig.Log);
        Assert.Equal(Laps - 1, rig.Laps.Count);
        Assert.Null(rig.Controller.Levels[0].BestTimeSeconds);
        Assert.False(rig.Controller.Levels[1].IsUnlocked);
    }

    // ----- a lap takes time

    [Fact]
    public void LapReportedBeforeTheRaceHasRunAStep_IsRefused()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Log.Clear();

        var ex = Assert.Throws<InvalidOperationException>(() => rig.Controller.ReportLapCompleted());

        Assert.Contains("before the race has run a step", ex.Message);
        Assert.Empty(rig.Log);
        Assert.Equal(GameState.Racing, rig.Controller.State);

        rig.RunSteps(1);
        Assert.Equal(1, rig.LastFrame.CurrentLap);
    }
}
