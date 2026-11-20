namespace RacingGame.Controller.Input;

/// <summary>
/// Anything that can say what the driver is asking for right now:
/// the keyboard today, a serial joystick later.
/// </summary>
public interface IInputSource
{
    /// <summary>
    /// Returns the latest input. The game loop calls this once per fixed step,
    /// so it must be cheap and must never block.
    /// </summary>
    ControlInput Poll();
}
