namespace RacingGame.Controller;

/// <summary>
/// The screens and phases the game can be in.
/// <see cref="GameController"/> owns the current value; the view switches what it shows
/// when <see cref="IGameController.StateChanged"/> is raised.
/// </summary>
public enum GameState
{
    /// <summary>The level list. No level is loaded.</summary>
    MainMenu,

    /// <summary>The key-map screen, reached from the main menu.</summary>
    Controls,

    /// <summary>A level is loaded and the 3-2-1 is counting. The race clock has not started.</summary>
    Countdown,

    /// <summary>The car is driving. This is the only state in which the race clock runs.</summary>
    Racing,

    /// <summary>The race is frozen: the clock and the car both stand still.</summary>
    Paused,

    /// <summary>The car hit a wall on a level whose crash rule ends the attempt.</summary>
    Crashed,

    /// <summary>Every lap was completed inside the time limit.</summary>
    Finished,

    /// <summary>The time limit passed before the last lap was completed.</summary>
    Failed,
}
