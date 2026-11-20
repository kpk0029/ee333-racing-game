namespace RacingGame.Controller;

/// <summary>
/// Holds the current <see cref="GameState"/> and the table of moves that are allowed.
/// It knows nothing about cars, clocks or keys, which keeps the rules for "what can
/// follow what" in one place that is easy to read and to test.
/// </summary>
public sealed class GameStateMachine
{
    private static readonly Dictionary<(GameState From, GameTrigger Trigger), GameState> Transitions = new()
    {
        [(GameState.MainMenu, GameTrigger.ShowControls)] = GameState.Controls,
        [(GameState.MainMenu, GameTrigger.StartLevel)] = GameState.Countdown,

        [(GameState.Controls, GameTrigger.ReturnToMenu)] = GameState.MainMenu,

        [(GameState.Countdown, GameTrigger.CountdownFinished)] = GameState.Racing,
        [(GameState.Countdown, GameTrigger.RestartLevel)] = GameState.Countdown,
        [(GameState.Countdown, GameTrigger.ReturnToMenu)] = GameState.MainMenu,

        [(GameState.Racing, GameTrigger.Pause)] = GameState.Paused,
        [(GameState.Racing, GameTrigger.Crash)] = GameState.Crashed,
        [(GameState.Racing, GameTrigger.FinishRace)] = GameState.Finished,
        [(GameState.Racing, GameTrigger.TimeExpired)] = GameState.Failed,
        [(GameState.Racing, GameTrigger.RestartLevel)] = GameState.Countdown,
        [(GameState.Racing, GameTrigger.ReturnToMenu)] = GameState.MainMenu,

        [(GameState.Paused, GameTrigger.Resume)] = GameState.Racing,
        [(GameState.Paused, GameTrigger.RestartLevel)] = GameState.Countdown,
        [(GameState.Paused, GameTrigger.ReturnToMenu)] = GameState.MainMenu,

        [(GameState.Crashed, GameTrigger.RestartLevel)] = GameState.Countdown,
        [(GameState.Crashed, GameTrigger.StartLevel)] = GameState.Countdown,
        [(GameState.Crashed, GameTrigger.ReturnToMenu)] = GameState.MainMenu,

        [(GameState.Finished, GameTrigger.RestartLevel)] = GameState.Countdown,
        [(GameState.Finished, GameTrigger.StartLevel)] = GameState.Countdown,
        [(GameState.Finished, GameTrigger.ReturnToMenu)] = GameState.MainMenu,

        [(GameState.Failed, GameTrigger.RestartLevel)] = GameState.Countdown,
        [(GameState.Failed, GameTrigger.StartLevel)] = GameState.Countdown,
        [(GameState.Failed, GameTrigger.ReturnToMenu)] = GameState.MainMenu,
    };

    /// <param name="initialState">Where to begin. The game itself always begins in the main menu.</param>
    public GameStateMachine(GameState initialState = GameState.MainMenu)
    {
        if (!Enum.IsDefined(initialState))
        {
            throw new ArgumentOutOfRangeException(nameof(initialState), initialState, "Not a known game state.");
        }

        State = initialState;
    }

    /// <summary>The current state.</summary>
    public GameState State { get; private set; }

    /// <summary>
    /// The state <paramref name="trigger"/> leads to from <paramref name="from"/>,
    /// or null when that move is not allowed.
    /// </summary>
    public static GameState? Next(GameState from, GameTrigger trigger) =>
        Transitions.TryGetValue((from, trigger), out GameState next) ? next : null;

    /// <summary>True when <paramref name="trigger"/> is allowed in the current state.</summary>
    public bool CanFire(GameTrigger trigger) => Transitions.ContainsKey((State, trigger));

    /// <summary>
    /// Makes the move if the current state allows it.
    /// </summary>
    /// <returns>True if the move was made. False, with the state untouched, if it is not allowed here.</returns>
    public bool TryFire(GameTrigger trigger)
    {
        if (!Transitions.TryGetValue((State, trigger), out GameState next))
        {
            return false;
        }

        State = next;
        return true;
    }
}
