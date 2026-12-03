using RacingGame.Controller.Persistence;
using RacingGame.Controller.Tracks;

namespace RacingGame.Tests.Persistence;

/// <summary>The level 1 track file that ships with the game, read from the build output folder.</summary>
public class Level1TrackTests
{
    private static string Level1Path
    {
        get { return Path.Combine(AppContext.BaseDirectory, "Tracks", "level1.json"); }
    }

    private static TrackLoadResult LoadLevel1()
    {
        return new TrackLoader().Load(Level1Path);
    }

    [Fact]
    public void File_IsCopiedNextToTheProgram()
    {
        Assert.True(File.Exists(Level1Path), "Tracks/level1.json was not copied to the output folder: " + Level1Path);
    }

    [Fact]
    public void Loads_WithoutWarnings()
    {
        Assert.Empty(LoadLevel1().Warnings);
    }

    [Fact]
    public void Settings_AreTheAgreedPlaceholders()
    {
        TrackDefinition track = LoadLevel1().Track;

        Assert.Equal("Level 1 - Oval", track.Name);
        Assert.Equal(32.0, track.CellSize);
        Assert.Equal(3, track.Laps);
        Assert.Equal(90.0, track.TimeLimitSeconds);
        Assert.Equal(CrashRule.StopAtWall, track.CrashRule);
        Assert.Null(track.BackgroundImage);
    }

    [Fact]
    public void Grid_IsThirtyByTwentyCells()
    {
        TrackDefinition track = LoadLevel1().Track;

        Assert.Equal(30, track.Columns);
        Assert.Equal(20, track.Rows);
        Assert.Equal(960.0, track.Width);
        Assert.Equal(640.0, track.Height);
    }

    [Fact]
    public void Car_StartsOnPlainRoadJustPastTheLineHeadingRight()
    {
        TrackDefinition track = LoadLevel1().Track;

        Assert.Equal(new GridPosition(9, 2), track.StartCell);
        Assert.Equal(TrackCell.Road, track.CellAt(9, 2));
        Assert.Equal(TrackCell.StartLine, track.CellAt(8, 2));
        Assert.Equal(0.0, track.StartHeadingDegrees);
    }

    [Fact]
    public void StartLineAndCheckpoints_SpanTheThreeCellRoad()
    {
        TrackDefinition track = LoadLevel1().Track;

        Assert.Equal(3, track.StartLineCells.Count);
        Assert.Equal(3, track.CheckpointCount);
        for (int number = 1; number <= track.CheckpointCount; number++)
        {
            Assert.Equal(3, track.CheckpointCells(number).Count);
        }
    }

    [Fact]
    public void Checkpoints_RunClockwiseFromTheLine()
    {
        TrackDefinition track = LoadLevel1().Track;

        // Right-hand straight, then the bottom straight, then the left-hand straight.
        Assert.Equal(new GridPosition(26, 9), track.CheckpointCells(1)[0]);
        Assert.Equal(new GridPosition(15, 16), track.CheckpointCells(2)[0]);
        Assert.Equal(new GridPosition(1, 9), track.CheckpointCells(3)[0]);
    }

    [Fact]
    public void OuterEdge_IsAllWall()
    {
        TrackDefinition track = LoadLevel1().Track;

        for (int col = 0; col < track.Columns; col++)
        {
            Assert.Equal(TrackCell.Wall, track.CellAt(col, 0));
            Assert.Equal(TrackCell.Wall, track.CellAt(col, track.Rows - 1));
        }

        for (int row = 0; row < track.Rows; row++)
        {
            Assert.Equal(TrackCell.Wall, track.CellAt(0, row));
            Assert.Equal(TrackCell.Wall, track.CellAt(track.Columns - 1, row));
        }
    }
}
