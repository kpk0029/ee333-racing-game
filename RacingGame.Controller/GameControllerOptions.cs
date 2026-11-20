using RacingGame.Controller.Input;
using RacingGame.Controller.Persistence;

namespace RacingGame.Controller;

/// <summary>
/// Settings for <see cref="GameController"/>. Every one has a default, so
/// <c>new GameController(tickSource)</c> is all the view needs.
/// </summary>
public sealed record GameControllerOptions
{
    /// <summary>Default length of the 3-2-1 before a race.</summary>
    public const double DefaultCountdownSeconds = 3.0;

    /// <summary>The name of the folder, beside the program, that holds the track files.</summary>
    public const string DefaultTracksFolderName = "Tracks";

    /// <summary>
    /// Length of the countdown before the race clock starts. Zero turns the countdown off:
    /// a level then goes straight to <see cref="GameState.Racing"/>.
    /// </summary>
    public double CountdownSeconds { get; init; } = DefaultCountdownSeconds;

    /// <summary>The key map. Defaults to <see cref="InputBindings.Wasd"/>.</summary>
    public InputBindings Bindings { get; init; } = InputBindings.Wasd;

    /// <summary>
    /// The folder the track files are read from: <c>level1.json</c> for level 1, and so on up to
    /// <see cref="GameController.LevelCount"/>. Defaults to a <c>Tracks</c> folder beside the
    /// program, which is where the build copies the tracks that ship with the game.
    /// </summary>
    public string TracksFolder { get; init; } = Path.Combine(AppContext.BaseDirectory, DefaultTracksFolderName);

    /// <summary>
    /// The file best times and unlocked levels are kept in. Defaults to
    /// <see cref="ProgressRepository.DefaultFilePath"/>, in the user's application-data folder.
    /// Null keeps progress in memory only: nothing is read or written, and progress is gone
    /// when the program closes.
    /// </summary>
    public string? ProgressFile { get; init; } = ProgressRepository.DefaultFilePath;
}
