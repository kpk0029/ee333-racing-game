using RacingGame.Controller;

namespace RacingGame.Tests;

public class GameEventsTests
{
    [Theory]
    [InlineData(1, 3, false)]
    [InlineData(2, 3, false)]
    [InlineData(3, 3, true)]
    [InlineData(1, 1, true)]
    public void LapCompleted_IsFinalLap_OnlyOnTheLastLap(int lapNumber, int totalLaps, bool expected)
    {
        var args = new LapCompletedEventArgs(lapNumber, totalLaps, lapSeconds: 20.0, totalSeconds: 60.0);

        Assert.Equal(expected, args.IsFinalLap);
    }

    [Fact]
    public void RaceFrame_NullSnapshot_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new RaceFrameEventArgs(null!));
    }

    [Fact]
    public void ControllerError_NullMessage_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ControllerErrorEventArgs(ErrorSeverity.Error, null!));
    }

    [Fact]
    public void ControllerError_KeepsSeverityMessageAndFile()
    {
        var args = new ControllerErrorEventArgs(ErrorSeverity.Warning, "Background image is missing.", "level1.json");

        Assert.Equal(ErrorSeverity.Warning, args.Severity);
        Assert.Equal("Background image is missing.", args.Message);
        Assert.Equal("level1.json", args.SourceFile);
    }

    [Fact]
    public void ControllerError_SourceFileIsOptional()
    {
        Assert.Null(new ControllerErrorEventArgs(ErrorSeverity.Warning, "Level 2 is locked.").SourceFile);
    }
}
