using RacingGame.Controller.Input;
using RacingGame.Controller.Loop;

namespace RacingGame.Controller;

/// <summary>
/// Main controller the view talks to. Owns the game state, turns key events into input,
/// runs the fixed-step loop and reports back through events.
/// </summary>
/// <remarks>
/// Handles state flow, the clock and the event queue. Levels/progress live in
/// <see cref="LevelProgression"/>, per-attempt state in <see cref="RaceAttempt"/>.
/// Car movement, walls and laps come in M5 via <see cref="ReportWallHit"/> and
/// <see cref="ReportLapCompleted"/>. Not thread-safe.
/// </remarks>
public sealed class GameController : IGameController
{
    /// <summary>Number of levels. Level n loads from <c>level{n}.json</c>.</summary>
    public const int LevelCount = 5;

    private readonly GameStateMachine _machine = new GameStateMachine();
    private readonly ITickSource _tickSource;
    private readonly GameLoop _loop;
    private readonly KeyboardInputSource _keyboard;
    private readonly IInputSource _inputSource;
    private readonly LevelProgression _progression;
    private readonly long _countdownSteps;

    // Events are queued during a change and raised in order once state is consistent.
    // Handlers can call back in (e.g. RestartLevel from WallHit); those events go to the
    // back of the queue so ordering is preserved.
    private readonly Queue<Action> _pendingEvents = new Queue<Action>();
    private bool _deliveringEvents;

    // True while a tick's steps are running. Stepping and event delivery never overlap.
    private bool _stepping;

    // Null when no level is loaded (menu, controls).
    private RaceAttempt? _attempt;
    private bool _resyncOnNextTick;
    private bool _disposed;

    /// <param name="tickSource">Real-time source. Started on level start, stopped when idle.</param>
    /// <param name="options">Settings, or null for defaults.</param>
    /// <remarks>
    /// Reads track and progress files. Bad track files mark that level unavailable instead of
    /// throwing. A corrupt progress file is set aside and progress resets; an unreadable one
    /// disables saving for the session. Both cases warn on the first <see cref="StartLevel"/>.
    /// </remarks>
    public GameController(ITickSource tickSource, GameControllerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(tickSource);
        if (options is null)
        {
            options = new GameControllerOptions();
        }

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

        // TODO: add serial joystick as a second source.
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
    public GameState State
    {
        get { return _machine.State; }
    }

    /// <inheritdoc />
    public IReadOnlyList<LevelInfo> Levels
    {
        get { return _progression.Levels; }
    }

    /// <summary>
    /// Test hook for race rules until M5. Called once per race step, after the clock
    /// advances and the time limit is checked.
    /// </summary>
    internal Action? RaceRulesStandIn { get; set; }

    // Only valid when a level is loaded.
    private RaceAttempt Attempt
    {
        get
        {
            if (_attempt is null)
            {
                throw new InvalidOperationException("No level is loaded.");
            }

            return _attempt;
        }
    }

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

        // Report a bad progress file once, on the first level start.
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

        // Ignore auto-repeat so holding Escape only toggles pause once.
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

        if (State == GameState.Countdown || State == GameState.Racing)
        {
            // We only started the clock in these states, so only stop it here.
            StopClock();
        }

        // Drop any pending events.
        _pendingEvents.Clear();
    }

    /// <inheritdoc />
    public void KeyUp(InputKey key)
    {
        _keyboard.KeyUp(key);
    }

    /// <inheritdoc />
    public void ReleaseAllKeys()
    {
        _keyboard.ReleaseAll();
    }

    /// <summary>Car hit a wall. Raises <see cref="WallHit"/>. Ignored unless racing.</summary>
    /// <param name="restartRequired">True if the crash ends the attempt (goes to Crashed).</param>
    internal void ReportWallHit(bool restartRequired)
    {
        if (_disposed || State != GameState.Racing)
        {
            return;
        }

        RaceSnapshot atImpact = CreateSnapshot();
        var args = new WallHitEventArgs(atImpact.CarX, atImpact.CarY, restartRequired);
        _pendingEvents.Enqueue(() =>
        {
            EventHandler<WallHitEventArgs>? handler = WallHit;
            if (handler is not null)
            {
                handler(this, args);
            }
        });

        if (restartRequired)
        {
            Apply(GameTrigger.Crash);
        }

        DeliverEvents();
    }

    /// <summary>
    /// Valid lap completed. Raises <see cref="LapCompleted"/> and finishes the race on the
    /// last lap. Ignored unless racing.
    /// </summary>
    /// <exception cref="InvalidOperationException">No race step has run yet.</exception>
    internal void ReportLapCompleted()
    {
        if (_disposed || State != GameState.Racing || _attempt is null)
        {
            return;
        }

        RaceAttempt attempt = _attempt;
        if (attempt.RaceSteps == 0)
        {
            // A zero-time lap is a rules bug and would save a best time of 0.
            throw new InvalidOperationException("A lap cannot be completed before the race has run a step.");
        }

        LevelSlot level = attempt.Level;
        double stepSeconds = _loop.StepSeconds;

        attempt.LapsCompleted++;
        double totalSeconds = attempt.RaceSteps * stepSeconds;
        double lapSeconds = (attempt.RaceSteps - attempt.RaceStepsAtLapStart) * stepSeconds;
        attempt.RaceStepsAtLapStart = attempt.RaceSteps;

        var args = new LapCompletedEventArgs(attempt.LapsCompleted, level.Laps, lapSeconds, totalSeconds);
        _pendingEvents.Enqueue(() =>
        {
            EventHandler<LapCompletedEventArgs>? handler = LapCompleted;
            if (handler is not null)
            {
                handler(this, args);
            }
        });

        if (attempt.LapsCompleted >= level.Laps)
        {
            // Save failure is just a warning, raised before the switch to Finished.
            QueueProgressWarning(_progression.RecordFinish(level, totalSeconds));
            Apply(GameTrigger.FinishRace);
        }

        DeliverEvents();
    }

