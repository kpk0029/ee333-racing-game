namespace RacingGame.Controller.Persistence;

/// <summary>What <see cref="ProgressRepository.Load"/> found.</summary>
public enum ProgressLoadOutcome
{
    /// <summary>There is no progress file yet: a new player.</summary>
    NoFile,

    /// <summary>The file was read and passed every check.</summary>
    Loaded,

    /// <summary>There is a file but it could not be used, so progress starts again.</summary>
    Reset,
}

/// <summary>The progress to start the game with, and how it was arrived at.</summary>
/// <param name="Progress">
/// The saved progress when <paramref name="Outcome"/> is <see cref="ProgressLoadOutcome.Loaded"/>;
/// otherwise <see cref="SavedProgress.Fresh"/>.
/// </param>
/// <param name="Outcome">Whether a file was found and whether it could be used.</param>
public sealed record ProgressLoadResult(SavedProgress Progress, ProgressLoadOutcome Outcome)
{
    /// <summary>
    /// Why the file could not be used, as "file: field: reason". Null unless the outcome is
    /// <see cref="ProgressLoadOutcome.Reset"/>.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    /// The name the unusable file was kept under, without its folder: <c>progress.json.bak</c>.
    /// Null when nothing was set aside, including when the attempt to do so failed.
    /// </summary>
    public string? BackupFileName { get; init; }
}
