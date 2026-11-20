using RacingGame.Controller.Input;
using RacingGame.Controller.Loop;
using RacingGame.Controller.Persistence;

namespace RacingGame.Controller;

/// <summary>
/// The one class the view talks to. It owns the game state, turns key events into driving
/// input, runs the fixed-step loop and reports back through events.
/// </summary>
/// <remarks>
/// <para>
/// Real so far: the state machine, key handling, the countdown, the race clock, the time
/// limit, every event, the level list, which is read from the track files when the
/// controller is created, and best times and unlocks, which are read from the progress file
/// then and saved to it each time a finish changes them. Not here yet: the car does not
/// move, and nothing detects walls or laps. Those rules arrive in milestone 5 and report in
/// through <see cref="ReportWallHit"/> and <see cref="ReportLapCompleted"/>.
/// </para>
/// <para>Not thread-safe: see the remarks on <see cref="IGameController"/>.</para>
/// </remarks>
public sealed class GameController : IGameController
{
    /// <summary>How many levels the game has. Level n is read from <c>level{n}.json</c>.</summary>
    public const int LevelCount = 5;

    // Absorbs floating-point rounding when a number of seconds is turned into a number of steps.
    private const double Tolerance = 1e-9;

    private readonly GameStateMachine _machine = new();
    private readonly ITickSource _tickSource;
    private readonly GameLoop _loop;
    private readonly KeyboardInputSource _keyboard;
    private readonly IInputSource _inputSource;
    private readonly SteeringRamp _steering = new();
    private readonly LevelSlot[] _levelSlots;
    private readonly ProgressRepository? _progressFile;
    private readonly long _countdownSteps;

    // Events wait in this queue while the controller is part-way through a change, and are
    // raised in order once it is consistent again. A handler may call straight back into the
    // controller (RestartLevel from a Crashed handler, say); the events from that call join
    // the queue behind the ones already waiting, so the view always sees them in the order
    // things happened.
    private readonly Queue<Action> _pendingEvents = new();
    private bool _deliveringEvents;

    private IReadOnlyList<LevelInfo> _levels;
    private LevelSlot? _level;

    // The highest level the player has earned by finishing the one before it. This is the
    // number that is saved. Levels unlocked only to get past an unusable track file are
    // worked out from it each time and never saved.
    private int _highestEarnedLevel = SavedProgress.Fresh.HighestUnlockedLevel;
    private bool _progressUnsaved;
    private string? _unreportedProgressProblem;
    private ControlInput _input;
    private double? _bestTimeAtStart;
    private long _countdownStepsLeft;
    private long _timeLimitSteps;
    private long _raceSteps;
    private long _raceStepsAtLapStart;
    private int _lapsCompleted;
    private bool _resyncOnNextTick;