    /// <summary>Fires a trigger and runs the entry logic for the new state.</summary>
    /// <returns>False if the move isn't allowed (nothing changes).</returns>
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

    /// <summary>Loads a level at the start line. Used for start and restart.</summary>
    private void BeginLevel(LevelSlot level, GameTrigger trigger)
    {
        GameState previous = State;
        _machine.TryFire(trigger);

        // Fresh attempt: reset clock, laps, input and steering.
        _attempt = new RaceAttempt(level, _countdownSteps, _loop.WholeStepsWithin(level.TimeLimitSeconds));

        if (_attempt.CountdownStepsLeft == 0)
        {
            // No countdown, go straight to Racing.
            _machine.TryFire(GameTrigger.CountdownFinished);
        }

        StartClock();
        QueueStateChanged(previous);

        // Send a frame now so the view can draw the start line.
        QueueFrame();
    }

    private void OnTick(object? sender, TickEventArgs e)
    {
        if (State != GameState.Countdown && State != GameState.Racing)
        {
            return;
        }

        if (_deliveringEvents)
        {
            // A handler is still running (e.g. a message box pumping the timer). Hold the
            // game until it returns; the next tick is capped at one step.
            _resyncOnNextTick = true;
            return;
        }

        double elapsedSeconds = e.ElapsedSeconds;
        if (_resyncOnNextTick)
        {
            // First tick after start/resume/stall: cap at one step so idle time isn't simulated.
            _resyncOnNextTick = false;
            elapsedSeconds = Math.Min(elapsedSeconds, _loop.StepSeconds);
        }

        // Events are queued during steps and raised after the tick finishes.
        _stepping = true;
        try
        {
            _loop.Advance(elapsedSeconds);
        }
        catch
        {
            // Step threw, so throw out events from the unfinished tick.
            _pendingEvents.Clear();
            throw;
        }
        finally
        {
            _stepping = false;
        }

        DeliverEvents();
    }

    /// <summary>One fixed simulation step.</summary>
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

        // Check the time limit before the rules so no lap can finish past it.
        if (attempt.RaceSteps > attempt.TimeLimitSteps)
        {
            Apply(GameTrigger.TimeExpired);
            return;
        }

        // TODO (M5): physics, collision/crash, laps.
        Action? raceRules = RaceRulesStandIn;
        if (raceRules is not null)
        {
            raceRules();
        }
    }

    private void StartClock()
    {
        // Clear leftover partial step.
        _loop.Reset();
        _resyncOnNextTick = true;
        _tickSource.Start();
    }

    private void StopClock()
    {
        _tickSource.Stop();
    }

    private RaceSnapshot CreateSnapshot()
    {
        RaceAttempt attempt = Attempt;
        LevelSlot level = attempt.Level;
        double stepSeconds = _loop.StepSeconds;

        // Car position/heading/speed stay 0 until M5.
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

        RaceSnapshot? snapshot = null;
        if (_attempt is not null)
        {
            snapshot = CreateSnapshot();
        }

        var args = new GameStateChangedEventArgs(previous, State, snapshot);
        _pendingEvents.Enqueue(() =>
        {
            EventHandler<GameStateChangedEventArgs>? handler = StateChanged;
            if (handler is not null)
            {
                handler(this, args);
            }
        });
    }

    private void QueueFrame()
    {
        if (_attempt is null)
        {
            return;
        }

        var args = new RaceFrameEventArgs(CreateSnapshot());
        _pendingEvents.Enqueue(() =>
        {
            EventHandler<RaceFrameEventArgs>? handler = FrameReady;
            if (handler is not null)
            {
                handler(this, args);
            }
        });
    }

    private void QueueError(ErrorSeverity severity, string message, string? sourceFile = null)
    {
        var args = new ControllerErrorEventArgs(severity, message, sourceFile);
        _pendingEvents.Enqueue(() =>
        {
            EventHandler<ControllerErrorEventArgs>? handler = ErrorOccurred;
            if (handler is not null)
            {
                handler(this, args);
            }
        });
    }

    /// <summary>Queues any progress file warning from <see cref="LevelProgression"/>.</summary>
    private void QueueProgressWarning(ProgressWarning? warning)
    {
        if (warning is not null)
        {
            QueueError(ErrorSeverity.Warning, warning.Message, warning.FileName);
        }
    }

    /// <summary>Raises non-fatal track loader warnings, once per level.</summary>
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
            // Called from inside a step; OnTick raises it after the tick.
            return;
        }

        if (_deliveringEvents)
        {
            // Re-entrant call from a handler; the outer loop will deliver it.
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
