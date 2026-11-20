using RacingGame.Controller;

namespace RacingGame.Tests;

public class GameStateMachineTests
{
    // The whole table, written out a second time on purpose: if a move is added to or
    // dropped from GameStateMachine without the same change here, a test fails.
    private static readonly (GameState From, GameTrigger Trigger, GameState To)[] Allowed =
    {
        (GameState.MainMenu, GameTrigger.ShowControls, GameState.Controls),
        (GameState.MainMenu, GameTrigger.StartLevel, GameState.Countdown),

        (GameState.Controls, GameTrigger.ReturnToMenu, GameState.MainMenu),

        (GameState.Countdown, GameTrigger.CountdownFinished, GameState.Racing),
        (GameState.Countdown, GameTrigger.RestartLevel, GameState.Countdown),
        (GameState.Countdown, GameTrigger.ReturnToMenu, GameState.MainMenu),

        (GameState.Racing, GameTrigger.Pause, GameState.Paused),
        (GameState.Racing, GameTrigger.Crash, GameState.Crashed),
        (GameState.Racing, GameTrigger.FinishRace, GameState.Finished),
        (GameState.Racing, GameTrigger.TimeExpired, GameState.Failed),
        (GameState.Racing, GameTrigger.RestartLevel, GameState.Countdown),
        (GameState.Racing, GameTrigger.ReturnToMenu, GameState.MainMenu),

        (GameState.Paused, GameTrigger.Resume, GameState.Racing),
        (GameState.Paused, GameTrigger.RestartLevel, GameState.Countdown),
        (GameState.Paused, GameTrigger.ReturnToMenu, GameState.MainMenu),

        (GameState.Crashed, GameTrigger.RestartLevel, GameState.Countdown),
        (GameState.Crashed, GameTrigger.StartLevel, GameState.Countdown),
        (GameState.Crashed, GameTrigger.ReturnToMenu, GameState.MainMenu),

        (GameState.Finished, GameTrigger.RestartLevel, GameState.Countdown),
        (GameState.Finished, GameTrigger.StartLevel, GameState.Countdown),
        (GameState.Finished, GameTrigger.ReturnToMenu, GameState.MainMenu),

        (GameState.Failed, GameTrigger.RestartLevel, GameState.Countdown),
        (GameState.Failed, GameTrigger.StartLevel, GameState.Countdown),
        (GameState.Failed, GameTrigger.ReturnToMenu, GameState.MainMenu),
    };

    public static TheoryData<GameState, GameTrigger, GameState> AllowedMoves()
    {
        var data = new TheoryData<GameState, GameTrigger, GameState>();
        foreach ((GameState from, GameTrigger trigger, GameState to) in Allowed)
        {
            data.Add(from, trigger, to);
        }

        return data;
    }

    [Fact]
    public void NewMachine_StartsInTheMainMenu()
    {
        Assert.Equal(GameState.MainMenu, new GameStateMachine().State);
    }

    [Theory]
    [MemberData(nameof(AllowedMoves))]
    public void TryFire_AllowedMove_ChangesTheState(GameState from, GameTrigger trigger, GameState to)
    {
        var machine = new GameStateMachine(from);

        Assert.True(machine.CanFire(trigger));
        Assert.True(machine.TryFire(trigger));
        Assert.Equal(to, machine.State);
    }

    [Theory]
    [MemberData(nameof(AllowedMoves))]
    public void Next_AllowedMove_NamesTheTarget(GameState from, GameTrigger trigger, GameState to)
    {
        Assert.Equal(to, GameStateMachine.Next(from, trigger));
    }

    [Fact]
    public void EveryOtherMove_IsRefusedAndLeavesTheStateAlone()
    {
        var allowed = new HashSet<(GameState, GameTrigger)>();
        foreach ((GameState from, GameTrigger trigger, GameState _) in Allowed)
        {
            allowed.Add((from, trigger));
        }

        int refused = 0;
        foreach (GameState from in Enum.GetValues<GameState>())
        {
            foreach (GameTrigger trigger in Enum.GetValues<GameTrigger>())
            {
                if (allowed.Contains((from, trigger)))
                {
                    continue;
                }

                var machine = new GameStateMachine(from);

                Assert.False(machine.CanFire(trigger), $"{trigger} should not be allowed in {from}.");
                Assert.False(machine.TryFire(trigger));
                Assert.Equal(from, machine.State);
                Assert.Null(GameStateMachine.Next(from, trigger));
                refused++;
            }
        }

        // 8 states x 10 triggers = 80 pairs, 24 of them allowed.
        Assert.Equal(24, allowed.Count);
        Assert.Equal(56, refused);
    }

    [Fact]
    public void RaceClockStates_AreLeftOnlyByTheMovesInTheTable()
    {
        // The three ways a race ends, plus pause, all start from Racing and nowhere else.
        foreach (GameTrigger trigger in new[]
                 {
                     GameTrigger.Pause, GameTrigger.Crash, GameTrigger.FinishRace, GameTrigger.TimeExpired,
                 })
        {
            foreach (GameState from in Enum.GetValues<GameState>())
            {
                Assert.Equal(from == GameState.Racing, GameStateMachine.Next(from, trigger) is not null);
            }
        }
    }

    [Fact]
    public void NoState_IsADeadEnd()
    {
        foreach (GameState from in Enum.GetValues<GameState>())
        {
            if (from != GameState.MainMenu)
            {
                Assert.Equal(GameState.MainMenu, GameStateMachine.Next(from, GameTrigger.ReturnToMenu));
            }
        }
    }

    [Fact]
    public void WholeRace_WalksThroughTheExpectedStates()
    {
        var machine = new GameStateMachine();
        var visited = new List<GameState> { machine.State };

        foreach (GameTrigger trigger in new[]
                 {
                     GameTrigger.StartLevel, GameTrigger.CountdownFinished, GameTrigger.Pause,
                     GameTrigger.Resume, GameTrigger.FinishRace, GameTrigger.ReturnToMenu,
                 })
        {
            Assert.True(machine.TryFire(trigger));
            visited.Add(machine.State);
        }

        Assert.Equal(
            new[]
            {
                GameState.MainMenu, GameState.Countdown, GameState.Racing, GameState.Paused,
                GameState.Racing, GameState.Finished, GameState.MainMenu,
            },
            visited);
    }

    [Fact]
    public void Constructor_UnknownState_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameStateMachine((GameState)99));
    }
}
