using RacingGame.Controller.Persistence;
using RacingGame.Controller.Tracks;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Tracks;

/// <summary>TrackDefinition queries, using the 2-wide test track.</summary>
public class TrackDefinitionTests
{
    private static TrackDefinition Load(TrackFileBuilder file)
    {
        return new TrackLoader().Parse(file.Build(), "test.json").Track;
    }

    private static TrackDefinition Wide()
    {
        return Load(TrackFileBuilder.Wide());
    }

    [Fact]
    public void Size_IsCellsTimesCellSize()
    {
        TrackDefinition track = Wide();

        Assert.Equal(10, track.Columns);
        Assert.Equal(8, track.Rows);
        Assert.Equal(320.0, track.Width);
        Assert.Equal(256.0, track.Height);
    }

    [Theory]
    [InlineData(0, 0, TrackCell.Wall)]
    [InlineData(3, 3, TrackCell.Wall)]
    [InlineData(1, 1, TrackCell.Road)]
    [InlineData(8, 6, TrackCell.Road)]
    [InlineData(3, 1, TrackCell.StartLine)]
    [InlineData(3, 2, TrackCell.StartLine)]
    [InlineData(7, 3, TrackCell.Checkpoint)]
    [InlineData(4, 6, TrackCell.Checkpoint)]
    public void CellAt_SaysWhatTheCellIs(int col, int row, TrackCell expected)
    {
        TrackDefinition track = Wide();

        Assert.Equal(expected, track.CellAt(col, row));
        Assert.Equal(expected == TrackCell.Wall, track.IsWall(col, row));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(10, 1)]
    [InlineData(1, 8)]
    [InlineData(int.MinValue, int.MaxValue)]
    public void OutsideTheGrid_IsWall(int col, int row)
    {
        TrackDefinition track = Wide();

        Assert.Equal(TrackCell.Wall, track.CellAt(col, row));
        Assert.True(track.IsWall(col, row));
        Assert.Equal(0, track.CheckpointAt(col, row));
    }

    [Theory]
    [InlineData(7, 3, 1)]
    [InlineData(8, 3, 1)]
    [InlineData(4, 5, 2)]
    [InlineData(4, 6, 2)]
    [InlineData(1, 1, 0)]
    [InlineData(3, 1, 0)]
    [InlineData(0, 0, 0)]
    public void CheckpointAt_GivesTheNumberOrZero(int col, int row, int expected)
    {
        Assert.Equal(expected, Wide().CheckpointAt(col, row));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-1)]
    public void CheckpointCells_ForANumberTheTrackDoesNotHave_Throws(int number)
    {
        TrackDefinition track = Wide();

        Assert.Throws<ArgumentOutOfRangeException>(() => track.CheckpointCells(number));
    }

    [Fact]
    public void StartPosition_IsTheCentreOfTheStartCell()
    {
        TrackDefinition track = Wide();

        Assert.Equal(new GridPosition(4, 1), track.StartCell);
        Assert.Equal(144.0, track.StartX);
        Assert.Equal(48.0, track.StartY);
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(90.0, Math.PI / 2.0)]
    [InlineData(180.0, Math.PI)]
    [InlineData(-90.0, -Math.PI / 2.0)]
    public void StartHeading_IsAlsoGivenInRadians(double degrees, double radians)
    {
        TrackDefinition track = Load(TrackFileBuilder.Wide().Start(4, 1, degrees));

        Assert.Equal(degrees, track.StartHeadingDegrees);
        Assert.Equal(radians, track.StartHeadingRadians, 12);
    }

    [Fact]
    public void GridRows_AreTheRowsOfTheFile()
    {
        Assert.Equal(TrackFileBuilder.WideGrid, Wide().GridRows);
    }

    [Fact]
    public void GridPosition_PrintsColumnThenRow()
    {
        Assert.Equal("(col 4, row 1)", new GridPosition(4, 1).ToString());
    }
}
