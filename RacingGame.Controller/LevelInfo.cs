namespace RacingGame.Controller;

/// <summary>
/// What the menu needs to know about one level. Read-only; the view gets a fresh list
/// from <see cref="IGameController.Levels"/> whenever progress changes.
/// </summary>
/// <param name="Number">Level number, starting at 1. Pass it to <see cref="IGameController.StartLevel"/>.</param>
/// <param name="Name">Display name, from the track file. "Level n" when the track file could not be used.</param>
/// <param name="IsUnlocked">False until the nearest playable level before it has been finished.</param>
/// <param name="BestTimeSeconds">Fastest finishing time so far, or null if the level has never been finished.</param>
public sealed record LevelInfo(int Number, string Name, bool IsUnlocked, double? BestTimeSeconds)
{
    /// <summary>
    /// False when the level's track file is missing or failed a check, so the level cannot be
    /// played. A level can be started when it is both available and unlocked.
    /// </summary>
    public bool IsAvailable { get; init; } = true;

    /// <summary>
    /// Why the level is unavailable, as "file: field: reason". Null when it is available.
    /// </summary>
    public string? UnavailableReason { get; init; }
}
