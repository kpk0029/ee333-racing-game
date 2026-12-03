using RacingGame.Controller.Persistence;
using RacingGame.Controller.Tracks;
using RacingGame.Controller;

namespace RacingGame.ConsoleHarness;

/// <summary>
/// Shows the track files being read and checked: the level list the menu will get, level 1
/// drawn from its grid, and a file with a mistake in it being refused.
/// </summary>
internal static class TrackReport
{
    // Valid except for the lap count.
    private const string BrokenTrack = """
        {
          "name": "Broken on purpose",
          "cellSize": 32,
          "laps": 0,
          "timeLimitSeconds": 60,
          "crashPolicy": "StopAtWall",
          "start": { "col": 2, "row": 1, "headingDegrees": 0 },
          "grid": [
            "#####",
            "#S.1#",
            "#####"
          ]
        }
        """;

    public static bool Run()
    {
        Console.WriteLine("4. Track files");
        Console.WriteLine();

        string folder = new GameControllerOptions().TracksFolder;
        Console.WriteLine($"  The level list, read from the {GameControllerOptions.DefaultTracksFolderName} folder beside the program:");

        using IGameController controller = new GameController(
            new ScriptedTickSource(), new GameControllerOptions { ProgressFile = null });
        foreach (LevelInfo level in controller.Levels)
        {
            if (level.IsAvailable)
            {
                Console.WriteLine($"      level {level.Number}  ok           \"{level.Name}\"");
            }
            else
            {
                Console.WriteLine($"      level {level.Number}  unavailable  {level.UnavailableReason}");
            }
        }

        Console.WriteLine();
        bool levelOneOk = PrintLevelOne(Path.Combine(folder, "level1.json"));

        Console.WriteLine();
        bool refusedOk = ShowABrokenFileRefused();

        Console.WriteLine();
        if (levelOneOk && refusedOk)
        {
            Console.WriteLine("  OK: level 1 passed every check and the broken file was refused.");
            return true;
        }

        if (!levelOneOk)
        {
            Console.WriteLine("  PROBLEM: level 1 did not load.");
        }

        if (!refusedOk)
        {
            Console.WriteLine("  PROBLEM: the broken file was not refused for its lap count.");
        }

        return false;
    }

    private static bool PrintLevelOne(string path)
    {
        TrackLoadResult result;
        try
        {
            result = new TrackLoader().Load(path);
        }
        catch (TrackValidationException ex)
        {
            Console.WriteLine($"  {ex.Message}");
            return false;
        }

        TrackDefinition track = result.Track;
        Console.WriteLine($"  level1.json: \"{track.Name}\"");
        Console.WriteLine(
            $"      {track.Columns} x {track.Rows} cells of {track.CellSize:0.##} px ({track.Width:0} x {track.Height:0})," +
            $" {track.Laps} laps in {track.TimeLimitSeconds:0.##} s, {track.CrashRule}");
        Console.WriteLine(
            $"      start cell {track.StartCell} heading {track.StartHeadingDegrees:0.##} degrees," +
            $" start/finish line of {track.StartLineCells.Count} cells, {track.CheckpointCount} checkpoints");

        foreach (string warning in result.Warnings)
        {
            Console.WriteLine($"      warning: {warning}");
        }

        Console.WriteLine();
        foreach (string row in track.GridRows)
        {
            Console.WriteLine($"      {row}");
        }

        return true;
    }

    private static bool ShowABrokenFileRefused()
    {
        Console.WriteLine("  A track file with \"laps\": 0 is refused:");
        try
        {
            new TrackLoader().Parse(BrokenTrack, "broken.json");
        }
        catch (TrackValidationException ex)
        {
            Console.WriteLine($"      {ex.Message}");
            return ex.Field == "laps";
        }

        Console.WriteLine("      it loaded");
        return false;
    }
}
