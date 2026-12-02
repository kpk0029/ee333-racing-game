namespace RacingGame.Controller.Loop;

/// <summary>
/// Source of real time. The loop is given one instead of owning a timer.
/// </summary>
/// <remarks>
/// Implementations:
/// <list type="bullet">
/// <item>WinFormsTimerTickSource, in the view project, wrapping the UI-thread timer.</item>
/// <item>StopwatchTickSource, in the console harness, for its real-clock run. It ticks on a background thread.</item>
/// <item>ManualTickSource, in the tests, where the test decides how much time passes.</item>
/// </list>
/// </remarks>
public interface ITickSource
{
    /// <summary>Raised each tick with seconds since the last one.</summary>
    event EventHandler<TickEventArgs>? Tick;

    /// <summary>True between <see cref="Start"/> and <see cref="Stop"/>.</summary>
    bool IsRunning { get; }

    /// <summary>Begins raising <see cref="Tick"/>. Does nothing if already running.</summary>
    void Start();

    /// <summary>Stops raising <see cref="Tick"/>. Does nothing if already stopped.</summary>
    void Stop();
}
