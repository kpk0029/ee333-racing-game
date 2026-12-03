using System.Diagnostics;
using RacingGame.Controller.Loop;

namespace RacingGame.ConsoleHarness;

/// <summary>
/// Stopwatch-based tick source for the harness. No UI dependency, so it runs on Mac/Linux.
/// </summary>
/// <remarks>
/// Ticks on a background thread, so it's harness-only. The real game has to tick on the
/// UI thread.
/// </remarks>
internal sealed class StopwatchTickSource : ITickSource, IDisposable
{
    private readonly object _gate = new object();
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
            // Stop() called from a Tick handler (on the tick thread). Can't join ourselves,
            // so the loop disposes its own cancellation source when it exits.
            run.CleansUpAfterItself = true;
            run.Cancellation.Cancel();
            return;
        }

        run.Cancellation.Cancel();
        run.Thread!.Join();
        run.Cancellation.Dispose();
    }

    /// <summary>Stops the tick thread.</summary>
    public void Dispose()
    {
        Stop();
    }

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
                    // Wait for the next tick or cancellation.
                    token.WaitHandle.WaitOne(TimeSpan.FromSeconds(wait));
                    continue;
                }

                EventHandler<TickEventArgs>? handler = Tick;
                if (handler is not null)
                {
                    handler(this, new TickEventArgs(now - previous));
                }

                previous = now;

                // Schedule off the planned time so drift doesn't add up. If we're a full
                // interval behind, resync instead of bursting.
                next += _intervalSeconds;
                if (next < now)
                {
                    next = now + _intervalSeconds;
                }
            }
        }
        finally
        {
            // Only set by Stop() on this thread.
            if (run.CleansUpAfterItself)
            {
                run.Cancellation.Dispose();
            }
        }
    }

    /// <summary>One Start()..Stop() run of the tick thread.</summary>
    private sealed class TickRun
    {
        public Thread? Thread { get; set; }

        public CancellationTokenSource Cancellation { get; } = new CancellationTokenSource();

        /// <summary>
        /// True if stopped from inside a tick; the thread then disposes <see cref="Cancellation"/> itself.
        /// </summary>
        public bool CleansUpAfterItself { get; set; }
    }
}
