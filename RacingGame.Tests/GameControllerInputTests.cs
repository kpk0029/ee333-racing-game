using RacingGame.Controller;
using RacingGame.Controller.Input;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests;

/// <summary>Keys going in through the facade: driving input and the Escape key.</summary>
public class GameControllerInputTests
{
    [Fact]
    public void KeyDown_ThrottleWhileRacing_ShowsInTheNextFrame()
    {
        var rig = new ControllerRig();
        rig.StartRace();

        rig.Controller.KeyDown(InputKey.W);
        rig.RunSteps(1);

        Assert.Equal(1f, rig.LastFrame.Input.Throttle);
        Assert.Equal(0f, rig.LastFrame.Input.Brake);
    }

    [Fact]
    public void KeyUp_ReleasesTheKey()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Controller.KeyDown(InputKey.S);
        rig.RunSteps(1);
        Assert.Equal(1f, rig.LastFrame.Input.Brake);

        rig.Controller.KeyUp(InputKey.S);
        rig.RunSteps(1);

        Assert.Equal(0f, rig.LastFrame.Input.Brake);
    }

    [Fact]
    public void KeyDown_AutoRepeat_ChangesNothingExtra()
    {
        var rig = new ControllerRig();
        rig.StartRace();

        rig.Controller.KeyDown(InputKey.W);
        rig.Controller.KeyDown(InputKey.W);
        rig.Controller.KeyDown(InputKey.W);
        rig.Controller.KeyUp(InputKey.W);
        rig.RunSteps(1);

        Assert.True(rig.LastFrame.Input.IsNeutral);
    }

    [Fact]
    public void Steering_RampsInsteadOfSnapping()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Controller.KeyDown(InputKey.D);

        // Default rate is 5 per second: half lock after 0.1 s, full lock after 0.2 s.
        rig.RunSteps(6);
        Assert.Equal(0.5, rig.LastFrame.Input.Steer, 5);

        rig.RunSteps(6);
        Assert.InRange(rig.LastFrame.Input.Steer, 0.999f, 1f);
    }

    [Fact]
    public void ReleaseAllKeys_DropsThrottleAtOnceAndLetsTheWheelRunBack()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Controller.KeyDown(InputKey.W);
        rig.Controller.KeyDown(InputKey.A);
        rig.RunSteps(12);

        rig.Controller.ReleaseAllKeys();
        rig.RunSteps(1);

        Assert.Equal(0f, rig.LastFrame.Input.Throttle);
        Assert.InRange(rig.LastFrame.Input.Steer, -1f, -0.5f);

        rig.RunSteps(12);
        Assert.True(rig.LastFrame.Input.IsNeutral);
    }

    [Fact]
    public void Countdown_InputStaysNeutral()
    {
        var rig = new ControllerRig();
        rig.Controller.StartLevel(1);
        rig.Controller.KeyDown(InputKey.W);
        rig.Controller.KeyDown(InputKey.D);

        rig.RunSeconds(1);

        Assert.True(rig.LastFrame.Input.IsNeutral);
    }

    [Fact]
    public void KeyHeldThroughTheCountdown_AppliesFromTheFirstRaceStep()
    {
        var rig = new ControllerRig();
        rig.Controller.StartLevel(1);
        rig.Controller.KeyDown(InputKey.W);
        rig.RunSeconds(3);
        Assert.Equal(GameState.Racing, rig.Controller.State);

        rig.RunSteps(1);

        Assert.Equal(1f, rig.LastFrame.Input.Throttle);
    }

    [Fact]
    public void UnboundKey_IsIgnored()
    {
        var rig = new ControllerRig();
        rig.StartRace();

        rig.Controller.KeyDown(InputKey.Up);
        rig.Controller.KeyDown(InputKey.None);
        rig.RunSteps(1);

        Assert.True(rig.LastFrame.Input.IsNeutral);
    }

    [Fact]
    public void BindingsOption_ArrowKeysDriveAndWasdDoesNot()
    {
        var rig = new ControllerRig(new GameControllerOptions { Bindings = InputBindings.Arrows });
        rig.StartRace();

        rig.Controller.KeyDown(InputKey.W);
        rig.RunSteps(1);
        Assert.True(rig.LastFrame.Input.IsNeutral);

        rig.Controller.KeyDown(InputKey.Up);
        rig.RunSteps(1);
        Assert.Equal(1f, rig.LastFrame.Input.Throttle);
    }

    [Fact]
    public void Restart_CentresTheWheel()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Controller.KeyDown(InputKey.D);
        rig.RunSteps(12);
        rig.Controller.KeyUp(InputKey.D);

        rig.Controller.RestartLevel();
        rig.RunSeconds(3);
        rig.RunSteps(1);

        Assert.Equal(0f, rig.LastFrame.Input.Steer);
    }

    [Fact]
    public void Escape_WhileRacing_Pauses()
    {
        var rig = new ControllerRig();
        rig.StartRace();

        rig.Controller.KeyDown(InputKey.Escape);

        Assert.Equal(GameState.Paused, rig.Controller.State);
    }

    [Fact]
    public void Escape_WhilePaused_Resumes()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Controller.KeyDown(InputKey.Escape);
        rig.Controller.KeyUp(InputKey.Escape);

        rig.Controller.KeyDown(InputKey.Escape);

        Assert.Equal(GameState.Racing, rig.Controller.State);
    }

    [Fact]
    public void Escape_HeldDown_TogglesOnlyOnce()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Log.Clear();

        // The operating system repeats KeyDown while the key is held.
        rig.Controller.KeyDown(InputKey.Escape);
        rig.Controller.KeyDown(InputKey.Escape);
        rig.Controller.KeyDown(InputKey.Escape);

        Assert.Equal(GameState.Paused, rig.Controller.State);
        Assert.Equal(new[] { "State Racing>Paused" }, rig.Log);
    }

    [Fact]
    public void Escape_OnTheControlsScreen_GoesBackToTheMenu()
    {
        var rig = new ControllerRig();
        rig.Controller.ShowControls();

        rig.Controller.KeyDown(InputKey.Escape);

        Assert.Equal(GameState.MainMenu, rig.Controller.State);
    }

    [Theory]
    [InlineData(GameState.MainMenu)]
    [InlineData(GameState.Countdown)]
    [InlineData(GameState.Crashed)]
    [InlineData(GameState.Finished)]
    [InlineData(GameState.Failed)]
    public void Escape_InAnyOtherState_DoesNothing(GameState state)
    {
        var rig = new ControllerRig();
        rig.Reach(state);
        rig.Log.Clear();

        rig.Controller.KeyDown(InputKey.Escape);

        Assert.Equal(state, rig.Controller.State);
        Assert.Empty(rig.Log);
    }

    [Fact]
    public void DrivingKeys_NeverChangeTheState()
    {
        var rig = new ControllerRig();
        rig.StartRace();
        rig.Log.Clear();

        foreach (InputKey key in new[] { InputKey.W, InputKey.A, InputKey.S, InputKey.D, InputKey.Enter, InputKey.Space })
        {
            rig.Controller.KeyDown(key);
            rig.Controller.KeyUp(key);
        }

        Assert.Equal(GameState.Racing, rig.Controller.State);
        Assert.Empty(rig.Log);
    }
}
