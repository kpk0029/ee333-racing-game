using RacingGame.Controller;
using RacingGame.Controller.Persistence;

namespace RacingGame.ConsoleHarness;

/// <summary>
/// Shows the progress file at work: progress is saved, a new controller reads it back into
/// the level list, and a damaged file is set aside instead of stopping the game. Everything
/// happens in a scratch folder, so the player's real progress file is never touched.
/// </summary>
internal static class ProgressReport
{
    public static bool Run()
    {
        Console.WriteLine("5. Progress file");
        Console.WriteLine();
        Console.WriteLine($"  The game keeps it at {ProgressRepository.DefaultFilePath}");
        Console.WriteLine("  This run uses a scratch folder instead.");
        Console.WriteLine();

        string folder = Path.Combine(Path.GetTempPath(), "RacingGame-harness-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(folder, ProgressRepository.DefaultFileName);
            var repository = new ProgressRepository(path, GameController.LevelCount);

            bool savedOk = SaveAndReadBack(repository);
            Console.WriteLine();
            bool listedOk = ShowTheLevelListAControllerBuildsFromIt(path);
            Console.WriteLine();
            bool damagedOk = ShowADamagedFileSetAside(repository);
            Console.WriteLine();

            if (savedOk && listedOk && damagedOk)
            {
                Console.WriteLine("  OK: progress was saved and read back, and the damaged file was set aside.");
                return true;
            }

            if (!savedOk)
            {
                Console.WriteLine("  PROBLEM: what was read back is not what was saved.");
            }

            if (!listedOk)
            {
                Console.WriteLine("  PROBLEM: the controller's level list does not match the saved progress.");
            }

            if (!damagedOk)
            {
                Console.WriteLine("  PROBLEM: the damaged file was not set aside with progress reset.");
            }

            return false;
        }
        catch (ProgressSaveException ex)
        {
            Console.WriteLine($"  PROBLEM: {ex.Message}");
            return false;
        }
        finally
        {
            RemoveScratchFolder(folder);
        }
    }

    private static bool SaveAndReadBack(ProgressRepository repository)
    {
        // Level 1 finished in 61.25 s, which earned level 2.
        var progress = new SavedProgress(2, new Dictionary<int, double> { [1] = 61.25 });
        repository.Save(progress);

        Console.WriteLine($"  Saved as {repository.FileName}:");
        foreach (string line in File.ReadAllLines(repository.FilePath))
        {
            Console.WriteLine($"      {line}");
        }

        ProgressLoadResult loaded = repository.Load();
        Console.WriteLine(
            $"  Read back: {loaded.Outcome}, levels 1 to {loaded.Progress.HighestEarnedLevel} unlocked," +
            $" level 1 best {loaded.Progress.BestTimeFor(1):0.000} s");

        return loaded.Outcome == ProgressLoadOutcome.Loaded
            && loaded.Progress.HighestEarnedLevel == progress.HighestEarnedLevel
            && loaded.Progress.BestTimeFor(1) == progress.BestTimeFor(1)
            && loaded.Progress.BestTimes.Count == 1;
    }

    private static bool ShowTheLevelListAControllerBuildsFromIt(string progressFile)
    {
        Console.WriteLine("  The level list a new controller builds from that file:");

        using IGameController controller = new GameController(
            new ScriptedTickSource(), new GameControllerOptions { ProgressFile = progressFile });
        foreach (LevelInfo level in controller.Levels)
        {
            string lockText = "locked  ";
            if (level.IsUnlocked)
            {
                lockText = "unlocked";
            }

            string best = "no best time";
            if (level.BestTimeSeconds is double seconds)
            {
                best = $"best {seconds:0.000} s";
            }

            string file = string.Empty;
            if (!level.IsAvailable)
            {
                file = "  (no usable track file yet)";
            }

            Console.WriteLine($"      level {level.Number}  {lockText}  {best}{file}");
        }

        // Levels without a track file are still passed over when unlocking, so only the saved
        // facts are checked here: level 1's time, and levels 1 and 2 unlocked.
        IReadOnlyList<LevelInfo> levels = controller.Levels;
        return levels[0].BestTimeSeconds == 61.25
            && levels[0].IsUnlocked
            && levels[1].IsUnlocked
            && levels[1].BestTimeSeconds is null;
    }

    private static bool ShowADamagedFileSetAside(ProgressRepository repository)
    {
        Console.WriteLine("  The file is cut off part-way, as if it had been damaged:");
        string whole = File.ReadAllText(repository.FilePath);
        File.WriteAllText(repository.FilePath, whole.Substring(0, whole.Length / 2));

        ProgressLoadResult loaded = repository.Load();
        Console.WriteLine($"      {loaded.Outcome}: {loaded.Problem}");

        string keptAs = "(nothing)";
        if (loaded.BackupFileName is not null)
        {
            keptAs = loaded.BackupFileName;
        }

        Console.WriteLine($"      kept as {keptAs}, progress back to level {loaded.Progress.HighestEarnedLevel}");

        return loaded.Outcome == ProgressLoadOutcome.Reset
            && loaded.BackupFileName == repository.FileName + ProgressRepository.BackupSuffix
            && File.Exists(repository.BackupPath)
            && !File.Exists(repository.FilePath)
            && loaded.Progress.HighestEarnedLevel == 1
            && loaded.Progress.BestTimes.Count == 0;
    }

    private static void RemoveScratchFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // A scratch folder left in the temp folder is harmless.
        }
    }
}
