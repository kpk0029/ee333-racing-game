using RacingGame.Controller.Input;
using RacingGame.Controller.Loop;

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
/// <para>
/// This class does three jobs: the flow from state to state, the clock, and the queue of
/// events for the view. The levels and the player's progress are kept by
/// <see cref="LevelProgression"/>, and everything that belongs to one attempt at a level by
/// <see cref="RaceAttempt"/>.
/// </para>
/// <para>Not thread-safe: see the remarks on <see cref="IGameController"/>.</para>
/// </remarks>
public sealed class GameController : IGameController
{
    /// <summary>How many levels the game has. Level n is read from <c>level{n}.json</c>.</summary>
    public const int LevelCount = 5;

    private readonly GameStateMachine _machine = new();
    private readonly ITickSource _tickSource;
    private readonly GameLoop _loop;
    private readonly KeyboardInputSource _keyboard;
    private readonly IInputSource _inputSource;
    private readonly LevelProgression _progression;
    private readonly long _countdownSteps;

    // Events wait in this queue while the controller is part-way through a change, and are
    // raised in order once it is consistent again. A handler may call straight back into the
    // controller (RestartLevel from a WallHit handler, say); the events from that call join
    // the queue behind the ones already waiting, so the view always sees them in the order
    // things happened.
    private readonly Queue<Action> _pendingEvents = new();
    private bool _deliveringEvents;

    // True while the game loop is running the steps of a tick. Simulating and raising events
    // never overlap: no tick is simulated while a handler is running (see OnTick), and no
    // handler is run while a step is half done (see DeliverEvents).
    private bool _stepping;

    // The attempt at the loaded level. Null when no level is loaded (main menu, controls screen).
    private RaceAttempt? _attempt;
    private bool _resyncOnNextTick;
    private bool _disposed;

    /// <param name="tickSource">
    /// Where real time comes from. The controller starts it when a level starts and stops it
    /// whenever nothing needs simulating (menus, pause, the end of a race).
    /// </param>
    /// <param name="options">Settings. Null means every default.</param>
    /// <remarks>
    /// The track files and the progress file are read here. A level whose file is missing or
    /// fails a check does not stop the game: it is listed in <see cref="Levels"/> as
    /// unavailable, with the reason. Nor does a progress file that cannot be used: one that was
    /// read and fails a check is set aside and progress starts again; one that could not be read
    /// at all is left alone and this session is not saved. Either way the first
    /// <see cref="StartLevel"/> raises a warning.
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
        _countdownSteps = _loop.StepsToCover(countdown);

        _keyboard = new KeyboardInputSource(options.Bindings);

        // A serial joystick joins here later as a second source.
        _inputSource = new CompositeInputSource(_keyboard);

        _progression = new LevelProgression(options.TracksFolder, LevelCount, _loop.StepSeconds, options.ProgressFile);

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
    public event EventHandler<WallHitEventArgs>? WallHit;

    /// <inheritdoc />
    public event EventHandler<ControllerErrorEventArgs>? ErrorOccurred;

    /// <inheritdoc />
    public GameState State => _machine.State;

    /// <inheritdoc />
    public IReadOnlyList<LevelInfo> Levels => _progression.Levels;

    /// <summary>
    /// Stands in for the race rules until milestone 5 builds them. It is called once in every
    /// race step, at the point where the rules will run: after the clock has moved on and the
    /// time limit has been checked. Only the tests set it. Milestone 5
    /// replaces it with the real physics, collision and lap rules, which report in through
    /// <see cref="ReportWallHit"/> and <see cref="ReportLapCompleted"/> just as a test does.
    /// </summary>
    internal Action? RaceRulesStandIn { get; set; }

    // The attempt under way. Only asked for in states that have a level loaded.
    private RaceAttempt Attempt => _attempt ?? throw new InvalidOperationException("No level is loaded.");

    /// <inheritdoc />
    public void ShowControls()
    {
        if (_disposed)
        {
            return;
        }

        Apply(GameTrigger.ShowControls);
        DeliverEvents();
    }

    /// <inheritdoc />
    public void StartLevel(int levelNumber)
    {
        if (_disposed)
        {
            return;
        }

        if (levelNumber < 1 || levelNumber > _progression.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(levelNumber),
                levelNumber,
                $"There is no level {levelNumber}. Levels run from 1 to {_progression.Count}.");
        }

        if (!_machine.CanFire(GameTrigger.StartLevel))
        {
            return;
        }

