using RacingGame.Controller.Persistence;

namespace RacingGame.Controller;

/// <summary>Progress file warning to show the player.</summary>
/// <param name="Message">Display-ready message.</param>
/// <param name="FileName">Progress file name (no folder).</param>
internal sealed record ProgressWarning(string Message, string FileName);

/// <summary>
/// Tracks levels and player progress: availability, unlocks, best times, and saving.
/// </summary>
/// <remarks>
/// No events here. Warnings are returned as <see cref="ProgressWarning"/> for
/// <see cref="GameController"/> to raise.
/// </remarks>
internal sealed class LevelProgression
{
    private readonly LevelSlot[] _slots;
    private readonly ProgressRepository? _progressFile;

    // Highest level earned. This is what gets saved; skip-unlocks past broken
    // tracks are recomputed, not saved.
    private int _highestEarnedLevel = SavedProgress.Fresh.HighestEarnedLevel;
    private bool _unsaved;
    private ProgressWarning? _loadWarning;

    // False if the file existed but couldn't be read, so we don't overwrite it.
    private bool _mayReplaceTheFile = true;

    /// <summary>Reads every level's track file, then the progress file.</summary>
    /// <param name="tracksFolder">Folder with <c>level1.json</c>..<c>level{levelCount}.json</c>.</param>
    /// <param name="levelCount">Number of levels.</param>
    /// <param name="stepSeconds">Loop step length (for the tunneling check).</param>
    /// <param name="progressFile">Progress file, or null for memory only.</param>
    public LevelProgression(string tracksFolder, int levelCount, double stepSeconds, string? progressFile)
    {
        _slots = LoadLevels(tracksFolder, levelCount, stepSeconds);

        if (progressFile is null)
        {
            _progressFile = null;
        }
        else
        {
            _progressFile = new ProgressRepository(progressFile, levelCount);
        }

        LoadProgress();
        Levels = BuildLevelList();
    }

    /// <summary>Total levels, including unavailable ones.</summary>
    public int Count
    {
        get { return _slots.Length; }
    }

    /// <summary>Level list for the menu. Rebuilt after each finish.</summary>
    public IReadOnlyList<LevelInfo> Levels { get; private set; }

    /// <summary>Level by number (1-based).</summary>
    public LevelSlot Slot(int levelNumber)
    {
        return _slots[levelNumber - 1];
    }

    /// <summary>Returns the load warning once, then null.</summary>
    public ProgressWarning? TakeLoadWarning()
    {
        ProgressWarning? warning = _loadWarning;
        _loadWarning = null;
        return warning;
    }

    /// <summary>Level that must be finished to unlock this one.</summary>
    public int LevelToFinishFirst(LevelSlot locked)
    {
        // Skip unavailable levels.
        for (int index = locked.Number - 2; index >= 0; index--)
        {
            if (_slots[index].IsAvailable)
            {
                return _slots[index].Number;
            }
        }

        return locked.Number - 1;
    }

    /// <summary>Updates best time and unlocks after a finish, then saves if changed.</summary>
    /// <returns>
    /// Warning if the save failed, else null. Doesn't save if the file was unreadable at
    /// startup (already warned).
    /// </returns>
    public ProgressWarning? RecordFinish(LevelSlot level, double totalSeconds)
    {
        if (level.BestTimeSeconds is null || totalSeconds < level.BestTimeSeconds)
        {
            level.BestTimeSeconds = totalSeconds;
            _unsaved = true;
        }

        // Unlock the next level (none after the last).
        int earned = Math.Min(level.Number + 1, _slots.Length);
        if (earned > _highestEarnedLevel)
        {
            _highestEarnedLevel = earned;
            _unsaved = true;
        }

        ApplyUnlocks();
        Levels = BuildLevelList();
        return Save();
    }

