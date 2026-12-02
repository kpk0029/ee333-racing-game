namespace RacingGame.Controller.Persistence;

/// <summary>What <see cref="ProgressRepository.Load"/> found.</summary>
public enum ProgressLoadOutcome
{
    /// <summary>No file yet (new player).</summary>
    NoFile,

    /// <summary>Loaded successfully.</summary>
    Loaded,

    /// <summary>File was invalid; progress reset.</summary>
    Reset,

    /// <summary>
    /// File couldn't be read (locked or no permission). Left alone; don't save over it.
    /// </summary>
    Unreadable,
}

/// <summary>Loaded progress plus what happened.</summary>
/// <param name="Progress">
/// Saved progress if Loaded, otherwise <see cref="SavedProgress.Fresh"/>.
/// </param>
/// <param name="Outcome">What happened during load.</param>
public sealed record ProgressLoadResult(SavedProgress Progress, ProgressLoadOutcome Outcome)
{
    /// <summary>
    /// "file: field: reason" for Reset/Unreadable, otherwise null.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    /// Backup file name (<c>progress.json.bak</c>), or null if nothing was set aside.
    /// </summary>
    public string? BackupFileName { get; init; }
}
