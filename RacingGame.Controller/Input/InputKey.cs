namespace RacingGame.Controller.Input;

/// <summary>
/// Platform-neutral key identifiers.
/// The view translates its own key type (for example System.Windows.Forms.Keys)
/// into these, so no UI framework type ever reaches the controller.
/// </summary>
public enum InputKey
{
    /// <summary>No key. Never bound to an action; always ignored.</summary>
    None = 0,

    W,
    A,
    S,
    D,

    Up,
    Down,
    Left,
    Right,

    Escape,
    Enter,
    Space,
}