        // A progress file that could not be used when the game opened is reported once, the
        // first time a level is asked for.
        QueueProgressWarning(_progression.TakeLoadWarning());

        LevelSlot level = _progression.Slot(levelNumber);
        if (!level.IsAvailable)
        {
            QueueError(
                ErrorSeverity.Error, $"Level {level.Number} is unavailable. {level.Problem}", level.FileName);
        }
        else if (!level.IsUnlocked)
        {
            QueueError(
                ErrorSeverity.Warning,
                $"Level {level.Number} is locked. Finish level {_progression.LevelToFinishFirst(level)} to unlock it.");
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
        if (_disposed)
        {
            return;
        }

        Apply(GameTrigger.Pause);
        DeliverEvents();
    }

    /// <inheritdoc />
    public void Resume()
    {
        if (_disposed)
        {
            return;
        }

        Apply(GameTrigger.Resume);
        DeliverEvents();
    }

    /// <inheritdoc />
    public void RestartLevel()
    {
        if (_disposed)
        {
            return;
        }

        if (_attempt is not null && _machine.CanFire(GameTrigger.RestartLevel))
        {
            BeginLevel(_attempt.Level, GameTrigger.RestartLevel);
        }

        DeliverEvents();
    }

    /// <inheritdoc />
    public void ReturnToMenu()
    {
        if (_disposed)
        {
            return;
        }

        Apply(GameTrigger.ReturnToMenu);
        DeliverEvents();
    }

    /// <inheritdoc />
    public void KeyDown(InputKey key)
    {
        if (_disposed)
        {
            return;
        }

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
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tickSource.Tick -= OnTick;

        if (State is GameState.Countdown or GameState.Racing)
        {
            // The clock runs only in these two states, and it was this controller that started
            // it. In any other state the tick source is left exactly as it is.
            StopClock();
        }

        // Nothing more is raised, not even what was already waiting.
        _pendingEvents.Clear();
    }

    /// <inheritdoc />
    public void KeyUp(InputKey key) => _keyboard.KeyUp(key);

    /// <inheritdoc />
    public void ReleaseAllKeys() => _keyboard.ReleaseAll();

