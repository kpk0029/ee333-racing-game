using RacingGame.Controller.Input;

namespace RacingGame.Controller;

/// <summary>
/// What the view codes against. The view calls these and redraws on events; it never
/// touches the model directly.
/// </summary>
/// <remarks>
/// <para>Calls that aren't valid in the current state are ignored (no change, no event).</para>
/// <list type="table">
/// <item><term><see cref="ShowControls"/></term><description>From MainMenu.</description></item>
/// <item><term><see cref="StartLevel"/></term><description>When no race is under way: MainMenu, Crashed, Finished, Failed.</description></item>
/// <item><term><see cref="Pause"/></term><description>While Racing.</description></item>
/// <item><term><see cref="Resume"/></term><description>While Paused.</description></item>
/// <item><term><see cref="RestartLevel"/></term><description>Whenever a level is loaded: Countdown, Racing, Paused, Crashed, Finished, Failed.</description></item>
/// <item><term><see cref="ReturnToMenu"/></term><description>From any state.</description></item>
/// </list>
/// <para>
/// Single-threaded: call everything from the tick source's thread (the UI thread in
/// WinForms, so no Invoke needed).
/// </para>
/// <para>
/// The game pauses while an event handler runs, so it's safe to show a message box.
/// </para>
/// <para>
/// Dispose when the window closes. After that all calls are ignored. The tick source is
/// not disposed since the controller doesn't own it.
/// </para>
/// </remarks>
public interface IGameController : IDisposable
{
    /// <summary>The current state. Starts as <see cref="GameState.MainMenu"/>.</summary>
    GameState State { get; }

    /// <summary>
    /// All levels in order (name, locked, best time, available). Re-read on MainMenu or
    /// Finished since finishing a level changes it.
    /// </summary>
    IReadOnlyList<LevelInfo> Levels { get; }

    // ----- Menu and race flow -----

    /// <summary>Opens the controls screen. <see cref="ReturnToMenu"/> goes back.</summary>
    void ShowControls();

    /// <summary>
    /// Loads a level and starts the countdown. Locked or unavailable levels are refused
    /// through <see cref="ErrorOccurred"/>. Track/progress file warnings show up on first start.
    /// </summary>
    /// <param name="levelNumber">A <see cref="LevelInfo.Number"/> from <see cref="Levels"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no level with that number.</exception>
    void StartLevel(int levelNumber);

    /// <summary>Freezes the race and its clock.</summary>
    void Pause();

    /// <summary>Resumes after <see cref="Pause"/>.</summary>
    void Resume();

    /// <summary>Restarts the loaded level with the clock and laps reset.</summary>
    void RestartLevel();

    /// <summary>Unloads the level and goes back to the menu.</summary>
    void ReturnToMenu();

    // ----- Input: call these from the form's KeyDown, KeyUp and Deactivate -----

    /// <summary>Key down. Escape toggles pause / leaves the controls screen.</summary>
    void KeyDown(InputKey key);

    /// <summary>Key up.</summary>
    void KeyUp(InputKey key);

    /// <summary>Releases all keys. Call on window Deactivate so keys don't stick.</summary>
    void ReleaseAllKeys();

    // ----- Controller to view -----

    /// <summary>Raised when <see cref="State"/> changes.</summary>
    event EventHandler<GameStateChangedEventArgs>? StateChanged;

    /// <summary>New <see cref="RaceSnapshot"/> on level start/restart and every tick while running.</summary>
    event EventHandler<RaceFrameEventArgs>? FrameReady;

    /// <summary>Raised on every lap, including the last.</summary>
    event EventHandler<LapCompletedEventArgs>? LapCompleted;

    /// <summary>
    /// Raised on any wall hit. If <see cref="WallHitEventArgs.RestartRequired"/> is true the
    /// state is now Crashed. Show the crash screen off StateChanged, not this.
    /// </summary>
    event EventHandler<WallHitEventArgs>? WallHit;

    /// <summary>
    /// Errors and warnings for the player (locked level, bad track file, save failed).
    /// Check <see cref="ControllerErrorEventArgs.Severity"/>. The view decides how to show it.
    /// </summary>
    event EventHandler<ControllerErrorEventArgs>? ErrorOccurred;
}
