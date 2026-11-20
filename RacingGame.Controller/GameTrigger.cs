namespace RacingGame.Controller;

/// <summary>
/// Everything that can move the game from one <see cref="GameState"/> to another.
/// Used by <see cref="GameStateMachine"/>; the view never needs it.
/// </summary>
public enum GameTrigger
{
    /// <summary>The player opened the controls screen.</summary>
    ShowControls,

    /// <summary>The player picked a level.</summary>
    StartLevel,

    /// <summary>The 3-2-1 reached zero.</summary>
    CountdownFinished,

    Pause,
    Resume,

    /// <summary>The player asked to run the loaded level again from the start line.</summary>
    RestartLevel,

    /// <summary>The player went back to the level list.</summary>
    ReturnToMenu,

    /// <summary>The car hit a wall and the level's crash rule ends the attempt.</summary>
    Crash,

    /// <summary>The last lap was completed.</summary>
    FinishRace,

    /// <summary>The level's time limit passed.</summary>
    TimeExpired,
}
