namespace RacingGame.Controller.Loop;

/// <summary>
/// A fixed-timestep loop. Real time arrives in uneven chunks; the simulation always
/// advances in equal steps of <see cref="StepSeconds"/>.
/// </summary>
/// <remarks>
/// <para>
/// Each call to <see cref="Advance"/> adds the elapsed time to an accumulator and runs one
/// step for every whole <see cref="StepSeconds"/> it holds. The remainder carries over to
/// the next call, so timer jitter never changes how far the car moves per step, and the
/// same inputs always give the same race.
/// </para>
/// <para>
/// One call never adds more than <see cref="MaxElapsedSeconds"/>. Without that cap, a long
/// stall (a breakpoint, a dragged window) would make the car jump forward when it ends.
/// </para>
/// <para>Not thread-safe: call it from one thread, the one the tick source ticks on.</para>
/// </remarks>
public sealed class GameLoop
{
    /// <summary>How many simulation steps make one second.</summary>
    public const int DefaultStepsPerSecond = 60;

    /// <summary>The length of one step at <see cref="DefaultStepsPerSecond"/>: 1/60 s.</summary>
    public const double DefaultStepSeconds = 1.0 / DefaultStepsPerSecond;

    /// <summary>The most real time a single <see cref="Advance"/> call will account for.</summary>
    public const double DefaultMaxElapsedSeconds = 0.25;

    // Lets a remainder that is one rounding error short of a full step still count,
    // so that 0.25 s of 1/60 s steps is always exactly 15 steps. Every conversion between
    // seconds and steps goes through this class, so this is the only such allowance.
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

    /// <summary>
    /// Raised once at the end of every <see cref="Advance"/> call that ran at least one step.
    /// This is the moment to build a snapshot and tell the view to redraw.
    /// </summary>
    public event EventHandler? FrameCompleted;

    /// <summary>Length of one simulation step, in seconds.</summary>
    public double StepSeconds { get; }

    /// <summary>Cap on the real time one <see cref="Advance"/> call will account for, in seconds.</summary>
    public double MaxElapsedSeconds { get; }

    /// <summary>Steps run since construction or the last <see cref="Reset"/>.</summary>
    public long TotalSteps { get; private set; }

    /// <summary>Simulated time since construction or the last <see cref="Reset"/>, in seconds.</summary>
    public double SimulatedSeconds => TotalSteps * StepSeconds;

    /// <summary>
    /// How many steps it takes to cover a length of time. 3 s is 180 steps; a time that ends
    /// between two steps is rounded up, so it is never cut short.
    /// </summary>
    public long StepsToCover(double seconds) => (long)Math.Ceiling((seconds / StepSeconds) - Tolerance);

    /// <summary>
    /// How many whole steps fit inside a length of time. 90 s holds 5400 steps; a part of a
    /// step left over at the end does not count.
    /// </summary>
    public long WholeStepsWithin(double seconds) => (long)Math.Floor((seconds / StepSeconds) + Tolerance);

    /// <summary>
    /// Accounts for <paramref name="elapsedSeconds"/> of real time and runs the steps it covers.
    /// </summary>
    /// <param name="elapsedSeconds">
    /// Real time since the previous call. Zero, negative and NaN values are ignored.
    /// </param>
    /// <returns>The number of steps that ran.</returns>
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
            // Pay for the step before running it, so a Reset() from inside the step sticks.
            _accumulator = Math.Max(0.0, _accumulator - StepSeconds);
            TotalSteps++;
            steps++;

            _step(StepSeconds);
        }

        if (steps > 0)
        {
            FrameCompleted?.Invoke(this, EventArgs.Empty);
        }

        return steps;
    }

    /// <summary>
    /// Drops any leftover time and zeroes the step count, for example when a level (re)starts.
    /// </summary>
    public void Reset()
    {
        _accumulator = 0.0;
        TotalSteps = 0;
    }

    /// <summary>
    /// Makes this loop advance whenever <paramref name="tickSource"/> ticks.
    /// Replaces any tick source attached earlier. Does not start the source.
    /// </summary>
    public void Attach(ITickSource tickSource)
    {
        ArgumentNullException.ThrowIfNull(tickSource);

        Detach();
        _tickSource = tickSource;
        _tickSource.Tick += OnTick;
    }

    /// <summary>Stops listening to the attached tick source, if there is one.</summary>
    public void Detach()
    {
        if (_tickSource is null)
        {
            return;
        }

        _tickSource.Tick -= OnTick;
        _tickSource = null;
    }

    private void OnTick(object? sender, TickEventArgs e) => Advance(e.ElapsedSeconds);
}