    /// <param name="tickSource">
    /// Where real time comes from. The controller starts it when a level starts and stops it
    /// whenever nothing needs simulating (menus, pause, the end of a race).
    /// </param>
    /// <param name="options">Settings. Null means every default.</param>
    /// <remarks>
    /// The track files and the progress file are read here. A level whose file is missing or
    /// fails a check does not stop the game: it is listed in <see cref="Levels"/> as
    /// unavailable, with the reason. Nor does a progress file that cannot be used: it is set
    /// aside, progress starts again, and the first <see cref="StartLevel"/> raises a warning.
    /// </remarks>
    public GameController(ITickSource tickSource, GameControllerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(tickSource);
        options ??= new GameControllerOptions();

        double countdown = options.CountdownSeconds;
        if (!(countdown >= 0.0) || double.IsInfinity(countdown))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), countdown, "The countdown must be zero or a positive, finite number of seconds.");
        }

        if (string.IsNullOrWhiteSpace(options.TracksFolder))
        {
            throw new ArgumentException("The tracks folder must be named.", nameof(options));
        }

        if (options.ProgressFile is not null && string.IsNullOrWhiteSpace(options.ProgressFile))
        {
            throw new ArgumentException(
                "The progress file must be named, or null to keep progress in memory only.", nameof(options));
        }

        _loop = new GameLoop(Step);
        _loop.FrameCompleted += (_, _) => QueueFrame();
        _countdownSteps = (long)Math.Ceiling((countdown / _loop.StepSeconds) - Tolerance);

        _keyboard = new KeyboardInputSource(options.Bindings);

        // A serial joystick joins here later as a second source.
        _inputSource = new CompositeInputSource(_keyboard);

        _levelSlots = LoadLevels(options.TracksFolder, _loop.StepSeconds);
        _progressFile = options.ProgressFile is null
            ? null
            : new ProgressRepository(options.ProgressFile, LevelCount);
        LoadProgress();
        _levels = BuildLevelList();

        _tickSource = tickSource;
        _tickSource.Tick += OnTick;
    }

    /// <inheritdoc />
    public event EventHandler<GameStateChangedEventArgs>? StateChanged;

    /// <inheritdoc />
    public event EventHandler<RaceFrameEventArgs>? FrameReady;

    /// <inheritdoc />
    public event EventHandler<LapCompletedEventArgs>? LapCompleted;

    /// <inheritdoc />
    public event EventHandler<CrashEventArgs>? Crashed;

    /// <inheritdoc />
    public event EventHandler<ControllerErrorEventArgs>? ErrorOccurred;

    /// <inheritdoc />
    public GameState State => _machine.State;

    /// <inheritdoc />
    public IReadOnlyList<LevelInfo> Levels => _levels;

    /// <inheritdoc />
    public void ShowControls()
    {
        Apply(GameTrigger.ShowControls);
        DeliverEvents();
    }

    /// <inheritdoc />
    public void StartLevel(int levelNumber)
    {
        if (levelNumber < 1 || levelNumber > _levelSlots.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(levelNumber),
                levelNumber,
                $"There is no level {levelNumber}. Levels run from 1 to {_levelSlots.Length}.");
        }

        if (!_machine.CanFire(GameTrigger.StartLevel))
        {
            return;
        }

        ReportProgressProblem();

        LevelSlot level = _levelSlots[levelNumber - 1];
        if (!level.IsAvailable)
        {
            QueueError(
                ErrorSeverity.Error, $"Level {level.Number} is unavailable. {level.Problem}", level.FileName);
        }
        else if (!level.IsUnlocked)
        {
            QueueError(
                ErrorSeverity.Warning,
                $"Level {level.Number} is locked. Finish level {LevelToFinishFirst(level)} to unlock it.");
        }
        else
        {
            ReportTrackWarnings(level);
            BeginLevel(level, GameTrigger.StartLevel);
        }

        DeliverEvents();
    }

    /// <inheritdoc />
    public void Pause()
    {
        Apply(GameTrigger.Pause);
        DeliverEvents();
    }

    /// <inheritdoc />
    public void Resume()
    {
        Apply(GameTrigger.Resume);
        DeliverEvents();
    }

    /// <inheritdoc />
    public void RestartLevel()
    {
        if (_level is not null && _machine.CanFire(GameTrigger.RestartLevel))
        {
            BeginLevel(_level, GameTrigger.RestartLevel);
        }

        DeliverEvents();
    }

    /// <inheritdoc />
    public void ReturnToMenu()
    {
        Apply(GameTrigger.ReturnToMenu);
        DeliverEvents();
    }

    /// <inheritdoc />
    public void KeyDown(InputKey key)
    {
        // Auto-repeat of a held key is not a fresh press, so holding Escape toggles pause once.
        bool freshPress = _keyboard.KeyDown(key);

        if (!freshPress
            || !_keyboard.Bindings.TryGetAction(key, out InputAction action)
            || action != InputAction.Pause)
        {
            return;
        }

        switch (State)
        {
            case GameState.Racing:
                Apply(GameTrigger.Pause);
                break;
            case GameState.Paused:
                Apply(GameTrigger.Resume);
                break;
            case GameState.Controls:
                Apply(GameTrigger.ReturnToMenu);
                break;
        }

        DeliverEvents();
    }

    /// <inheritdoc />
    public void KeyUp(InputKey key) => _keyboard.KeyUp(key);

    /// <inheritdoc />
    public void ReleaseAllKeys() => _keyboard.ReleaseAll();

    /// <summary>
    /// For the race rules (milestone 5): the car hit a wall. Raises <see cref="Crashed"/>.
    /// Ignored unless the state is <see cref="GameState.Racing"/>.
    /// </summary>
    /// <param name="restartRequired">
    /// True when the level's crash rule ends the attempt, which moves the game to
    /// <see cref="GameState.Crashed"/>. False when the car is only stopped at the wall.
    /// </param>
    internal void ReportWallHit(bool restartRequired)
    {
        if (State != GameState.Racing)
        {
            return;
        }

        RaceSnapshot atImpact = CreateSnapshot();
        var args = new CrashEventArgs(atImpact.CarX, atImpact.CarY, restartRequired);
        _pendingEvents.Enqueue(() => Crashed?.Invoke(this, args));

        if (restartRequired)
        {
            Apply(GameTrigger.Crash);
        }

        DeliverEvents();
    }

    /// <summary>
    /// For the race rules (milestone 5): the car crossed the finish line with every
    /// checkpoint done. Raises <see cref="LapCompleted"/> and, on the last lap, finishes
    /// the race. Ignored unless the state is <see cref="GameState.Racing"/>.
    /// </summary>
    internal void ReportLapCompleted()
    {
        if (State != GameState.Racing || _level is null)
        {
            return;
        }

        LevelSlot level = _level;
        double stepSeconds = _loop.StepSeconds;

        _lapsCompleted++;
        double totalSeconds = _raceSteps * stepSeconds;
        double lapSeconds = (_raceSteps - _raceStepsAtLapStart) * stepSeconds;
        _raceStepsAtLapStart = _raceSteps;

        var args = new LapCompletedEventArgs(_lapsCompleted, level.Laps, lapSeconds, totalSeconds);
        _pendingEvents.Enqueue(() => LapCompleted?.Invoke(this, args));

        if (_lapsCompleted >= level.Laps)
        {
            RecordFinish(level, totalSeconds);
            Apply(GameTrigger.FinishRace);
        }

        DeliverEvents();
    }

    /// <summary>
    /// Makes one move in the state machine and does what arriving in the new state calls for.
    /// </summary>
    /// <returns>False, with nothing changed, when the current state does not allow the move.</returns>
    private bool Apply(GameTrigger trigger)
    {
        GameState previous = State;
        if (!_machine.TryFire(trigger))
        {
            return false;
        }

        switch (State)
        {
            case GameState.MainMenu:
                StopClock();
                _level = null;
                break;

            case GameState.Racing when previous == GameState.Paused:
                StartClock();
                break;

            case GameState.Paused:
            case GameState.Crashed:
            case GameState.Finished:
            case GameState.Failed:
                StopClock();
                break;
        }

        QueueStateChanged(previous);
        return true;
    }

    /// <summary>Loads a level at its start line. Used for both a first start and a restart.</summary>
    private void BeginLevel(LevelSlot level, GameTrigger trigger)
    {
        GameState previous = State;
        _machine.TryFire(trigger);

        _level = level;
        _bestTimeAtStart = level.BestTimeSeconds;
        _timeLimitSteps = (long)Math.Floor((level.TimeLimitSeconds / _loop.StepSeconds) + Tolerance);
        _countdownStepsLeft = _countdownSteps;
        _raceSteps = 0;
        _raceStepsAtLapStart = 0;
        _lapsCompleted = 0;
        _input = ControlInput.None;
        _steering.Reset();

        if (_countdownStepsLeft == 0)
        {
            // Countdown turned off: the view sees a single change, straight to Racing.
            _machine.TryFire(GameTrigger.CountdownFinished);
        }

        StartClock();
        QueueStateChanged(previous);

        // One frame right away, so the view can draw the start line before the first tick.
        QueueFrame();
    }

    private void OnTick(object? sender, TickEventArgs e)
    {
        if (State is not (GameState.Countdown or GameState.Racing))
        {
            return;
        }

        double elapsedSeconds = e.ElapsedSeconds;
        if (_resyncOnNextTick)
        {
            // First tick after a start or a resume. The source may report time that passed
            // while nothing was being simulated, so this tick counts for one step at most.
            _resyncOnNextTick = false;
            elapsedSeconds = Math.Min(elapsedSeconds, _loop.StepSeconds);
        }

        // The steps only queue their events. They are raised together once the tick is done.
        _loop.Advance(elapsedSeconds);
        DeliverEvents();
    }

    /// <summary>One fixed step of simulated time. Called by the game loop.</summary>
    private void Step(double stepSeconds)
    {
        switch (State)
        {
            case GameState.Countdown:
                _countdownStepsLeft--;
                if (_countdownStepsLeft <= 0)
                {
                    _countdownStepsLeft = 0;
                    Apply(GameTrigger.CountdownFinished);
                }

                break;

            case GameState.Racing:
                StepRace(stepSeconds);
                break;
        }
    }

    private void StepRace(double stepSeconds)
    {
        ControlInput raw = _inputSource.Poll();
        _input = raw.WithSteer(_steering.Step(raw.Steer, stepSeconds));

        // Time is counted in whole steps, so pausing freezes the clock exactly and the
        // same inputs always give the same race time.
        _raceSteps++;

        // Milestone 5 adds the race rules here, in this order: physics, collision and
        // crash policy, laps. They report in through ReportWallHit and ReportLapCompleted.

        if (_raceSteps > _timeLimitSteps)
        {
            Apply(GameTrigger.TimeExpired);
        }
    }

    private void StartClock()
    {
        // Drop any fraction of a step left over from before the stop.
        _loop.Reset();
        _resyncOnNextTick = true;
        _tickSource.Start();
    }

    private void StopClock() => _tickSource.Stop();

    // Stand-in for LevelProgression (milestone 5): decides what a finish changes, then saves it.
    private void RecordFinish(LevelSlot level, double totalSeconds)
    {
        if (level.BestTimeSeconds is null || totalSeconds < level.BestTimeSeconds)
        {
            level.BestTimeSeconds = totalSeconds;
            _progressUnsaved = true;
        }

        // Finishing a level earns the next one. The last level has no next one.
        int earned = Math.Min(level.Number + 1, _levelSlots.Length);
        if (earned > _highestEarnedLevel)
        {
            _highestEarnedLevel = earned;
            _progressUnsaved = true;
        }

        ApplyUnlocks();
        _levels = BuildLevelList();
        SaveProgress();
    }

    /// <summary>
    /// Reads the progress file, when there is one, into the level slots. Raises nothing: a
    /// file that could not be used is remembered and reported by <see cref="ReportProgressProblem"/>.
    /// </summary>
    private void LoadProgress()
    {
        if (_progressFile is not null)
        {
            ProgressLoadResult loaded = _progressFile.Load();

            _highestEarnedLevel = loaded.Progress.HighestUnlockedLevel;
            foreach (LevelSlot slot in _levelSlots)
            {
                // A level whose track file is missing keeps its best time, so it is not lost at the next save.
                slot.BestTimeSeconds = loaded.Progress.BestTimeFor(slot.Number);
            }

            if (loaded.Outcome == ProgressLoadOutcome.Reset)
            {
                string oldFile = loaded.BackupFileName is null
                    ? "The old file could not be set aside and will be replaced at the next save."
                    : $"The old file was kept as {loaded.BackupFileName}.";
                _unreportedProgressProblem =
                    $"Saved progress could not be used, so progress starts again from level 1. {oldFile} {loaded.Problem}";
            }
        }

        ApplyUnlocks();
    }

    /// <summary>
    /// Writes progress to the file if it has changed since the last successful save. A save
    /// that fails is reported as a warning and tried again at the next finish.
    /// </summary>
    private void SaveProgress()
    {
        if (_progressFile is null || !_progressUnsaved)
        {
            return;
        }

        var bestTimes = new Dictionary<int, double>();
        foreach (LevelSlot slot in _levelSlots)
        {
            if (slot.BestTimeSeconds is double seconds)
            {
                bestTimes.Add(slot.Number, seconds);
            }
        }

        try
        {
            _progressFile.Save(new SavedProgress(_highestEarnedLevel, bestTimes));
            _progressUnsaved = false;
        }
        catch (ProgressSaveException ex)
        {
            QueueError(
                ErrorSeverity.Warning,
                $"Progress could not be saved. It will be tried again the next time a level is finished. {ex.Message}",
                ex.FileName);
        }
    }

    /// <summary>
    /// Raises the warning about a progress file that could not be used when the controller
    /// was created. Raised once, the first time a level is asked for.
    /// </summary>
    private void ReportProgressProblem()
    {
        if (_unreportedProgressProblem is null)
        {
            return;
        }

        QueueError(ErrorSeverity.Warning, _unreportedProgressProblem, _progressFile?.FileName);
        _unreportedProgressProblem = null;
    }

    private RaceSnapshot CreateSnapshot()
    {
        LevelSlot level = _level ?? throw new InvalidOperationException("No level is loaded.");
        double stepSeconds = _loop.StepSeconds;

        // CarX, CarY, CarHeading and CarSpeed stay at zero until milestone 5 moves the car.
        return new RaceSnapshot
        {
            State = State,
            LevelNumber = level.Number,
            Input = _input,
            ElapsedSeconds = _raceSteps * stepSeconds,
            TimeLimitSeconds = level.TimeLimitSeconds,
            CountdownSecondsRemaining = _countdownStepsLeft * stepSeconds,
            CurrentLap = Math.Min(_lapsCompleted + 1, level.Laps),
            TotalLaps = level.Laps,
            BestTimeSeconds = _bestTimeAtStart,
        };
    }

    private void QueueStateChanged(GameState previous)
    {
        if (previous == State)
        {
            return;
        }

        var args = new GameStateChangedEventArgs(previous, State, _level is null ? null : CreateSnapshot());
        _pendingEvents.Enqueue(() => StateChanged?.Invoke(this, args));
    }

    private void QueueFrame()
    {
        if (_level is null)
        {
            return;
        }

        var args = new RaceFrameEventArgs(CreateSnapshot());
        _pendingEvents.Enqueue(() => FrameReady?.Invoke(this, args));
    }

    private void QueueError(ErrorSeverity severity, string message, string? sourceFile = null)
    {
        var args = new ControllerErrorEventArgs(severity, message, sourceFile);
        _pendingEvents.Enqueue(() => ErrorOccurred?.Invoke(this, args));
    }

    /// <summary>
    /// Raises what the track loader had to say about a level's file that did not stop it
    /// loading. Each warning is raised once, the first time the level starts.
    /// </summary>
    private void ReportTrackWarnings(LevelSlot level)
    {
        foreach (string warning in level.UnreportedWarnings)
        {
            QueueError(ErrorSeverity.Warning, warning, level.FileName);
        }

        level.UnreportedWarnings.Clear();
    }

    /// <summary>The level a player has to finish to unlock the given locked level.</summary>
    private int LevelToFinishFirst(LevelSlot locked)
    {
        // Unavailable levels are passed over when unlocking, so look for the nearest one that can be played.
        for (int index = locked.Number - 2; index >= 0; index--)
        {
            if (_levelSlots[index].IsAvailable)
            {
                return _levelSlots[index].Number;
            }
        }

        return locked.Number - 1;
    }

    private void DeliverEvents()
    {
        if (_deliveringEvents)
        {
            // A handler called back into the controller while events were being raised.
            // The loop further up the call stack raises what was just queued, after the
            // current event has reached every one of its subscribers.
            return;
        }

        _deliveringEvents = true;
        try
        {
            while (_pendingEvents.TryDequeue(out Action? raise))
            {
                raise();
            }
        }
        catch
        {
            _pendingEvents.Clear();
            throw;
        }
        finally
        {
            _deliveringEvents = false;
        }
    }

    /// <summary>Reads every level's track file. A file that cannot be used leaves its level unavailable.</summary>
    private static LevelSlot[] LoadLevels(string tracksFolder, double stepSeconds)
    {
        // The loader's default top speed is a stand-in until milestone 5 brings the car's real one.
        var loader = new TrackLoader(new TrackLoaderOptions { StepSeconds = stepSeconds });
        IReadOnlyList<TrackCatalogEntry> entries = TrackCatalog.LoadAll(tracksFolder, LevelCount, loader);

        var slots = new LevelSlot[entries.Count];
        for (int index = 0; index < slots.Length; index++)
        {
            slots[index] = new LevelSlot(entries[index]);
        }

        return slots;
    }

    /// <summary>
    /// Sets every level's lock from the highest level the player has earned: levels up to
    /// that one are unlocked, and if that one cannot be played the lock moves on past it.
    /// </summary>
    private void ApplyUnlocks()
    {
        for (int index = 0; index < _levelSlots.Length; index++)
        {
            _levelSlots[index].IsUnlocked = index < _highestEarnedLevel;
        }

        // Level numbers start at 1, so the highest earned level sits at this index.
        UnlockFrom(_levelSlots, _highestEarnedLevel - 1);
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
        var infos = new LevelInfo[_levelSlots.Length];
        for (int index = 0; index < infos.Length; index++)
        {
            LevelSlot slot = _levelSlots[index];
            infos[index] = new LevelInfo(slot.Number, slot.Name, slot.IsUnlocked, slot.BestTimeSeconds)
            {
                IsAvailable = slot.IsAvailable,
                UnavailableReason = slot.Problem,
            };
        }

        return Array.AsReadOnly(infos);
    }

    /// <summary>What the controller tracks for one level. The model's Level replaces it later.</summary>
    private sealed class LevelSlot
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

        /// <summary>Why the track cannot be used, as "file: field: reason". Null when it loaded.</summary>
        public string? Problem { get; }

        /// <summary>Loader warnings that have not been raised yet.</summary>
        public List<string> UnreportedWarnings { get; }

        public bool IsAvailable => Track is not null;

        // Only a level with a track is ever started, so the zeros are never used.
        public int Laps => Track?.Laps ?? 0;

        public double TimeLimitSeconds => Track?.TimeLimitSeconds ?? 0.0;

        public bool IsUnlocked { get; set; }

        public double? BestTimeSeconds { get; set; }
    }
}
