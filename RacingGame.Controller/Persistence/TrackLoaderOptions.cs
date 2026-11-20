using RacingGame.Controller.Loop;

namespace RacingGame.Controller.Persistence;

/// <summary>Settings for <see cref="TrackLoader"/>. Every one has a default.</summary>
public sealed record TrackLoaderOptions
{
    /// <summary>
    /// Stand-in top speed in pixels per second, used until the model's CarStats exists.
    /// It only feeds the no-tunneling rule.
    /// </summary>
    public const double PlaceholderMaxCarSpeed = 600.0;

    /// <summary>Largest track file the loader will read: 1 MiB.</summary>
    public const long DefaultMaxFileBytes = 1024 * 1024;

    /// <summary>The car's top speed in pixels per second.</summary>
    public double MaxCarSpeed { get; init; } = PlaceholderMaxCarSpeed;

    /// <summary>The length of one simulation step in seconds. Defaults to the game loop's own step.</summary>
    public double StepSeconds { get; init; } = GameLoop.DefaultStepSeconds;

    /// <summary>Files larger than this many bytes are refused without being read.</summary>
    public long MaxFileBytes { get; init; } = DefaultMaxFileBytes;
}
