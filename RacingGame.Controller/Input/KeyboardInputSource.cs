namespace RacingGame.Controller.Input;

/// <summary>
/// Remembers which bound keys are held and turns that into a <see cref="ControlInput"/>.
/// </summary>
/// <remarks>
/// Key events only change <em>held</em> state here. The game loop reads that state every
/// step, which is what makes "the longer you hold W, the faster you go" work and why
/// operating-system key auto-repeat has no effect.
/// All members are safe to call from any thread.
/// </remarks>
public sealed class KeyboardInputSource : IInputSource
{
    private readonly object _gate = new();
    private readonly HashSet<InputKey> _heldKeys = new();

    /// <param name="bindings">Key map to use. Defaults to <see cref="InputBindings.Wasd"/>.</param>
    public KeyboardInputSource(InputBindings? bindings = null)
    {
        Bindings = bindings ?? InputBindings.Wasd;
    }

    /// <summary>The key map this source reads through.</summary>
    public InputBindings Bindings { get; }

    /// <summary>
    /// Records that a key went down.
    /// </summary>
    /// <returns>
    /// True only for a fresh press of a bound key. Auto-repeat of a key that is already
    /// held returns false, so callers can use the result to fire one-shot actions such
    /// as <see cref="InputAction.Pause"/> exactly once per press.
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

    /// <summary>Records that a key went up.</summary>
    /// <returns>True if the key was being held.</returns>
    public bool KeyUp(InputKey key)
    {
        lock (_gate)
        {
            return _heldKeys.Remove(key);
        }
    }

    /// <summary>
    /// Forgets every held key. The view calls this when its window loses focus,
    /// because the matching key-up events never arrive in that case.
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

        // Left and right together cancel out, the same as letting go of both.
        float steer = (right ? 1f : 0f) - (left ? 1f : 0f);
        return new ControlInput(accelerate ? 1f : 0f, brake ? 1f : 0f, steer);
    }
}
