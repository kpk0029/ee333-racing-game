using RacingGame.Controller.Persistence;

namespace RacingGame.Tests.Persistence;

public class TrackValidationExceptionTests
{
    [Fact]
    public void Message_IsFileThenFieldThenReason()
    {
        var error = new TrackValidationException("level1.json", "cellSize", "Must be greater than 0 (found -4).");

        Assert.Equal("level1.json: cellSize: Must be greater than 0 (found -4).", error.Message);
    }

    [Fact]
    public void Parts_AreKeptSeparately()
    {
        var error = new TrackValidationException("level1.json", "grid[3]", "The row is empty.");

        Assert.Equal("level1.json", error.FileName);
        Assert.Equal("grid[3]", error.Field);
        Assert.Equal("The row is empty.", error.Reason);
        Assert.Null(error.InnerException);
    }

    [Fact]
    public void InnerException_IsKept()
    {
        var cause = new InvalidOperationException("disk on fire");

        var error = new TrackValidationException("level1.json", "file", "The file could not be read.", cause);

        Assert.Same(cause, error.InnerException);
    }
}
