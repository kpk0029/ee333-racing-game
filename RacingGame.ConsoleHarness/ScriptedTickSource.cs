using RacingGame.Controller.Loop;

namespace RacingGame.ConsoleHarness;

/// <summary>
/// A tick source run by a script instead of a clock: time passes only when the script says so,
/// which makes the output identical on every run.
/// </summary>
internal sealed class ScriptedTickSource : ITickSource
{
    private const double TickSeconds = GameLoop.DefaultStepSeconds;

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

    /// <summary>
    /// Lets <paramref name="seconds"/> go by at 60 ticks per second.
    /// Like a real timer, it raises nothing while it is stopped.
    /// </summary>
    public void Advance(double seconds)
    {
        int ticks = (int)Math.Round(seconds / TickSeconds);
        for (int i = 0; i < ticks; i++)
        {
            if (IsRunning)
            {
                EventHandler<TickEventArgs>? handler = Tick;
                if (handler is not null)
                {
                    handler(this, new TickEventArgs(TickSeconds));
                }
            }
        }
    }
}
