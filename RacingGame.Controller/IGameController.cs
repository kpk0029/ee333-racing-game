using RacingGame.Controller.Input;

namespace RacingGame.Controller;

/// <summary>
/// The contract the view codes against. The view calls these methods and redraws when the
/// events fire; it never touches the model or the race rules directly.
/// </summary>
/// <remarks>
/// <para>
/// A call that makes no sense in the current state is ignored: nothing changes and no event
/// is raised, so a double-click or a stray key press cannot break the game. What is allowed when:
/// </para>
/// <list type="table">
/// <item><term><see cref="ShowControls"/></term><description>From MainMenu.</description></item>
/// <item><term><see cref="StartLevel"/></term><description>When no race is under way: MainMenu, Crashed, Finished, Failed.</description></item>
/// <item><term><see cref="Pause"/></term><description>While Racing.</description></item>
/// <item><term><see cref="Resume"/></term><description>While Paused.</description></item>
/// <item><term><see cref="RestartLevel"/></term><description>Whenever a level is loaded: Countdown, Racing, Paused, Crashed, Finished, Failed.</description></item>
/// <item><term><see cref="ReturnToMenu"/></term><description>From any state.</description></item>
/// </list>
/// <para>
/// Call every member from one thread, the one the tick source ticks on. For the WinForms
/// view that is the UI thread, so the events arrive there too and no Invoke is needed.
/// </para>
/// <para>
/// The game stands still while one of the events below is being handled: a tick that arrives
/// before the handler has returned is not simulated, and the first tick after it counts for
/// one step at most. So a handler may show a message box, and neither the countdown nor the
/// race clock runs on behind it.
/// </para>
/// <para>
/// Dispose the controller when the game window closes. That stops the clock if a race is on
/// and stops the controller listening to the tick source. A disposed controller ignores
/// every call and raises no more events. The tick source belongs to whoever made it and is
/// not disposed.
/// </para>
/// </remarks>
public interface IGameController : IDisposable
{
    /// <summary>The current state. Starts as <see cref="GameState.MainMenu"/>.</summary>
    GameState State { get; }

    /// <summary>
    /// Every level in order, with its name, lock, best time and whether its track file could
    /// be used. Locks and best times come from the progress file, so they carry over from the
    /// last time the game was played. Read the list again when the state becomes
    /// <see cref="GameState.MainMenu"/> or <see cref="GameState.Finished"/>, because finishing
    /// a level changes it.
    /// </summary>
    IReadOnlyList<LevelInfo> Levels { get; }

    // ----- Menu and race flow -----

    /// <summary>Opens the controls screen. <see cref="ReturnToMenu"/> goes back.</summary>
    void ShowControls();

    /// <summary>
    /// Loads a level and starts its countdown (or the race itself when the countdown is
    /// turned off). A locked level is refused with a warning through <see cref="ErrorOccurred"/>,
    /// and a level whose track file could not be used is refused with an error that says why.
    /// Warnings about a track file, such as a background image that was not found, are
    /// raised the first time its level starts. If the progress file could not be used or could
    /// not be read when the game opened, a warning saying so is raised the first time any level
    /// is asked for.
    /// </summary>
    /// <param name="levelNumber">A <see cref="LevelInfo.Number"/> from <see cref="Levels"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no level with that number.</exception>
    void StartLevel(int levelNumber);

    /// <summary>Freezes the race and its clock.</summary>
    void Pause();

    /// <summary>Carries on from where <see cref="Pause"/> stopped.</summary>
    void Resume();

    /// <summary>Starts the loaded level again from the start line, with the clock and laps reset.</summary>
    void RestartLevel();

    /// <summary>Drops the loaded level, if any, and goes back to the level list.</summary>
    void ReturnToMenu();

    // ----- Input: call these from the form's KeyDown, KeyUp and Deactivate -----

    /// <summary>
    /// Reports that a key went down. Driving keys are remembered as held. Escape pauses a
    /// race, resumes a paused one and leaves the controls screen. Key auto-repeat is harmless.
    /// </summary>
    void KeyDown(InputKey key);

    /// <summary>Reports that a key went up.</summary>
    void KeyUp(InputKey key);

    /// <summary>
    /// Forgets every held key. Call it when the window loses focus, because the key-up
    /// events never arrive in that case and the throttle would stick.
    /// </summary>
    void ReleaseAllKeys();

    // ----- Controller to view -----

    /// <summary>Raised whenever <see cref="State"/> takes a new value.</summary>
    event EventHandler<GameStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// Raised with a fresh <see cref="RaceSnapshot"/> once when a level starts or restarts,
    /// then once per tick while it runs. Not raised while paused or in the menus.
    /// </summary>
    event EventHandler<RaceFrameEventArgs>? FrameReady;

    /// <summary>Raised each time a lap is completed, the final one included.</summary>
    event EventHandler<LapCompletedEventArgs>? LapCompleted;

    /// <summary>
    /// Raised every time the car hits a wall, whether or not that ends the attempt.
    /// <see cref="WallHitEventArgs.RestartRequired"/> says which: when it is true the state has
    /// become <see cref="GameState.Crashed"/>; when it is false the car was only stopped and the
    /// race carries on. Show a crash screen on the state change, not on this event.
    /// </summary>
    event EventHandler<WallHitEventArgs>? WallHit;

    /// <summary>
    /// Raised for anything the player should be told about: a level that is locked or
    /// unavailable, a warning about a track file, progress that could not be read or saved.
    /// Despite the name it carries warnings as well as errors, and
    /// <see cref="ControllerErrorEventArgs.Severity"/> says which. The view decides how to show
    /// it; the controller never opens a message box.
    /// </summary>
    event EventHandler<ControllerErrorEventArgs>? ErrorOccurred;
}
