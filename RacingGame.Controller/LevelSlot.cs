using RacingGame.Controller.Persistence;
using RacingGame.Controller.Tracks;

namespace RacingGame.Controller;

/// <summary>
/// Per-level state: track load result, lock and best time. Only <see cref="LevelProgression"/>
/// changes lock/best time. Placeholder for the model's Level.
/// </summary>
internal sealed class LevelSlot
{
    public LevelSlot(TrackCatalogEntry entry)
    {
        Number = entry.LevelNumber;
        FileName = entry.FileName;
        Track = entry.Track;
        Name = entry.Track?.Name ?? $"Level {entry.LevelNumber}";
        Problem = entry.Error?.Message;
        UnreportedWarnings = new List<string>(entry.Warnings);
    }

    public int Number { get; }

    public string Name { get; }

    /// <summary>The level's track file, without its folder.</summary>
    public string FileName { get; }

    /// <summary>Null when the track file is missing or failed a check.</summary>
    public TrackDefinition? Track { get; }

    /// <summary>"file: field: reason" if the track failed, else null.</summary>
    public string? Problem { get; }

    /// <summary>Loader warnings that have not been raised yet.</summary>
    public List<string> UnreportedWarnings { get; }

    public bool IsAvailable => Track is not null;

    // Never used for levels without a track.
    public int Laps => Track?.Laps ?? 0;

    public double TimeLimitSeconds => Track?.TimeLimitSeconds ?? 0.0;

    public bool IsUnlocked { get; set; }

    public double? BestTimeSeconds { get; set; }
}
