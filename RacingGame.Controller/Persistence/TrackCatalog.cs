using System.Globalization;
using RacingGame.Controller.Tracks;

namespace RacingGame.Controller.Persistence;

/// <summary>What came of loading one level's track file.</summary>
/// <param name="LevelNumber">Level number, starting at 1.</param>
/// <param name="FileName">File name, e.g. <c>level1.json</c>.</param>
/// <param name="Track">Loaded track, or null on failure.</param>
/// <param name="Warnings">Non-fatal warnings.</param>
/// <param name="Error">Failure reason, or null.</param>
internal sealed record TrackCatalogEntry(
    int LevelNumber,
    string FileName,
    TrackDefinition? Track,
    IReadOnlyList<string> Warnings,
    TrackValidationException? Error);

/// <summary>Finds and loads the track file of every level.</summary>
internal static class TrackCatalog
{
    /// <summary>Track file name for a level (<c>level1.json</c>).</summary>
    public static string FileNameFor(int levelNumber)
    {
        return "level" + levelNumber.ToString(CultureInfo.InvariantCulture) + ".json";
    }

    /// <summary>
    /// Loads every level file. Failures get an <see cref="TrackCatalogEntry.Error"/> and
    /// don't stop the others.
    /// </summary>
    public static IReadOnlyList<TrackCatalogEntry> LoadAll(string folder, int levelCount, TrackLoader loader)
    {
        var entries = new List<TrackCatalogEntry>(Math.Max(levelCount, 0));
        for (int number = 1; number <= levelCount; number++)
        {
            string fileName = FileNameFor(number);
            try
            {
                TrackLoadResult result = loader.Load(Path.Combine(folder, fileName));
                entries.Add(new TrackCatalogEntry(number, fileName, result.Track, result.Warnings, Error: null));
            }
            catch (TrackValidationException ex)
            {
                entries.Add(new TrackCatalogEntry(number, fileName, Track: null, Array.Empty<string>(), ex));
            }
        }

        return entries.AsReadOnly();
    }
}
