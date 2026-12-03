using System.Diagnostics;
using System.Globalization;
using RacingGame.Controller.Input;
using RacingGame.Controller.Loop;

namespace RacingGame.ConsoleHarness;

/// <summary>
/// Headless smoke test for the controller (input, loop, GameController, tracks, progress).
/// Run: dotnet run --project RacingGame.ConsoleHarness
/// </summary>
internal static class Program
{
    private static int Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        RunScriptedInput();
        Console.WriteLine();
        bool realTimeOk = RunRealTime();
        bool stopInsideOk = RunStopFromInsideATick();
        Console.WriteLine();
        bool sessionOk = ControllerSession.Run();
        Console.WriteLine();
        bool tracksOk = TrackReport.Run();
        Console.WriteLine();
        bool progressOk = ProgressReport.Run();

        if (realTimeOk && stopInsideOk && sessionOk && tracksOk && progressOk)
        {
            return 0;
        }
        else
        {
            return 1;
        }
    }

    /// <summary>
    /// Plays scripted key events on simulated time. Deterministic output.
    /// </summary>
    private static void RunScriptedInput()
    {
        Console.WriteLine("1. Scripted keys, simulated time");
        Console.WriteLine();

        var keyboard = new KeyboardInputSource();
        IInputSource input = new CompositeInputSource(keyboard);
        var ramp = new SteeringRamp();

        float steerTarget = 0f;
        ControlInput latest = ControlInput.None;

        // One sim step. Physics/collision/laps go here later.
        var loop = new GameLoop(stepSeconds =>
        {
            ControlInput raw = input.Poll();
            steerTarget = raw.Steer;
            latest = raw.WithSteer(ramp.Step(raw.Steer, stepSeconds));
        });

        var script = new Queue<(double Time, string Label, Action Apply)>();
        script.Enqueue((0.00, "W down", () => keyboard.KeyDown(InputKey.W)));
        script.Enqueue((0.50, "D down", () => keyboard.KeyDown(InputKey.D)));
        script.Enqueue((1.00, "D up, A down", () =>
        {
            keyboard.KeyUp(InputKey.D);
            keyboard.KeyDown(InputKey.A);
        }));
        script.Enqueue((1.50, "W up, S down", () =>
        {
            keyboard.KeyUp(InputKey.W);
            keyboard.KeyDown(InputKey.S);
        }));
        script.Enqueue((2.00, "window loses focus (ReleaseAll)", keyboard.ReleaseAll));

        const double EndSeconds = 2.5;
        const double Tolerance = 1e-9;
        const int StepsPerRow = 15; // one row every 0.25 s

        Console.WriteLine("  t (s)  throttle  brake  steer target  steer   event");
        Console.WriteLine("  -----  --------  -----  ------------  ------  -----");

        while (loop.SimulatedSeconds < EndSeconds - Tolerance)
        {
            string label = string.Empty;
            while (script.Count > 0 && script.Peek().Time <= loop.SimulatedSeconds + Tolerance)
            {
                (double _, string eventLabel, Action apply) = script.Dequeue();
                apply();
                if (label.Length == 0)
                {
                    label = eventLabel;
                }
                else
                {
                    label = $"{label}; {eventLabel}";
                }
            }

            loop.Advance(loop.StepSeconds);

            if (label.Length > 0 || loop.TotalSteps % StepsPerRow == 0)
            {
                Console.WriteLine(
                    $"  {loop.SimulatedSeconds,5:0.000}  {latest.Throttle,8:0.0}  {latest.Brake,5:0.0}" +
                    $"  {steerTarget,12:+0.0;-0.0;0.0}  {latest.Steer,6:+0.000;-0.000;0.000}  {label}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"  {loop.TotalSteps} steps for {loop.SimulatedSeconds:0.00} s of simulated time.");
    }

    /// <summary>
    /// Runs on a real clock and checks sim time keeps up.
    /// </summary>
    private static bool RunRealTime()
    {
        const double RunSeconds = 2.0;
        const double AllowedDriftSeconds = 0.1;

        Console.WriteLine($"2. Real clock, 60 ticks per second for {RunSeconds:0.0} s");
        Console.WriteLine();

        int ticks = 0;
        double shortestTick = double.MaxValue;
        double longestTick = 0.0;

        var loop = new GameLoop(_ => { });

        using var tickSource = new StopwatchTickSource(60.0);
        tickSource.Tick += (_, e) =>
        {
            ticks++;
            shortestTick = Math.Min(shortestTick, e.ElapsedSeconds);
            longestTick = Math.Max(longestTick, e.ElapsedSeconds);
        };
        loop.Attach(tickSource);

        Stopwatch wall = Stopwatch.StartNew();
        tickSource.Start();
        Thread.Sleep(TimeSpan.FromSeconds(RunSeconds));
        tickSource.Stop();
        wall.Stop();
        loop.Detach();

        if (ticks == 0)
        {
            Console.WriteLine("  PROBLEM: the tick source never ticked.");
            return false;
        }

        double wallSeconds = wall.Elapsed.TotalSeconds;
        double drift = Math.Abs(loop.SimulatedSeconds - wallSeconds);

        Console.WriteLine($"  ticks           {ticks}");
        Console.WriteLine($"  tick interval   {shortestTick * 1000.0:0.00} ms to {longestTick * 1000.0:0.00} ms");
        Console.WriteLine($"  steps           {loop.TotalSteps}");
        Console.WriteLine($"  simulated time  {loop.SimulatedSeconds:0.000} s");
        Console.WriteLine($"  wall time       {wallSeconds:0.000} s");
        Console.WriteLine();

        bool ok = drift <= AllowedDriftSeconds;
        if (ok)
        {
            Console.WriteLine("  OK: simulated time tracks the real clock.");
        }
        else
        {
            Console.WriteLine($"  PROBLEM: simulated time is {drift:0.000} s away from the real clock.");
        }

        return ok;
    }

    /// <summary>
    /// Checks the tick source can be stopped from inside a tick (like at race end) and restarted.
    /// </summary>
    private static bool RunStopFromInsideATick()
    {
        const int StopOnTick = 3;
        TimeSpan patience = TimeSpan.FromSeconds(2);

        int ticks = 0;
        using var stopped = new ManualResetEventSlim();
        using var tickedAgain = new ManualResetEventSlim();
        using var tickSource = new StopwatchTickSource(60.0);
        tickSource.Tick += (_, _) =>
        {
            int count = Interlocked.Increment(ref ticks);
            if (count == StopOnTick)
            {
                tickSource.Stop();
                stopped.Set();
            }
            else if (count > StopOnTick)
            {
                tickedAgain.Set();
            }
        };

        tickSource.Start();
        bool stoppedInTime = stopped.Wait(patience);

        // Wait long enough that extra ticks would show up.
        Thread.Sleep(TimeSpan.FromSeconds(0.1));
        bool stayedStopped = Volatile.Read(ref ticks) == StopOnTick && !tickSource.IsRunning;

        tickSource.Start();
        bool startedAgain = tickedAgain.Wait(patience);
        tickSource.Stop();

        bool ok = stoppedInTime && stayedStopped && startedAgain;
        if (ok)
        {
            Console.WriteLine("  OK: a tick handler can stop the source, and it starts again afterwards.");
        }
        else
        {
            Console.WriteLine(
                $"  PROBLEM: stopped from inside a tick: {stoppedInTime}, stayed stopped: {stayedStopped}, started again: {startedAgain}.");
        }

        return ok;
    }
}
