namespace RacingGame.Controller.Input;

/// <summary>
/// An immutable key-to-action map.
/// Separate from <see cref="KeyboardInputSource"/> so rebinding is just data.
/// </summary>
public sealed class InputBindings
{
    private readonly Dictionary<InputKey, InputAction> _actionByKey = new Dictionary<InputKey, InputAction>();

    /// <summary>Creates a map from (key, action) pairs.</summary>
    /// <exception cref="ArgumentException">
    /// A key is <see cref="InputKey.None"/>, is not a defined <see cref="InputKey"/>,
    /// or appears more than once.
    /// </exception>
    public InputBindings(params (InputKey Key, InputAction Action)[] bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);

        foreach ((InputKey key, InputAction action) in bindings)
        {
            if (key == InputKey.None || !Enum.IsDefined(key))
            {
                throw new ArgumentException($"'{key}' is not a key that can be bound.", nameof(bindings));
            }

            if (!Enum.IsDefined(action))
            {
                throw new ArgumentException($"'{action}' is not a known action.", nameof(bindings));
            }

            if (!_actionByKey.TryAdd(key, action))
            {
                throw new ArgumentException($"Key '{key}' is bound more than once.", nameof(bindings));
            }
        }
    }

    /// <summary>W/S throttle/brake, A/D steer, Esc pause, Enter/Space confirm.</summary>
    public static InputBindings Wasd { get; } = new InputBindings(
        (InputKey.W, InputAction.Accelerate),
        (InputKey.S, InputAction.Brake),
        (InputKey.A, InputAction.SteerLeft),
        (InputKey.D, InputAction.SteerRight),
        (InputKey.Escape, InputAction.Pause),
        (InputKey.Enter, InputAction.Confirm),
        (InputKey.Space, InputAction.Confirm));

    /// <summary>Arrow keys, driving only (e.g. player 2).</summary>
    public static InputBindings Arrows { get; } = new InputBindings(
        (InputKey.Up, InputAction.Accelerate),
        (InputKey.Down, InputAction.Brake),
        (InputKey.Left, InputAction.SteerLeft),
        (InputKey.Right, InputAction.SteerRight));

    /// <summary>Number of bound keys.</summary>
    public int Count
    {
        get { return _actionByKey.Count; }
    }

    /// <summary>True if <paramref name="key"/> has an action in this map.</summary>
    public bool IsBound(InputKey key)
    {
        return _actionByKey.ContainsKey(key);
    }

    /// <summary>Looks up the action for a key. Returns false for unbound keys.</summary>
    public bool TryGetAction(InputKey key, out InputAction action)
    {
        return _actionByKey.TryGetValue(key, out action);
    }
}
