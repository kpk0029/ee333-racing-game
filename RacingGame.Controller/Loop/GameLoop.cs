namespace RacingGame.Controller.Loop;

/// <summary>
/// Fixed-timestep loop. Accumulates real time and runs one step per <see cref="StepSeconds"/>,
/// carrying the remainder so results are deterministic regardless of timer jitter.
/// </summary>
/// <remarks>
/// Elapsed time per call is capped at <see cref="MaxElapsedSeconds"/> so a stall (breakpoint,
/// dragging the window) doesn't make the car jump. Not thread-safe.
/// </remarks>
public sealed class GameLoop
{
    /// <summary>Steps per second.</summary>
    public const int DefaultStepsPerSecond = 60;

    /// <summary>Default step length (1/60 s).</summary>
    public const double DefaultStepSeconds = 1.0 / DefaultStepsPerSecond;

    /// <summary>Default cap on elapsed time per <see cref="Advance"/>.</summary>
    public const double DefaultMaxElapsedSeconds = 0.25;

    // Floating point tolerance so e.g. 0.25 s is exactly 15 steps instead of 14.
    private const double Tolerance = 1e-9;

    private readonly Action<double> _step;
    private double _accumulator;
    private ITickSource? _tickSource;

    /// <param name="step">Runs one simulation step. Receives <see cref="StepSeconds"/>.</param>
    /// <param name="stepSeconds">Length of one step. Must be positive.</param>
    /// <param name="maxElapsedSeconds">Cap on elapsed time per call. Must be at least one step.</param>
    public GameLoop(
        Action<double> step,
        double stepSeconds = DefaultStepSeconds,
        double maxElapsedSeconds = DefaultMaxElapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(step);

        if (!(stepSeconds > 0.0) || double.IsInfinity(stepSeconds))
        {
            throw new ArgumentOutOfRangeException(
                nameof(stepSeconds), stepSeconds, "The step must be a positive, finite number of seconds.");
        }

        if (!(maxElapsedSeconds >= stepSeconds) || double.IsInfinity(maxElapsedSeconds))
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxElapsedSeconds), maxElapsedSeconds, "The cap must be finite and at least one step long.");
        }

        _step = step;
        StepSeconds = stepSeconds;
        MaxElapsedSeconds = maxElapsedSeconds;
    }

    /// <summary>Raised after an <see cref="Advance"/> that ran at least one step.</summary>
    public event EventHandler? FrameCompleted;

    /// <summary>Length of one simulation step, in seconds.</summary>
    public double StepSeconds { get; }

    /// <summary>Max elapsed seconds per <see cref="Advance"/>.</summary>
    public double MaxElapsedSeconds { get; }

    /// <summary>Steps run since construction or the last <see cref="Reset"/>.</summary>
    public long TotalSteps { get; private set; }

    /// <summary>Simulated time since construction or the last <see cref="Reset"/>, in seconds.</summary>
    public double SimulatedSeconds
    {
        get { return TotalSteps * StepSeconds; }
    }

    /// <summary>Steps needed to cover a duration, rounded up (3 s = 180).</summary>
    public long StepsToCover(double seconds)
    {
        return (long)Math.Ceiling((seconds / StepSeconds) - Tolerance);
    }

    /// <summary>Whole steps that fit in a duration, rounded down (90 s = 5400).</summary>
    public long WholeStepsWithin(double seconds)
    {
        return (long)Math.Floor((seconds / StepSeconds) + Tolerance);
    }

    /// <summary>Adds elapsed real time and runs the steps it covers.</summary>
    /// <param name="elapsedSeconds">Time since last call. Ignored if &lt;= 0 or NaN.</param>
    /// <returns>Steps run.</returns>
    public int Advance(double elapsedSeconds)
    {
        if (!(elapsedSeconds > 0.0))
        {
            return 0;
        }

        _accumulator += Math.Min(elapsedSeconds, MaxElapsedSeconds);

        int steps = 0;
        while (_accumulator + Tolerance >= StepSeconds)
        {
            // Subtract first so a Reset() inside the step isn't undone.
            _accumulator = Math.Max(0.0, _accumulator - StepSeconds);
            TotalSteps++;
            steps++;

            _step(StepSeconds);
        }

        if (steps > 0)
        {
            EventHandler? handler = FrameCompleted;
            if (handler is not null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        return steps;
    }

    /// <summary>Clears leftover time and the step count.</summary>
    public void Reset()
    {
        _accumulator = 0.0;
        TotalSteps = 0;
    }

    /// <summary>Advance on each tick. Replaces any previous source; doesn't start it.</summary>
    public void Attach(ITickSource tickSource)
    {
        ArgumentNullException.ThrowIfNull(tickSource);

        Detach();
        _tickSource = tickSource;
        _tickSource.Tick += OnTick;
    }

    /// <summary>Detaches from the tick source.</summary>
    public void Detach()
    {
        if (_tickSource is null)
        {
            return;
        }

        _tickSource.Tick -= OnTick;
        _tickSource = null;
    }

    private void OnTick(object? sender, TickEventArgs e)
    {
        Advance(e.ElapsedSeconds);
    }
}
