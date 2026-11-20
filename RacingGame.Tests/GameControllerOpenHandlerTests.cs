using RacingGame.Controller;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>
/// While a view handler is still running, the game stands still. A handler that shows a
/// message box does not return until the box is closed, and the box's own message loop lets
/// the timer go on ticking in the meantime. Those ticks must not move the countdown or the
/// race along behind the box.
/// </summary>
public sealed class GameControllerOpenHandlerTests : IDisposable
{
    private const double Step = ControllerRig.Step;

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>
    /// Stands in for a message box left open for this many ticks: the timer keeps firing
    /// from inside the handler, as it does from a message box's own message loop.
    /// </summary>
    private static void KeepOpen(ControllerRig rig, int ticks) => rig.RunSteps(ticks);

    [Fact]
    public void WarningShownWhenALevelStarts_TheCountdownWaitsForTheBoxToClose()
    {
        // The warning is raised by the same StartLevel call that starts the clock.
        TestTracks.WriteAll(_folder.FullPath);
        TestTracks.Write(_folder.FullPath, 1, TestTracks.Level(1).Text("author", "Keller"));
        var rig = new ControllerRig(tracksFolder: _folder.FullPath);
        rig.Controller.ErrorOccurred += (_, _) => KeepOpen(rig, ticks: 300);

        rig.Controller.StartLevel(1);

        // The box was open for five seconds, longer than the whole countdown.
        Assert.Equal(GameState.Countdown, rig.Controller.State);
        Assert.Equal(new[] { "Warning", "State MainMenu>Countdown", "Frame" }, rig.Log);

        // Once it is closed the countdown still runs its full three seconds.
        rig.RunSteps(179);
        Assert.Equal(GameState.Countdown, rig.Controller.State);

        rig.RunSteps(1);
        Assert.Equal(GameState.Racing, rig.Controller.State);
        Assert.Equal(0.0, rig.LastFrame.ElapsedSeconds);
    }

    [Fact]
    public void HandlerStillOpenDuringARace_TheRaceClockWaitsForIt()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(10);
        rig.Controller.LapCompleted += (_, e) =>
        {
            if (e.LapNumber == 1)
            {
                KeepOpen(rig, ticks: 600);
            }
        };
        rig.Log.Clear();

        rig.Controller.ReportLapCompleted();

        Assert.Equal(new[] { "Lap 1" }, rig.Log);
        Assert.Equal(GameState.Racing, rig.Controller.State);

        rig.RunSeconds(5);
        rig.Controller.ReportLapCompleted();

        // The ten seconds the handler was open are in neither the lap time nor the total.
        Assert.Equal(5.0, rig.Laps[1].LapSeconds, 9);
        Assert.Equal(15.0, rig.Laps[1].TotalSeconds, 9);
    }

    [Fact]
    public void HandlerStillOpenOnAFrame_TicksBehindItAreNotSimulated()
    {
        // This time the event is raised from inside a tick, not from a call the view made.
        var rig = new ControllerRig();
        rig.StartRace();
        bool boxShown = false;
        rig.Controller.FrameReady += (_, _) =>
        {
            if (!boxShown)
            {
                boxShown = true;
                KeepOpen(rig, ticks: 120);
            }
        };
        int framesBefore = rig.Frames.Count;

        rig.RunSteps(1);

        Assert.Equal(framesBefore + 1, rig.Frames.Count);
        Assert.Equal(Step, rig.LastFrame.ElapsedSeconds, 9);
        Assert.Equal(GameState.Racing, rig.Controller.State);
    }

    [Fact]
    public void FirstTickAfterTheHandlerReturns_CountsForOneStepAtMost()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(10);
        rig.Controller.LapCompleted += (_, _) => KeepOpen(rig, ticks: 600);
        rig.Controller.ReportLapCompleted();

        // The timer reports a long gap. None of the time the handler was open is made up afterwards.
        rig.Ticks.Fire(0.2);

        Assert.Equal(10.0 + Step, rig.LastFrame.ElapsedSeconds, 9);
    }

    [Fact]
    public void HandlerThatReturnsStraightAway_ChangesNothingAboutTheNextTick()
    {
        // No tick arrived while the handler ran, so nothing was held back and the next tick counts in full.
        var rig = new ControllerRig();
        rig.StartRace();
        rig.RunSeconds(10);
        rig.Controller.ReportLapCompleted();

        rig.Ticks.Fire(0.2);

        Assert.Equal(10.0 + (12 * Step), rig.LastFrame.ElapsedSeconds, 9);
    }
}
