using RacingGame.Controller.Loop;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Loop;

public class GameLoopTests
{
    private const double Step = 1.0 / 60.0;

    [Fact]
    public void Advance_OneStepOfTime_RunsOneStep()
    {
        var loop = new GameLoop(_ => { });

        int steps = loop.Advance(Step);

        Assert.Equal(1, steps);
        Assert.Equal(1L, loop.TotalSteps);
    }

    [Fact]
    public void Advance_SixtyFramesOfOneSixtieth_RunsExactlySixtySteps()
    {
        var loop = new GameLoop(_ => { });

        for (int frame = 0; frame < 60; frame++)
        {
            loop.Advance(Step);
        }

        Assert.Equal(60L, loop.TotalSteps);
        Assert.Equal(1.0, loop.SimulatedSeconds, 9);
    }

    [Fact]
    public void Advance_QuarterSecond_RunsFifteenSteps()
    {
        var loop = new GameLoop(_ => { });

        Assert.Equal(15, loop.Advance(0.25));
    }

    [Fact]
    public void Advance_OneSecondInQuarterSecondChunks_RunsExactlySixtySteps()
    {
        var loop = new GameLoop(_ => { });

        for (int chunk = 0; chunk < 4; chunk++)
        {
            loop.Advance(0.25);
        }

        Assert.Equal(60L, loop.TotalSteps);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(5.0)]
    [InlineData(double.PositiveInfinity)]
    public void Advance_LongStall_IsCappedAtQuarterSecond(double elapsedSeconds)
    {
        var loop = new GameLoop(_ => { });

        int steps = loop.Advance(elapsedSeconds);

        Assert.Equal(15, steps);
    }

    [Fact]
    public void Advance_LessThanOneStep_CarriesTheRemainder()
    {
        var loop = new GameLoop(_ => { });

        Assert.Equal(0, loop.Advance(0.010));
        Assert.Equal(1, loop.Advance(0.010));
        Assert.Equal(0, loop.Advance(0.010));
        Assert.Equal(1, loop.Advance(0.010));
    }

    [Fact]
    public void Advance_UnevenFrames_GiveTheSameStepsAsEvenFrames()
    {
        var loop = new GameLoop(_ => { });

        // 30 pairs of (3/240 s, 5/240 s) add up to exactly one second of jittery frames.
        for (int pair = 0; pair < 30; pair++)
        {
            loop.Advance(3.0 / 240.0);
            loop.Advance(5.0 / 240.0);
        }

        Assert.Equal(60L, loop.TotalSteps);
    }

