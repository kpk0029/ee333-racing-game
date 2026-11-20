namespace RacingGame.Controller.Persistence;

/// <summary>Settings for <see cref="TrackLoader"/>.</summary>
public sealed class TrackLoaderOptions
{
    /// <summary>
    /// Stand-in top speed in pixels per second, used until the model's CarStats exists.
    /// It only feeds the no-tunneling rule.
    /// </summary>
    public const double PlaceholderMaxCarSpeed = 600.0;

    /// <summary>The game loop's fixed step, 1/60 s.</summary>
    public const double DefaultStepSeconds = 1.0 / 60.0;

    /// <summary>Largest track file the loader will read: 1 MiB.</summary>
    public const long DefaultMaxFileBytes = 1024 * 1024;

    /// <summary>The car's top speed in pixels per second.</summary>
    public double MaxCarSpeed { get; init; } = PlaceholderMaxCarSpeed;

    /// <summary>The length of one simulation step in seconds.</summary>
    public double StepSeconds { get; init; } = DefaultStepSeconds;

    /// <summary>Files larger than this many bytes are refused without being read.</summary>
    public long MaxFileBytes { get; init; } = DefaultMaxFileBytes;
}
