using RacingGame.Controller;
using RacingGame.Controller.Input;

namespace RacingGame.ConsoleHarness;

/// <summary>
/// Uses <see cref="GameController"/> the way the view will: method calls and key events go
/// in, events come out. No window, no model, simulated time.
/// </summary>
internal static class ControllerSession
{
    private static readonly GameState[] ExpectedStates =
    {
        GameState.MainMenu, GameState.Controls, GameState.MainMenu, GameState.Countdown,
        GameState.Racing, GameState.Paused, GameState.Racing, GameState.Failed,
        GameState.Countdown, GameState.MainMenu,
    };

    public static bool Run()
    {
        Console.WriteLine("3. GameController, scripted session, simulated time");
        Console.WriteLine();

        var clock = new ScriptedTickSource();

        // Progress is kept in memory here, so the run starts the same way every time and
        // leaves the player's real progress file alone.
        using IGameController controller = new GameController(clock, new GameControllerOptions { ProgressFile = null });

        var visited = new List<GameState> { controller.State };
        RaceSnapshot? latest = null;

        controller.StateChanged += (_, e) =>
        {
            visited.Add(e.Current);
            string raceClock = string.Empty;
            if (e.Snapshot is not null)
            {
                raceClock = $"  (race clock {e.Snapshot.ElapsedSeconds:0.000} s)";
            }

            Console.WriteLine($"      -> {e.Previous} to {e.Current}{raceClock}");
        };
        controller.FrameReady += (_, e) => latest = e.Snapshot;
        controller.ErrorOccurred += (_, e) => Console.WriteLine($"      -> {e.Severity}: {e.Message}");

        Say("StartLevel(2) before level 1 has been finished");
        controller.StartLevel(2);

        Say("ShowControls()");
        controller.ShowControls();

        Say("Esc");
        PressEscape(controller);

        Say("StartLevel(1)");
        controller.StartLevel(1);

        Say("3.0 s go by");
        clock.Advance(3.0);

        Say("W and D held, 0.5 s go by");
        controller.KeyDown(InputKey.W);
        controller.KeyDown(InputKey.D);
        clock.Advance(0.5);
        PrintFrame(latest);

        Say("Esc");
        PressEscape(controller);

        Say("10.0 s go by");
        clock.Advance(10.0);
        double clockWhilePaused = double.NaN;
        if (latest is not null)
        {
            clockWhilePaused = latest.ElapsedSeconds;
        }

        Console.WriteLine($"      tick source running: {clock.IsRunning}, race clock still {clockWhilePaused:0.000} s");

        Say("Esc");
        PressEscape(controller);

        Say("window loses focus (ReleaseAllKeys), 90.0 s go by");
        controller.ReleaseAllKeys();
        clock.Advance(90.0);
        PrintFrame(latest);

        Say("RestartLevel()");
        controller.RestartLevel();

        Say("ReturnToMenu()");
        controller.ReturnToMenu();

        Console.WriteLine();

        bool statesOk = visited.SequenceEqual(ExpectedStates);
        bool pauseOk = Math.Abs(clockWhilePaused - 0.5) < 1e-9;
        bool stoppedOk = !clock.IsRunning;

        if (statesOk && pauseOk && stoppedOk)
        {
            Console.WriteLine("  OK: the session went through the expected states and the pause froze the clock.");
            return true;
        }

        if (!statesOk)
        {
            Console.WriteLine($"  PROBLEM: states were {string.Join(", ", visited)}.");
        }

        if (!pauseOk)
        {
            Console.WriteLine($"  PROBLEM: the race clock moved while paused ({clockWhilePaused:0.000} s).");
        }

        if (!stoppedOk)
        {
            Console.WriteLine("  PROBLEM: the tick source is still running in the main menu.");
        }

        return false;
    }

    private static void Say(string step)
    {
        Console.WriteLine($"  {step}");
    }

    private static void PressEscape(IGameController controller)
    {
        controller.KeyDown(InputKey.Escape);
        controller.KeyUp(InputKey.Escape);
    }

    private static void PrintFrame(RaceSnapshot? frame)
    {
        if (frame is null)
        {
            Console.WriteLine("      no frame yet");
            return;
        }

        Console.WriteLine(
            $"      frame: {frame.State}, race clock {frame.ElapsedSeconds:0.000} s of {frame.TimeLimitSeconds:0} s," +
            $" lap {frame.CurrentLap}/{frame.TotalLaps}, throttle {frame.Input.Throttle:0.0}," +
            $" steer {frame.Input.Steer:+0.000;-0.000;0.000}");
    }
}
