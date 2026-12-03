using RacingGame.Controller.Loop;

namespace RacingGame.Tests.TestDoubles;

/// <summary>
/// A tick source where the test decides when a tick happens and how much time it carries.
/// </summary>
public sealed class ManualTickSource : ITickSource
{
    public event EventHandler<TickEventArgs>? Tick;

    public bool IsRunning { get; private set; }

    public void Start()
    {
        IsRunning = true;
    }

    public void Stop()
    {
        IsRunning = false;
    }

    /// <summary>Raises one tick, as long as the source has been started.</summary>
    public void Fire(double elapsedSeconds)
    {
        if (IsRunning)
        {
            EventHandler<TickEventArgs>? handler = Tick;
            if (handler is not null)
            {
                handler(this, new TickEventArgs(elapsedSeconds));
            }
        }
    }
}
