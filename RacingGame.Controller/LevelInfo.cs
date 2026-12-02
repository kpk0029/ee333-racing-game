namespace RacingGame.Controller;

/// <summary>
/// Menu info for one level. Read-only.
/// </summary>
/// <param name="Number">1-based level number for <see cref="IGameController.StartLevel"/>.</param>
/// <param name="Name">Display name ("Level n" if the track failed to load).</param>
/// <param name="IsUnlocked">Whether the player can pick it.</param>
/// <param name="BestTimeSeconds">Best time, or null.</param>
public sealed record LevelInfo(int Number, string Name, bool IsUnlocked, double? BestTimeSeconds)
{
    /// <summary>
    /// False if the track file is missing or invalid. Playable = available and unlocked.
    /// </summary>
    public bool IsAvailable { get; init; } = true;

    /// <summary>
    /// "file: field: reason" if unavailable, else null.
    /// </summary>
    public string? UnavailableReason { get; init; }
}