    /// <summary>
    /// For the race rules (milestone 5): the car hit a wall. Raises <see cref="WallHit"/>.
    /// Ignored unless the state is <see cref="GameState.Racing"/>.
    /// </summary>
    /// <param name="restartRequired">
    /// True when the level's crash rule ends the attempt, which moves the game to
    /// <see cref="GameState.Crashed"/>. False when the car is only stopped at the wall.
    /// </param>
    internal void ReportWallHit(bool restartRequired)
    {
        if (_disposed || State != GameState.Racing)
        {
            return;
        }

        RaceSnapshot atImpact = CreateSnapshot();
        var args = new WallHitEventArgs(atImpact.CarX, atImpact.CarY, restartRequired);
        _pendingEvents.Enqueue(() => WallHit?.Invoke(this, args));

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
    /// <exception cref="InvalidOperationException">The race has not run a single step yet.</exception>
    internal void ReportLapCompleted()
    {
        if (_disposed || State != GameState.Racing || _attempt is null)
        {
            return;
        }

        RaceAttempt attempt = _attempt;
        if (attempt.RaceSteps == 0)
        {
            // A lap takes time. One reported before the race clock has moved is a mistake in
            // the rules, and letting it through would record a best time of zero.
            throw new InvalidOperationException("A lap cannot be completed before the race has run a step.");
        }

        LevelSlot level = attempt.Level;
        double stepSeconds = _loop.StepSeconds;

        attempt.LapsCompleted++;
        double totalSeconds = attempt.RaceSteps * stepSeconds;
        double lapSeconds = (attempt.RaceSteps - attempt.RaceStepsAtLapStart) * stepSeconds;
        attempt.RaceStepsAtLapStart = attempt.RaceSteps;

        var args = new LapCompletedEventArgs(attempt.LapsCompleted, level.Laps, lapSeconds, totalSeconds);
        _pendingEvents.Enqueue(() => LapCompleted?.Invoke(this, args));

        if (attempt.LapsCompleted >= level.Laps)
        {
            // A save that fails is a warning between the last lap and the change to Finished.
            QueueProgressWarning(_progression.RecordFinish(level, totalSeconds));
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
                _attempt = null;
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

        // A new attempt, so nothing carries over from the one before: clock, laps, input, steering.
        _attempt = new RaceAttempt(level, _countdownSteps, _loop.WholeStepsWithin(level.TimeLimitSeconds));

        if (_attempt.CountdownStepsLeft == 0)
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

        if (_deliveringEvents)
        {
            // A view handler has not returned yet. It may be showing a message box, whose own
            // message loop lets the timer keep ticking. The game stands still until the
            // handler is done, and the tick after that counts for one step at most.
            _resyncOnNextTick = true;
            return;
        }

        double elapsedSeconds = e.ElapsedSeconds;
        if (_resyncOnNextTick)
        {
            // First tick after a start, a resume or a handler that held the game still. The
            // source may report time that passed while nothing was being simulated, so this
            // tick counts for one step at most.
            _resyncOnNextTick = false;
            elapsedSeconds = Math.Min(elapsedSeconds, _loop.StepSeconds);
        }

        // The steps only queue their events. They are raised together once the tick is done,
        // so a view handler never runs while a step is half finished.
        _stepping = true;
        try
        {
            _loop.Advance(elapsedSeconds);
        }
        catch
        {
            // A step failed part-way. What it had queued describes a tick that never finished.
            _pendingEvents.Clear();
            throw;
        }
        finally
        {
            _stepping = false;
        }

        DeliverEvents();
    }

    /// <summary>One fixed step of simulated time. Called by the game loop.</summary>
    private void Step(double stepSeconds)
    {
        switch (State)
        {
            case GameState.Countdown:
                RaceAttempt counting = Attempt;
                counting.CountdownStepsLeft--;
                if (counting.CountdownStepsLeft <= 0)
                {
                    counting.CountdownStepsLeft = 0;
                    Apply(GameTrigger.CountdownFinished);
                }

                break;

            case GameState.Racing:
                StepRace(Attempt, stepSeconds);
                break;
        }
    }

    private void StepRace(RaceAttempt attempt, double stepSeconds)
    {
        ControlInput raw = _inputSource.Poll();
        attempt.Input = raw.WithSteer(attempt.Steering.Step(raw.Steer, stepSeconds));

        attempt.RaceSteps++;

        // The time limit is checked before the race rules run. A step past the limit is not
        // raced at all, so no lap can be completed on it and no best time can be above the limit.
        if (attempt.RaceSteps > attempt.TimeLimitSteps)
        {
            Apply(GameTrigger.TimeExpired);
            return;
        }

        // Milestone 5 puts the race rules here, in this order: physics, collision and
        // crash policy, laps. They report in through ReportWallHit and ReportLapCompleted.
        RaceRulesStandIn?.Invoke();
    }

    private void StartClock()
    {
        // Drop any fraction of a step left over from before the stop.
        _loop.Reset();
        _resyncOnNextTick = true;
        _tickSource.Start();
    }

    private void StopClock() => _tickSource.Stop();

    private RaceSnapshot CreateSnapshot()
    {
        RaceAttempt attempt = Attempt;
        LevelSlot level = attempt.Level;
        double stepSeconds = _loop.StepSeconds;

        // CarX, CarY, CarHeadingRadians and CarSpeed stay at zero until milestone 5 moves the car.
        return new RaceSnapshot
        {
            State = State,
            LevelNumber = level.Number,
            Input = attempt.Input,
            ElapsedSeconds = attempt.RaceSteps * stepSeconds,
            TimeLimitSeconds = level.TimeLimitSeconds,
            CountdownSecondsRemaining = attempt.CountdownStepsLeft * stepSeconds,
            CurrentLap = Math.Min(attempt.LapsCompleted + 1, level.Laps),
            TotalLaps = level.Laps,
            BestTimeSeconds = attempt.BestTimeAtStart,
        };
    }

    private void QueueStateChanged(GameState previous)
    {
        if (previous == State)
        {
            return;
        }

        var args = new GameStateChangedEventArgs(previous, State, _attempt is null ? null : CreateSnapshot());
        _pendingEvents.Enqueue(() => StateChanged?.Invoke(this, args));
    }

    private void QueueFrame()
    {
        if (_attempt is null)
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

    /// <summary>Queues what <see cref="LevelProgression"/> had to say about the progress file, if anything.</summary>
    private void QueueProgressWarning(ProgressWarning? warning)
    {
        if (warning is not null)
        {
            QueueError(ErrorSeverity.Warning, warning.Message, warning.FileName);
        }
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

    private void DeliverEvents()
    {
        if (_stepping)
        {
            // The race rules reported something from inside a step. It waits in the queue
            // until the tick's steps are all done, and OnTick raises it then.
            return;
        }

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
}
