using RacingGame.Controller.Input;
using RacingGame.Controller.Persistence;

namespace RacingGame.Controller;

/// <summary>
/// <see cref="GameController"/> settings. All have defaults.
/// </summary>
public sealed record GameControllerOptions
{
    /// <summary>Default countdown length.</summary>
    public const double DefaultCountdownSeconds = 3.0;

    /// <summary>Default tracks folder name (next to the exe).</summary>
    public const string DefaultTracksFolderName = "Tracks";

    /// <summary>
    /// Countdown length in seconds. 0 disables it.
    /// </summary>
    public double CountdownSeconds { get; init; } = DefaultCountdownSeconds;

    /// <summary>Key bindings. Defaults to <see cref="InputBindings.Wasd"/>.</summary>
    public InputBindings Bindings { get; init; } = InputBindings.Wasd;

    /// <summary>
    /// Folder with <c>level1.json</c>..<c>levelN.json</c>. Defaults to <c>Tracks</c> next to
    /// the exe (the build copies them there).
    /// </summary>
    public string TracksFolder { get; init; } = Path.Combine(AppContext.BaseDirectory, DefaultTracksFolderName);

    /// <summary>
    /// Progress file. Defaults to <see cref="ProgressRepository.DefaultFilePath"/>.
    /// Null = memory only (nothing saved).
    /// </summary>
    public string? ProgressFile { get; init; } = ProgressRepository.DefaultFilePath;
}
