namespace RacingGame.Controller;

/// <summary>
/// Current <see cref="GameState"/> plus the table of allowed transitions. No game logic.
/// </summary>
public sealed class GameStateMachine
{
    private static readonly Dictionary<(GameState From, GameTrigger Trigger), GameState> Transitions =
        new Dictionary<(GameState From, GameTrigger Trigger), GameState>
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

    /// <param name="initialState">Starting state (the game uses MainMenu).</param>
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
    /// Target state for <paramref name="trigger"/> from <paramref name="from"/>, or null if not allowed.
    /// </summary>
    public static GameState? Next(GameState from, GameTrigger trigger)
    {
        if (Transitions.TryGetValue((from, trigger), out GameState next))
        {
            return next;
        }
        else
        {
            return null;
        }
    }

    /// <summary>True if <paramref name="trigger"/> is allowed now.</summary>
    public bool CanFire(GameTrigger trigger)
    {
        return Transitions.ContainsKey((State, trigger));
    }

    /// <summary>
    /// Fires the trigger if allowed.
    /// </summary>
    /// <returns>True if the state changed.</returns>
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
