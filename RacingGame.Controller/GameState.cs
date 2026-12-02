namespace RacingGame.Controller;

/// <summary>
/// Game screens/phases. The view switches on <see cref="IGameController.StateChanged"/>.
/// </summary>
public enum GameState
{
    /// <summary>The level list. No level is loaded.</summary>
    MainMenu,

    /// <summary>The key-map screen, reached from the main menu.</summary>
    Controls,

    /// <summary>3-2-1 countdown; race clock not running yet.</summary>
    Countdown,

    /// <summary>Driving. Only state where the clock runs.</summary>
    Racing,

    /// <summary>Paused.</summary>
    Paused,

    /// <summary>Hit a wall on a level where that ends the attempt.</summary>
    Crashed,

    /// <summary>All laps done within the time limit.</summary>
    Finished,

    /// <summary>Ran out of time.</summary>
    Failed,
}
