using RacingGame.Controller.Persistence;

namespace RacingGame.Controller;

/// <summary>Something about the progress file that the player should be told.</summary>
/// <param name="Message">A sentence the view can show as it is.</param>
/// <param name="FileName">The progress file's name, without its folder.</param>
internal sealed record ProgressWarning(string Message, string FileName);

/// <summary>
/// The levels and how far the player has got through them: which levels can be played, which
/// are unlocked, the best time on each, and the progress file all of that is read from and
/// saved to.
/// </summary>
/// <remarks>
/// It raises no events. Anything the player should be told comes back to
/// <see cref="GameController"/> as a <see cref="ProgressWarning"/>, and the controller decides
/// when to raise it.
/// </remarks>
internal sealed class LevelProgression
{
    private readonly LevelSlot[] _slots;
    private readonly ProgressRepository? _progressFile;

    // The highest level the player has earned by finishing the one before it. This is the
    // number that is saved. Levels unlocked only to get past an unusable track file are
    // worked out from it each time and never saved.
    private int _highestEarnedLevel = SavedProgress.Fresh.HighestEarnedLevel;
    private bool _unsaved;
    private ProgressWarning? _loadWarning;

    // False when the progress file was there but could not be read. Saving would replace
    // progress nobody has seen, so that session keeps its progress in memory only.
    private bool _mayReplaceTheFile = true;

    /// <summary>Reads every level's track file, then the progress file.</summary>
    /// <param name="tracksFolder">The folder holding <c>level1.json</c> to <c>level{levelCount}.json</c>.</param>
    /// <param name="levelCount">How many levels the game has.</param>
    /// <param name="stepSeconds">The game loop's step, which the track loader's no-tunneling rule needs.</param>
    /// <param name="progressFile">The progress file, or null to keep progress in memory only.</param>
    public LevelProgression(string tracksFolder, int levelCount, double stepSeconds, string? progressFile)
    {
        _slots = LoadLevels(tracksFolder, levelCount, stepSeconds);
        _progressFile = progressFile is null ? null : new ProgressRepository(progressFile, levelCount);
        LoadProgress();
        Levels = BuildLevelList();
    }

    /// <summary>How many levels there are, playable or not.</summary>
    public int Count => _slots.Length;

    /// <summary>What the menu shows. A new list is built after every finish.</summary>
    public IReadOnlyList<LevelInfo> Levels { get; private set; }

    /// <summary>The level with this number, from 1 to <see cref="Count"/>.</summary>
    public LevelSlot Slot(int levelNumber) => _slots[levelNumber - 1];

    /// <summary>
    /// The warning about a progress file that could not be used when the game opened, the
    /// first time this is called. Null after that, and null when there was nothing wrong.
    /// </summary>
    public ProgressWarning? TakeLoadWarning()
    {
        ProgressWarning? warning = _loadWarning;
        _loadWarning = null;
        return warning;
    }

    /// <summary>The level a player has to finish to unlock the given locked level.</summary>
    public int LevelToFinishFirst(LevelSlot locked)
    {
        // Unavailable levels are passed over when unlocking, so look for the nearest one that can be played.
        for (int index = locked.Number - 2; index >= 0; index--)
        {
            if (_slots[index].IsAvailable)
            {
                return _slots[index].Number;
            }
        }

        return locked.Number - 1;
    }

    /// <summary>
    /// Works out what finishing a level changes (its best time, the level it earns), then saves
    /// if anything changed.
    /// </summary>
    /// <returns>
    /// A warning when the save failed, otherwise null. The progress is kept in memory either
    /// way. Nothing is saved, and nothing is warned about, in a session whose progress file
    /// could not be read when the game opened: that was reported once already.
    /// </returns>
    public ProgressWarning? RecordFinish(LevelSlot level, double totalSeconds)
    {
        if (level.BestTimeSeconds is null || totalSeconds < level.BestTimeSeconds)
        {
            level.BestTimeSeconds = totalSeconds;
            _unsaved = true;
        }

        // Finishing a level earns the next one. The last level has no next one.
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

    /// <summary>
    /// Reads the progress file, when there is one, into the level slots. A file that could not
    /// be used, or could not be read at all, is remembered for <see cref="TakeLoadWarning"/>.
    /// </summary>
    private void LoadProgress()
    {
        if (_progressFile is not null)
        {
            ProgressLoadResult loaded = _progressFile.Load();

            _highestEarnedLevel = loaded.Progress.HighestEarnedLevel;
            foreach (LevelSlot slot in _slots)
            {
                // A level whose track file is missing keeps its best time, so it is not lost at the next save.
                slot.BestTimeSeconds = loaded.Progress.BestTimeFor(slot.Number);
            }

            if (loaded.Outcome == ProgressLoadOutcome.Reset)
            {
                string oldFile = loaded.BackupFileName is null
                    ? "The old file could not be set aside and will be replaced at the next save."
                    : $"The old file was kept as {loaded.BackupFileName}.";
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

    /// <summary>
    /// Writes progress to the file if it has changed since the last successful save. A save
    /// that fails comes back as a warning and is tried again at the next finish.
    /// </summary>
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

    /// <summary>
    /// Sets every level's lock from the highest level the player has earned: levels up to
    /// that one are unlocked, and if that one cannot be played the lock moves on past it.
    /// </summary>
    private void ApplyUnlocks()
    {
        for (int index = 0; index < _slots.Length; index++)
        {
            _slots[index].IsUnlocked = index < _highestEarnedLevel;
        }

        // Level numbers start at 1, so the highest earned level sits at this index.
        UnlockFrom(_slots, _highestEarnedLevel - 1);
    }

    /// <summary>
    /// Unlocks the level at the index. While that level cannot be played, the one after it is
    /// unlocked too, so one bad track file does not shut off the rest of the game.
    /// </summary>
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

    /// <summary>Reads every level's track file. A file that cannot be used leaves its level unavailable.</summary>
    private static LevelSlot[] LoadLevels(string tracksFolder, int levelCount, double stepSeconds)
    {
        // The loader's default top speed is a stand-in until milestone 5 brings the car's real one.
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
