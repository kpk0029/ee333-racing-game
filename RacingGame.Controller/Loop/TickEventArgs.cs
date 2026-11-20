namespace RacingGame.Controller.Loop;

/// <summary>Data for <see cref="ITickSource.Tick"/>.</summary>
public sealed class TickEventArgs : EventArgs
{
    public TickEventArgs(double elapsedSeconds)
    {
        ElapsedSeconds = elapsedSeconds;
    }

    /// <summary>Real time that passed since the previous tick, in seconds.</summary>
    public double ElapsedSeconds { get; }
}
