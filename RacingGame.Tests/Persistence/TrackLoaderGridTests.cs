using RacingGame.Controller.Persistence;
using RacingGame.Controller.Tracks;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Persistence;

/// <summary>
/// The grid: shape, characters, start/finish line, start cell, checkpoints, reachability, and
/// lines that reach across the road.
/// </summary>
public class TrackLoaderGridTests
{
    private static TrackLoadResult Parse(TrackFileBuilder file) => new TrackLoader().Parse(file.Build(), "test.json");

    private static TrackValidationException Fail(TrackFileBuilder file) =>
        Assert.Throws<TrackValidationException>(() => Parse(file));

    // ----- shape and characters

    [Theory]
    [InlineData(1, "#.S...1")]
    [InlineData(2, "#.####.##")]
    [InlineData(4, "#")]
    public void RowOfADifferentLength_NamesTheRow(int row, string text)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(row, text));

        Assert.Equal($"grid[{row}]", error.Field);
        Assert.Contains($"{text.Length} characters", error.Reason);
        Assert.Contains("row 0 has 8", error.Reason);
    }

    [Theory]
    [InlineData('x', "'x'")]
    [InlineData('s', "'s'")]
    [InlineData('0', "'0'")]
    [InlineData(' ', "' '")]
    [InlineData('?', "'?'")]
    [InlineData('\t', "U+0009")]
    public void IllegalCharacter_NamesTheRowColumnAndCharacter(char symbol, string shownAs)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(1, $"#.S.{symbol}.1#"));

        Assert.Equal("grid[1]", error.Field);
        Assert.Contains("column 4", error.Reason);
        Assert.Contains(shownAs, error.Reason);
    }

    [Fact]
    public void SingleCellGrid_FailsOnItsContentNotItsSize()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Grid("S").Start(0, 0, 0));

        Assert.Equal("grid", error.Field);
        Assert.Contains("no checkpoints", error.Reason);
    }

    // ----- start/finish line

    [Fact]
    public void NoStartFinishLine_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(1, "#.....1#"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("no start/finish line", error.Reason);
    }

    [Fact]
    public void StartFinishLineOfSeveralCells_IsAccepted()
    {
        TrackDefinition track = Parse(TrackFileBuilder.Wide()).Track;

        Assert.Equal(new[] { new GridPosition(3, 1), new GridPosition(3, 2) }, track.StartLineCells);
    }

    [Fact]
    public void StartFinishLineAlongARow_IsAccepted()
    {
        TrackDefinition track = Parse(new TrackFileBuilder().SmallGridRow(1, "#SS...1#").Start(3, 1, 0)).Track;

        Assert.Equal(new[] { new GridPosition(1, 1), new GridPosition(2, 1) }, track.StartLineCells);
    }

    [Fact]
    public void StartFinishCellsInTwoPlaces_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(3, "#..2.S.#"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("(col 2, row 1)", error.Reason);
        Assert.Contains("(col 5, row 3)", error.Reason);
    }

    [Fact]
    public void StartFinishLineWithAGap_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(1, "#.S.S.1#"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("straight, unbroken", error.Reason);
        Assert.Contains("(col 4, row 1)", error.Reason);
    }

    [Fact]
    public void StartFinishLineWithACorner_IsAnError()
    {
        string[] rows = (string[])TrackFileBuilder.WideGrid.Clone();
        rows[1] = "#..SS....#";

        TrackValidationException error = Fail(TrackFileBuilder.Wide().Grid(rows).Start(5, 1, 0));

        Assert.Equal("grid", error.Field);
        Assert.Contains("(col 3, row 2)", error.Reason);
    }

    // ----- start cell

    [Fact]
    public void StartColumnPastTheGrid_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Start(8, 1, 0));

        Assert.Equal("start.col", error.Field);
        Assert.Contains("between 0 and 7", error.Reason);
        Assert.Contains("found 8", error.Reason);
    }

    [Fact]
    public void StartRowPastTheGrid_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Start(3, 5, 0));

        Assert.Equal("start.row", error.Field);
        Assert.Contains("between 0 and 4", error.Reason);
        Assert.Contains("found 5", error.Reason);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 2)]
    [InlineData(7, 4)]
    public void StartCellOnAWall_IsAnError(int col, int row)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Start(col, row, 0));

        Assert.Equal("start", error.Field);
        Assert.Contains("wall", error.Reason);
        Assert.Contains($"(col {col}, row {row})", error.Reason);
    }

    [Theory]
    [InlineData(3, 1)] // plain road
    [InlineData(2, 1)] // on the start/finish line
    [InlineData(6, 1)] // on a checkpoint
    [InlineData(1, 3)] // the far corner
    public void StartCellOnAnyRoadCell_IsAccepted(int col, int row)
    {
        TrackDefinition track = Parse(new TrackFileBuilder().Start(col, row, 0)).Track;

        Assert.Equal(new GridPosition(col, row), track.StartCell);
    }

    // ----- checkpoints

    [Fact]
    public void NoCheckpoints_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Grid(
            "########",
            "#.S....#",
            "#.####.#",
            "#......#",
            "########"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("no checkpoints", error.Reason);
    }

    [Fact]
    public void GapInCheckpointNumbers_NamesTheMissingOne()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(3, "#..3...#"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("Checkpoint 2 is missing", error.Reason);
        Assert.Contains("1 to 3", error.Reason);
    }

    [Fact]
    public void CheckpointsNotStartingAtOne_NamesCheckpointOne()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(1, "#.S....#"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("Checkpoint 1 is missing", error.Reason);
    }

    [Fact]
    public void SingleCheckpoint_IsEnough()
    {
        TrackDefinition track = Parse(new TrackFileBuilder().SmallGridRow(3, "#......#")).Track;

        Assert.Equal(1, track.CheckpointCount);
    }

    [Fact]
    public void NineCheckpoints_AreAccepted()
    {
        TrackDefinition track = Parse(new TrackFileBuilder()
            .Grid(
                "#############",
                "#.S123456789#",
                "#############")
            .Start(1, 1, 0)).Track;

        Assert.Equal(9, track.CheckpointCount);
        Assert.Equal(new[] { new GridPosition(11, 1) }, track.CheckpointCells(9));
    }

    [Fact]
    public void CheckpointOfSeveralCells_IsAccepted()
    {
        TrackDefinition track = Parse(TrackFileBuilder.Wide()).Track;

        Assert.Equal(new[] { new GridPosition(7, 3), new GridPosition(8, 3) }, track.CheckpointCells(1));
        Assert.Equal(new[] { new GridPosition(4, 5), new GridPosition(4, 6) }, track.CheckpointCells(2));
    }

    [Fact]
    public void CheckpointCellsInTwoPlaces_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(3, "#..2.1.#"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("checkpoint 1", error.Reason);
        Assert.Contains("(col 6, row 1)", error.Reason);
        Assert.Contains("(col 5, row 3)", error.Reason);
    }

    // ----- reachability

    [Fact]
    public void CheckpointWalledOff_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().SmallGridRow(3, "#.#2#..#"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("Checkpoint 2 at (col 3, row 3) cannot be reached", error.Reason);
    }

    [Fact]
    public void StartFinishLineWalledOff_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Grid(
            "########",
            "#S#...1#",
            "######.#",
            "#..2...#",
            "########"));

        Assert.Equal("grid", error.Field);
        Assert.Contains("start/finish line cell at (col 1, row 1) cannot be reached", error.Reason);
    }

    [Fact]
    public void CheckpointTouchingTheRoadOnlyAtACorner_IsNotReachable()
    {
        TrackValidationException error = Fail(new TrackFileBuilder()
            .Grid(
                "######",
                "#S.1##",
                "####2#",
                "######")
            .Start(2, 1, 0));

        Assert.Equal("grid", error.Field);
        Assert.Contains("Checkpoint 2 at (col 4, row 2) cannot be reached", error.Reason);
    }

    [Fact]
    public void RoadThatLeadsNowhere_IsAllowed()
    {
        // A dead-end pocket at (4,3) to (6,3) that no lap needs: the loader only checks what a lap needs.
        TrackDefinition track = Parse(new TrackFileBuilder().Grid(
            "########",
            "#.S..12#",
            "#.####.#",
            "#.##...#",
            "########")).Track;

        Assert.Equal(2, track.CheckpointCount);
    }

    // ----- lines reach across the road

    [Fact]
    public void StartFinishLineShorterThanTheRoad_IsAnError()
    {
        // The road is two cells wide here and the line covers only one of them.
        string[] rows = (string[])TrackFileBuilder.WideGrid.Clone();
        rows[2] = "#........#";

        TrackValidationException error = Fail(TrackFileBuilder.Wide().Grid(rows));

        Assert.Equal("grid", error.Field);
        Assert.StartsWith("The start/finish line (S) can be driven around", error.Reason);
        Assert.Contains("wall to wall", error.Reason);
    }

    [Fact]
    public void CheckpointShorterThanTheRoad_NamesTheCheckpointAndTheWayAroundIt()
    {
        string[] rows = (string[])TrackFileBuilder.WideGrid.Clone();
        rows[5] = "#........#"; // checkpoint 2 is now the single cell (4,6)

        TrackValidationException error = Fail(TrackFileBuilder.Wide().Grid(rows));

        Assert.Equal("grid", error.Field);
        Assert.StartsWith("Checkpoint 2 can be driven around", error.Reason);

        // The road on its left and the road on its right join up through the lane above it.
        Assert.Contains("(col 3, row 6)", error.Reason);
        Assert.Contains("(col 5, row 6)", error.Reason);
    }

    [Fact]
    public void LineThatStopsOneCellShortOfTheWall_IsAnError()
    {
        // A road three cells wide with a line across only two of them.
        TrackValidationException error = Fail(new TrackFileBuilder()
            .Grid(
                "##########",
                "#..S..1..#",
                "#..S..1..#",
                "#.....1..#",
                "#..###...#",
                "#..###...#",
                "#........#",
                "##########")
            .Start(4, 1, 0));

        Assert.Equal("grid", error.Field);
        Assert.StartsWith("The start/finish line (S) can be driven around", error.Reason);
    }

    [Fact]
    public void LineLaidAlongOneLaneOfAWiderRoad_IsAnError()
    {
        string[] rows = (string[])TrackFileBuilder.WideGrid.Clone();
        rows[1] = "#..SS....#";
        rows[2] = "#........#";

        TrackValidationException error = Fail(TrackFileBuilder.Wide().Grid(rows).Start(6, 1, 0));

        Assert.Equal("grid", error.Field);
        Assert.StartsWith("The start/finish line (S) can be driven around", error.Reason);
    }

    [Fact]
    public void LineInACornerOfANarrowRoad_IsAccepted()
    {
        // Checkpoint 1 of the small grid sits in a corner: road to its left and road below it,
        // which meet nowhere but through the checkpoint itself.
        TrackDefinition track = Parse(new TrackFileBuilder()).Track;

        Assert.Equal(new[] { new GridPosition(6, 1) }, track.CheckpointCells(1));
    }

    [Fact]
    public void LineAtADeadEnd_IsAccepted()
    {
        // Checkpoint 2 has road on one side only. There is nothing to drive around.
        TrackDefinition track = Parse(new TrackFileBuilder()
            .Grid(
                "######",
                "#S.12#",
                "######")
            .Start(2, 1, 0)).Track;

        Assert.Equal(2, track.CheckpointCount);
    }

    [Fact]
    public void LineAcrossAWideRoadRightBesideABend_IsAccepted()
    {
        // The two-cell lines of the wide grid sit next to its corners, where road touches the
        // line's end only diagonally.
        TrackDefinition track = Parse(TrackFileBuilder.Wide()).Track;

        Assert.Equal(2, track.StartLineCells.Count);
        Assert.Equal(2, track.CheckpointCount);
    }

    [Fact]
    public void LineThatCannotBeReached_IsReportedBeforeOneThatCanBeDrivenAround()
    {
        // Checkpoint 2 is walled off, and the start/finish line is too short. The first problem found is reported.
        string[] rows = (string[])TrackFileBuilder.WideGrid.Clone();
        rows[2] = "#........#";
        rows[4] = "#..####..#";
        rows[5] = "#..#2#...#";
        rows[6] = "#..#2#...#";

        TrackValidationException error = Fail(TrackFileBuilder.Wide().Grid(rows));

        Assert.Contains("cannot be reached", error.Reason);
    }

    [Fact]
    public void LineInTheOuterCornerOfAWideBend_IsAnError()
    {
        // Checkpoint 1 is the single cell in the top right corner of a road two cells wide. It
        // has road on two sides, and that road joins up without going through it.
        string[] rows = (string[])TrackFileBuilder.WideGrid.Clone();
        rows[1] = "#..S....1#";
        rows[3] = "#..####..#";

        TrackValidationException error = Fail(TrackFileBuilder.Wide().Grid(rows));

        Assert.Equal("grid", error.Field);
        Assert.StartsWith("Checkpoint 1 can be driven around", error.Reason);
        Assert.Contains("(col 8, row 2)", error.Reason);
        Assert.Contains("(col 7, row 1)", error.Reason);
    }

    [Fact]
    public void LineAcrossTheRoadWhereItTurnsStraightAfter_IsAccepted()
    {
        // The road below the end of checkpoint 1 belongs to the same side as the road on its
        // right: the bend starts there. The line still parts what is before it from what is after.
        TrackDefinition track = Parse(new TrackFileBuilder()
            .Grid(
                "##########",
                "#..S..1..#",
                "#..S..1..#",
                "#..S..1..#",
                "#..###...#",
                "#..###...#",
                "#....2...#",
                "##########")
            .Start(4, 1, 0)).Track;

        Assert.Equal(3, track.CheckpointCells(1).Count);
    }
}
