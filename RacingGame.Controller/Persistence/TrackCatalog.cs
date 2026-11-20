using System.Globalization;
using RacingGame.Controller.Tracks;

namespace RacingGame.Controller.Persistence;

/// <summary>What came of loading one level's track file.</summary>
/// <param name="LevelNumber">Level number, starting at 1.</param>
/// <param name="FileName">The file that was looked for, without its folder: <c>level1.json</c>.</param>
/// <param name="Track">The track, or null when the file is missing or failed a check.</param>
/// <param name="Warnings">Things worth telling the player that did not stop the track loading.</param>
/// <param name="Error">Why the track cannot be used, or null when it loaded.</param>
internal sealed record TrackCatalogEntry(
    int LevelNumber,
    string FileName,
    TrackDefinition? Track,
    IReadOnlyList<string> Warnings,
    TrackValidationException? Error);

/// <summary>Finds and loads the track file of every level.</summary>
internal static class TrackCatalog
{
    /// <summary>The name of a level's track file: <c>level1.json</c> for level 1.</summary>
    public static string FileNameFor(int levelNumber) =>
        "level" + levelNumber.ToString(CultureInfo.InvariantCulture) + ".json";

    /// <summary>
    /// Loads <c>level1.json</c> to <c>level{levelCount}.json</c> from the folder. A file that is
    /// missing or fails a check becomes an entry with an <see cref="TrackCatalogEntry.Error"/>;
    /// it never stops the other levels from loading.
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
