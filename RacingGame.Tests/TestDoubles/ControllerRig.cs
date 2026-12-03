using RacingGame.Controller;
using RacingGame.Controller.Loop;

namespace RacingGame.Tests.TestDoubles;

/// <summary>
/// A <see cref="GameController"/> on a manual clock, with every event it raises written
/// down in the order it arrived. Its levels come from <see cref="TestTracks"/> unless a test
/// names another tracks folder. It keeps progress in memory unless a test names a progress
/// file, so no test ever reads or writes the real one in the user's application-data folder.
/// </summary>
public sealed class ControllerRig
{
    public const double Step = GameLoop.DefaultStepSeconds;
    public const int StepsPerSecond = GameLoop.DefaultStepsPerSecond;

    private readonly double _countdownSeconds;

    public ControllerRig(GameControllerOptions? options = null, string? tracksFolder = null, string? progressFile = null)
    {
        if (options is null)
        {
            options = new GameControllerOptions();
        }

        if (tracksFolder is null)
        {
            tracksFolder = TestTracks.Folder;
        }

        options = options with
        {
            TracksFolder = tracksFolder,
            ProgressFile = progressFile,
        };
        _countdownSeconds = options.CountdownSeconds;

        Ticks = new ManualTickSource();
        Controller = new GameController(Ticks, options);

        Controller.StateChanged += (_, e) =>
        {
            StateChanges.Add(e);
            Log.Add($"State {e.Previous}>{e.Current}");
        };
        Controller.FrameReady += (_, e) =>
        {
            Frames.Add(e.Snapshot);
            Log.Add("Frame");
        };
        Controller.LapCompleted += (_, e) =>
        {
            Laps.Add(e);
            Log.Add($"Lap {e.LapNumber}");
        };
        Controller.WallHit += (_, e) =>
        {
            WallHits.Add(e);
            Log.Add("WallHit");
        };
        Controller.ErrorOccurred += (_, e) =>
        {
            Errors.Add(e);
            Log.Add(e.Severity.ToString());
        };
    }

    public ManualTickSource Ticks { get; }

    public GameController Controller { get; }

    /// <summary>Every event, in order: "State A>B", "Frame", "Lap n", "WallHit", or an error severity.</summary>
    public List<string> Log { get; } = new List<string>();

    public List<GameStateChangedEventArgs> StateChanges { get; } = new List<GameStateChangedEventArgs>();

    public List<RaceSnapshot> Frames { get; } = new List<RaceSnapshot>();

    public List<LapCompletedEventArgs> Laps { get; } = new List<LapCompletedEventArgs>();

    public List<WallHitEventArgs> WallHits { get; } = new List<WallHitEventArgs>();

    public List<ControllerErrorEventArgs> Errors { get; } = new List<ControllerErrorEventArgs>();

    public RaceSnapshot LastFrame
    {
        get { return Frames[Frames.Count - 1]; }
    }

    /// <summary>Lets time pass as ticks of exactly one step each. Nothing happens while the source is stopped.</summary>
    public void RunSteps(int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            Ticks.Fire(Step);
        }
    }

    public void RunSeconds(double seconds)
    {
        RunSteps((int)Math.Round(seconds * StepsPerSecond));
    }

    /// <summary>Starts a level and sits through the countdown: the game is Racing with the clock at zero.</summary>
    public void StartRace(int levelNumber = 1)
    {
        Controller.StartLevel(levelNumber);
        RunSeconds(_countdownSeconds);
    }

    /// <summary>
    /// Stands in for the race rules: reports the given number of laps as completed. A lap takes
    /// time, so the race must have run at least one step first.
    /// </summary>
    public void CompleteLaps(int laps)
    {
        for (int i = 0; i < laps; i++)
        {
            Controller.ReportLapCompleted();
        }
    }

    /// <summary>Takes a fresh controller from the main menu into the given state on level 1.</summary>
    public void Reach(GameState state)
    {
        switch (state)
        {
            case GameState.MainMenu:
                break;
            case GameState.Controls:
                Controller.ShowControls();
                break;
            case GameState.Countdown:
                Controller.StartLevel(1);
                break;
            case GameState.Racing:
                StartRace();
                break;
            case GameState.Paused:
                StartRace();
                Controller.Pause();
                break;
            case GameState.Crashed:
                StartRace();
                Controller.ReportWallHit(restartRequired: true);
                break;
            case GameState.Finished:
                StartRace();
                RunSteps(1);
                CompleteLaps(TestTracks.Laps);
                break;
            case GameState.Failed:
                StartRace();
                RunSeconds(TestTracks.TimeLimitSeconds);
                RunSteps(1);
                break;
        }

        if (Controller.State != state)
        {
            throw new InvalidOperationException($"Wanted {state} but the controller is in {Controller.State}.");
        }
    }
}