    [Fact]
    public void Advance_AlwaysPassesTheFixedStepToTheCallback()
    {
        var received = new List<double>();
        var loop = new GameLoop(received.Add);

        loop.Advance(0.013);
        loop.Advance(0.2);
        loop.Advance(0.031);

        Assert.NotEmpty(received);
        foreach (double stepSeconds in received)
        {
            Assert.Equal(Step, stepSeconds);
        }
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    public void Advance_NoUsableTime_RunsNothing(double elapsedSeconds)
    {
        var loop = new GameLoop(_ => { });

        Assert.Equal(0, loop.Advance(elapsedSeconds));
        Assert.Equal(0L, loop.TotalSteps);
    }

    [Fact]
    public void Advance_SameElapsedSequence_GivesSameStepCounts()
    {
        double[] frames = { 0.016, 0.018, 0.015, 0.033, 0.002, 0.250, 0.017, 0.016 };

        List<int> Run()
        {
            var loop = new GameLoop(_ => { });
            var counts = new List<int>();
            foreach (double frame in frames)
            {
                counts.Add(loop.Advance(frame));
            }

            return counts;
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void FrameCompleted_RaisedOncePerAdvanceThatRanAStep()
    {
        var loop = new GameLoop(_ => { });
        int frames = 0;
        loop.FrameCompleted += (_, _) => frames++;

        loop.Advance(0.25);     // 15 steps, one frame
        Assert.Equal(1, frames);

        loop.Advance(0.001);    // no step, no frame
        Assert.Equal(1, frames);

        loop.Advance(Step);     // one step, one more frame
        Assert.Equal(2, frames);
    }

    [Fact]
    public void Reset_DropsRemainderAndStepCount()
    {
        var loop = new GameLoop(_ => { });
        loop.Advance(0.25);
        loop.Advance(0.010);

        loop.Reset();

        Assert.Equal(0L, loop.TotalSteps);
        Assert.Equal(0.0, loop.SimulatedSeconds);
        // The 0.010 s left over before the reset is gone, so this is not yet a full step.
        Assert.Equal(0, loop.Advance(0.010));
    }

    [Fact]
    public void Reset_FromInsideAStep_StopsTheCatchUp()
    {
        GameLoop loop = null!;
        int calls = 0;
        loop = new GameLoop(_ =>
        {
            calls++;
            loop.Reset();
        });

        loop.Advance(0.25);

        Assert.Equal(1, calls);
        Assert.Equal(0L, loop.TotalSteps);
    }

    [Fact]
    public void Attach_TickSource_DrivesTheLoop()
    {
        var loop = new GameLoop(_ => { });
        var ticks = new ManualTickSource();
        loop.Attach(ticks);
        ticks.Start();

        ticks.Fire(Step);
        ticks.Fire(Step);

        Assert.Equal(2L, loop.TotalSteps);
    }

    [Fact]
    public void Detach_StopsListening()
    {
        var loop = new GameLoop(_ => { });
        var ticks = new ManualTickSource();
        loop.Attach(ticks);
        ticks.Start();
        ticks.Fire(Step);

        loop.Detach();
        ticks.Fire(Step);

        Assert.Equal(1L, loop.TotalSteps);
    }

    [Fact]
    public void Attach_SecondSource_ReplacesTheFirst()
    {
        var loop = new GameLoop(_ => { });
        var first = new ManualTickSource();
        var second = new ManualTickSource();
        first.Start();
        second.Start();

        loop.Attach(first);
        loop.Attach(second);
        first.Fire(Step);
        second.Fire(Step);

        Assert.Equal(1L, loop.TotalSteps);
    }

    [Fact]
    public void Constructor_NullStep_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new GameLoop(null!));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Constructor_StepNotPositiveAndFinite_Throws(double stepSeconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameLoop(_ => { }, stepSeconds));
    }

    [Theory]
    [InlineData(0.001)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Constructor_CapShorterThanAStepOrNotFinite_Throws(double maxElapsedSeconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GameLoop(_ => { }, GameLoop.DefaultStepSeconds, maxElapsedSeconds));
    }

    [Fact]
    public void Defaults_AreSixtyStepsPerSecondAndQuarterSecondCap()
    {
        var loop = new GameLoop(_ => { });

        Assert.Equal(1.0 / 60.0, loop.StepSeconds);
        Assert.Equal(0.25, loop.MaxElapsedSeconds);
    }

    // ----- seconds to steps

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(3.0, 180)]
    [InlineData(0.5, 30)]
    [InlineData(1.0 / 60.0, 1)]
    [InlineData(0.01, 1)]   // less than a step still needs a step
    [InlineData(0.02, 2)]   // a step and a bit needs two
    [InlineData(90.0, 5400)]
    [InlineData(4.15, 249)] // the division comes out a hair above 249, which must not make it 250
    public void StepsToCover_RoundsUpToAWholeStep(double seconds, long expected)
    {
        var loop = new GameLoop(_ => { });

        Assert.Equal(expected, loop.StepsToCover(seconds));
    }

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(90.0, 5400)]
    [InlineData(45.25, 2715)]
    [InlineData(1.0 / 60.0, 1)]
    [InlineData(0.01, 0)]   // not a whole step yet
    [InlineData(10.01, 600)] // the part of a step at the end does not count
    [InlineData(4.1, 246)]   // the division comes out a hair below 246, which must not make it 245
    public void WholeStepsWithin_LeavesOutAPartStepAtTheEnd(double seconds, long expected)
    {
        var loop = new GameLoop(_ => { });

        Assert.Equal(expected, loop.WholeStepsWithin(seconds));
    }

    [Fact]
    public void StepConversions_UseTheLoopsOwnStepLength()
    {
        var loop = new GameLoop(_ => { }, stepSeconds: 0.1);

        Assert.Equal(30, loop.StepsToCover(3.0));
        Assert.Equal(30, loop.WholeStepsWithin(3.0));
        Assert.Equal(4, loop.StepsToCover(0.31));
        Assert.Equal(3, loop.WholeStepsWithin(0.31));

        // 3.0 / 0.1 comes out a hair above 30 and 0.3 / 0.1 a hair below 3. Neither may tip the count.
        Assert.Equal(3, loop.StepsToCover(0.3));
        Assert.Equal(3, loop.WholeStepsWithin(0.3));
    }

    [Fact]
    public void DefaultStep_IsOneSixtiethOfASecond()
    {
        Assert.Equal(60, GameLoop.DefaultStepsPerSecond);
        Assert.Equal(1.0 / 60.0, GameLoop.DefaultStepSeconds);
    }
}
