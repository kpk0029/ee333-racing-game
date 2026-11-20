using System.Diagnostics;

namespace RacingGame.Controller.Loop;

/// <summary>
/// A tick source for headless runs (the console harness). It measures real time with a
/// <see cref="Stopwatch"/> and needs no UI framework, so it works on macOS and Linux.
/// </summary>
/// <remarks>
/// <see cref="Tick"/> is raised on a background thread. The WinForms view should use its
/// own UI-thread tick source instead, so that redraws need no cross-thread calls.
/// </remarks>
public sealed class StopwatchTickSource : ITickSource, IDisposable
{
    private readonly object _gate = new();
    private readonly double _intervalSeconds;
    private Thread? _thread;
    private CancellationTokenSource? _cancellation;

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
                return _thread is not null;
            }
        }
    }

    /// <inheritdoc />
    public void Start()
    {
        lock (_gate)
        {
            if (_thread is not null)
            {
                return;
            }

            _cancellation = new CancellationTokenSource();
            CancellationToken token = _cancellation.Token;

            _thread = new Thread(() => Run(token))
            {
                IsBackground = true,
                Name = nameof(StopwatchTickSource),
            };
            _thread.Start();
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        Thread? thread;
        CancellationTokenSource? cancellation;

        lock (_gate)
        {
            thread = _thread;
            cancellation = _cancellation;
            _thread = null;
            _cancellation = null;
        }

        if (thread is null || cancellation is null)
        {
            return;
        }

        cancellation.Cancel();

        // Stop() may be called from inside a Tick handler; a thread cannot wait for itself.
        if (Thread.CurrentThread != thread)
        {
            thread.Join();
            cancellation.Dispose();
        }
    }

    /// <summary>Stops the tick thread.</summary>
    public void Dispose() => Stop();

    private void Run(CancellationToken token)
    {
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
}