    /// <summary>Loads saved progress. Problems are stored for <see cref="TakeLoadWarning"/>.</summary>
    private void LoadProgress()
    {
        if (_progressFile is not null)
        {
            ProgressLoadResult loaded = _progressFile.Load();

            _highestEarnedLevel = loaded.Progress.HighestEarnedLevel;
            foreach (LevelSlot slot in _slots)
            {
                // Keep best times for missing tracks so the next save doesn't lose them.
                slot.BestTimeSeconds = loaded.Progress.BestTimeFor(slot.Number);
            }

            if (loaded.Outcome == ProgressLoadOutcome.Reset)
            {
                string oldFile;
                if (loaded.BackupFileName is null)
                {
                    oldFile = "The old file could not be set aside and will be replaced at the next save.";
                }
                else
                {
                    oldFile = $"The old file was kept as {loaded.BackupFileName}.";
                }

                _loadWarning = new ProgressWarning(
                    $"Saved progress could not be used, so progress starts again from level 1. {oldFile} {loaded.Problem}",
                    _progressFile.FileName);
            }
            else if (loaded.Outcome == ProgressLoadOutcome.Unreadable)
            {
                _mayReplaceTheFile = false;
                _loadWarning = new ProgressWarning(
                    "Saved progress could not be read, so this session starts from level 1 and will not be saved. "
                    + $"The file was left as it is. {loaded.Problem}",
                    _progressFile.FileName);
            }
        }

        ApplyUnlocks();
    }

    /// <summary>Saves if changed. On failure returns a warning and retries next finish.</summary>
    private ProgressWarning? Save()
    {
        if (_progressFile is null || !_mayReplaceTheFile || !_unsaved)
        {
            return null;
        }

        var bestTimes = new Dictionary<int, double>();
        foreach (LevelSlot slot in _slots)
        {
            if (slot.BestTimeSeconds is double seconds)
            {
                bestTimes.Add(slot.Number, seconds);
            }
        }

        try
        {
            _progressFile.Save(new SavedProgress(_highestEarnedLevel, bestTimes));
            _unsaved = false;
            return null;
        }
        catch (ProgressSaveException ex)
        {
            return new ProgressWarning(
                $"Progress could not be saved. It will be tried again the next time a level is finished. {ex.Message}",
                ex.FileName);
        }
    }

    /// <summary>Sets locks from the highest earned level, skipping past unavailable ones.</summary>
    private void ApplyUnlocks()
    {
        for (int index = 0; index < _slots.Length; index++)
        {
            _slots[index].IsUnlocked = index < _highestEarnedLevel;
        }

        // Levels are 1-based.
        UnlockFrom(_slots, _highestEarnedLevel - 1);
    }

    /// <summary>Unlocks a level, plus the next ones while they're unavailable.</summary>
    private static void UnlockFrom(LevelSlot[] slots, int index)
    {
        for (; index < slots.Length; index++)
        {
            slots[index].IsUnlocked = true;
            if (slots[index].IsAvailable)
            {
                return;
            }
        }
    }

    private IReadOnlyList<LevelInfo> BuildLevelList()
    {
        var infos = new LevelInfo[_slots.Length];
        for (int index = 0; index < infos.Length; index++)
        {
            LevelSlot slot = _slots[index];
            infos[index] = new LevelInfo(slot.Number, slot.Name, slot.IsUnlocked, slot.BestTimeSeconds)
            {
                IsAvailable = slot.IsAvailable,
                UnavailableReason = slot.Problem,
            };
        }

        return Array.AsReadOnly(infos);
    }

    /// <summary>Loads all track files. Bad ones mark the level unavailable.</summary>
    private static LevelSlot[] LoadLevels(string tracksFolder, int levelCount, double stepSeconds)
    {
        // TODO (M5): use the car's real top speed.
        var loader = new TrackLoader(new TrackLoaderOptions { StepSeconds = stepSeconds });
        IReadOnlyList<TrackCatalogEntry> entries = TrackCatalog.LoadAll(tracksFolder, levelCount, loader);

        var slots = new LevelSlot[entries.Count];
        for (int index = 0; index < slots.Length; index++)
        {
            slots[index] = new LevelSlot(entries[index]);
        }

        return slots;
    }
}
