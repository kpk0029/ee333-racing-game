using System.Diagnostics;
using RacingGame.Controller.Loop;

namespace RacingGame.ConsoleHarness;

/// <summary>
/// The harness's tick source for its real-clock run. It measures real time with a
/// <see cref="Stopwatch"/> and needs no UI framework, so it works on macOS and Linux.
/// </summary>
/// <remarks>
/// <see cref="Tick"/> is raised on a background thread, which is why this class lives here
/// and not in the controller: the controller is single-threaded, and a game must tick it on
/// the thread that calls it (the UI thread, for the WinForms view).
/// </remarks>
internal sealed class StopwatchTickSource : ITickSource, IDisposable
{
    private readonly object _gate = new();
    private readonly double _intervalSeconds;
    private TickRun? _run;

    /// <param name="ticksPerSecond">How often to tick. Must be positive.</param>
    public StopwatchTickSource(double ticksPerSecond = 60.0)
    {
        if (!(ticksPerSecond > 0.0) || double.IsInfinity(ticksPerSecond))
        {
            throw new ArgumentOutOfRangeException(
                nameof(ticksPerSecond), ticksPerSecond, "The tick rate must be a positive, finite number.");
        }

        _intervalSeconds = 1.0 / ticksPerSecond;
    }

    /// <inheritdoc />
    public event EventHandler<TickEventArgs>? Tick;

    /// <inheritdoc />
    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _run is not null;
            }
        }
    }

    /// <inheritdoc />
    public void Start()
    {
        lock (_gate)
        {
            if (_run is not null)
            {
                return;
            }

            var run = new TickRun();
            run.Thread = new Thread(() => Run(run))
            {
                IsBackground = true,
                Name = nameof(StopwatchTickSource),
            };

            _run = run;
            run.Thread.Start();
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        TickRun? run;

        lock (_gate)
        {
            run = _run;
            _run = null;
        }

        if (run is null)
        {
            return;
        }

        if (Thread.CurrentThread == run.Thread)
        {
            // Called from inside a Tick handler, so this is the tick thread itself. It cannot
            // wait for itself, and its loop still has to see the cancellation. It cleans up
            // its own cancellation source when the loop ends.
            run.CleansUpAfterItself = true;
            run.Cancellation.Cancel();
            return;
        }

        run.Cancellation.Cancel();
        run.Thread!.Join();
        run.Cancellation.Dispose();
    }

    /// <summary>Stops the tick thread.</summary>
    public void Dispose() => Stop();

    private void Run(TickRun run)
    {
        try
        {
            CancellationToken token = run.Cancellation.Token;
            Stopwatch clock = Stopwatch.StartNew();
            double previous = 0.0;
            double next = _intervalSeconds;

            while (!token.IsCancellationRequested)
            {
                double now = clock.Elapsed.TotalSeconds;
                double wait = next - now;

                if (wait > 0.0)
                {
                    // Sleeps until the next tick is due, or returns early when Stop() cancels.
                    token.WaitHandle.WaitOne(TimeSpan.FromSeconds(wait));
                    continue;
                }

                Tick?.Invoke(this, new TickEventArgs(now - previous));
                previous = now;

                // Schedule from the plan, not from "now", so small delays do not add up.
                // If we fell a whole interval behind, start again from now instead of bursting.
                next += _intervalSeconds;
                if (next < now)
                {
                    next = now + _intervalSeconds;
                }
            }
        }
        finally
        {
            // Set only by a Stop() made on this very thread, so it is read on the thread that wrote it.
            if (run.CleansUpAfterItself)
            {
                run.Cancellation.Dispose();
            }
        }
    }

    /// <summary>One run of the tick thread, from a Start() to the Stop() that ends it.</summary>
    private sealed class TickRun
    {
        public Thread? Thread { get; set; }

        public CancellationTokenSource Cancellation { get; } = new();

        /// <summary>
        /// True when the run was stopped from inside one of its own ticks. Stop() could not wait
        /// for the thread then, so the thread disposes <see cref="Cancellation"/> itself.
        /// </summary>
        public bool CleansUpAfterItself { get; set; }
    }
}
