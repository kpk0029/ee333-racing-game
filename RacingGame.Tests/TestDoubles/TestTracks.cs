using System.Globalization;
using RacingGame.Controller;
using RacingGame.Controller.Persistence;

namespace RacingGame.Tests.TestDoubles;

/// <summary>
/// Track files for the controller tests, so those tests do not depend on the levels that
/// ship with the game and keep passing when a real level is retuned.
/// </summary>
internal static class TestTracks
{
    /// <summary>Laps on every test track.</summary>
    public const int Laps = 3;

    /// <summary>Time limit on every test track.</summary>
    public const double TimeLimitSeconds = 90.0;

    private static readonly Lazy<string> SharedFolder = new Lazy<string>(() =>
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "TestTracks");
        Directory.CreateDirectory(folder);
        WriteAll(folder);
        return folder;
    });

    /// <summary>
    /// A folder holding a valid track file for every level. It is written once per test run,
    /// under the build output, and only ever read after that.
    /// </summary>
    public static string Folder
    {
        get { return SharedFolder.Value; }
    }

    public static string NameOf(int levelNumber)
    {
        return $"Test Level {levelNumber}";
    }

    /// <summary>A valid track file for the level, ready for a test to change.</summary>
    public static TrackFileBuilder Level(int levelNumber)
    {
        return new TrackFileBuilder()
            .Text("name", NameOf(levelNumber))
            .Set("laps", Laps.ToString(CultureInfo.InvariantCulture))
            .Set("timeLimitSeconds", TimeLimitSeconds.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Writes a valid track file for every level into the folder.</summary>
    public static void WriteAll(string folder)
    {
        for (int levelNumber = 1; levelNumber <= GameController.LevelCount; levelNumber++)
        {
            Write(folder, levelNumber, Level(levelNumber));
        }
    }

    /// <summary>Writes every level except the ones named, which are left without a file.</summary>
    public static void WriteAllExcept(string folder, params int[] missingLevels)
    {
        for (int levelNumber = 1; levelNumber <= GameController.LevelCount; levelNumber++)
        {
            if (Array.IndexOf(missingLevels, levelNumber) < 0)
            {
                Write(folder, levelNumber, Level(levelNumber));
            }
        }
    }

    /// <summary>Writes one level's track file, replacing any that is there.</summary>
    public static void Write(string folder, int levelNumber, TrackFileBuilder file)
    {
        File.WriteAllText(Path.Combine(folder, TrackCatalog.FileNameFor(levelNumber)), file.Build());
    }
}
