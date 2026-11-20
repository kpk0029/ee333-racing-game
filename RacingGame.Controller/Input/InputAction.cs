namespace RacingGame.Controller.Input;

/// <summary>
/// What a key means to the game, independent of which physical key it is.
/// </summary>
/// <remarks>
/// The first four are <em>held</em> actions: they apply for as long as the key is down.
/// <see cref="Pause"/> and <see cref="Confirm"/> are <em>pressed</em> actions: they fire once
/// per fresh key press (see <see cref="KeyboardInputSource.KeyDown"/>).
/// </remarks>
public enum InputAction
{
    /// <summary>Throttle. Speed builds up while the key is held.</summary>
    Accelerate,

    /// <summary>Brake to a stop, then reverse while still held.</summary>
    Brake,

    SteerLeft,
    SteerRight,

    /// <summary>Pauses a race. In menus the controller treats it as "back".</summary>
    Pause,

    /// <summary>Accepts the highlighted menu item.</summary>
    Confirm,
}
