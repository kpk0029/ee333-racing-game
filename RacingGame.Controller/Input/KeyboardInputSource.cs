namespace RacingGame.Controller.Input;

/// <summary>
/// Tracks held keys and converts them to a <see cref="ControlInput"/>.
/// </summary>
/// <remarks>
/// Key events only update held state; the loop polls it each step, so OS auto-repeat
/// doesn't matter. Thread-safe.
/// </remarks>
public sealed class KeyboardInputSource : IInputSource
{
    private readonly object _gate = new object();
    private readonly HashSet<InputKey> _heldKeys = new HashSet<InputKey>();

    /// <param name="bindings">Key map to use. Defaults to <see cref="InputBindings.Wasd"/>.</param>
    public KeyboardInputSource(InputBindings? bindings = null)
    {
        if (bindings is null)
        {
            Bindings = InputBindings.Wasd;
        }
        else
        {
            Bindings = bindings;
        }
    }

    /// <summary>Key bindings in use.</summary>
    public InputBindings Bindings { get; }

    /// <summary>
    /// Key down.
    /// </summary>
    /// <returns>
    /// True only for a new press of a bound key (false on auto-repeat), so one-shot
    /// actions like <see cref="InputAction.Pause"/> fire once.
    /// </returns>
    public bool KeyDown(InputKey key)
    {
        if (!Bindings.IsBound(key))
        {
            return false;
        }

        lock (_gate)
        {
            return _heldKeys.Add(key);
        }
    }

    /// <summary>Key up.</summary>
    /// <returns>True if the key was held.</returns>
    public bool KeyUp(InputKey key)
    {
        lock (_gate)
        {
            return _heldKeys.Remove(key);
        }
    }

    /// <summary>
    /// Releases all keys. Call on focus loss since key-ups won't arrive.
    /// </summary>
    public void ReleaseAll()
    {
        lock (_gate)
        {
            _heldKeys.Clear();
        }
    }

    /// <summary>True while <paramref name="key"/> is held.</summary>
    public bool IsHeld(InputKey key)
    {
        lock (_gate)
        {
            return _heldKeys.Contains(key);
        }
    }

    /// <inheritdoc />
    public ControlInput Poll()
    {
        bool accelerate = false;
        bool brake = false;
        bool left = false;
        bool right = false;

        lock (_gate)
        {
            foreach (InputKey key in _heldKeys)
            {
                if (!Bindings.TryGetAction(key, out InputAction action))
                {
                    continue;
                }

                switch (action)
                {
                    case InputAction.Accelerate:
                        accelerate = true;
                        break;
                    case InputAction.Brake:
                        brake = true;
                        break;
                    case InputAction.SteerLeft:
                        left = true;
                        break;
                    case InputAction.SteerRight:
                        right = true;
                        break;
                }
            }
        }

        // Left + right cancel out.
        float steer = AmountFor(right) - AmountFor(left);
        return new ControlInput(AmountFor(accelerate), AmountFor(brake), steer);
    }

    /// <summary>1 while the key is held, otherwise 0.</summary>
    private static float AmountFor(bool held)
    {
        if (held)
        {
            return 1f;
        }
        else
        {
            return 0f;
        }
    }
}
