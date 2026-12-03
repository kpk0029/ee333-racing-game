using RacingGame.Controller.Persistence;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Persistence;

/// <summary>Required fields: present, of the right kind and in range.</summary>
public class TrackLoaderFieldTests
{
    private static TrackValidationException Fail(string json)
    {
        return Assert.Throws<TrackValidationException>(() => new TrackLoader().Parse(json, "test.json"));
    }

    [Theory]
    [InlineData("name")]
    [InlineData("cellSize")]
    [InlineData("laps")]
    [InlineData("timeLimitSeconds")]
    [InlineData("crashPolicy")]
    [InlineData("start")]
    [InlineData("grid")]
    public void MissingRequiredField_IsNamed(string field)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Remove(field).Build());

        Assert.Equal(field, error.Field);
        Assert.Contains("missing", error.Reason);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("cellSize")]
    [InlineData("laps")]
    [InlineData("timeLimitSeconds")]
    [InlineData("crashPolicy")]
    [InlineData("start")]
    [InlineData("grid")]
    public void RequiredFieldSetToNull_IsNamed(string field)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Set(field, "null").Build());

        Assert.Equal(field, error.Field);
        Assert.Contains("null", error.Reason);
    }

    [Fact]
    public void FieldNameInTheWrongLetterCase_GetsAHint()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Rename("cellSize", "CellSize").Build());

        Assert.Equal("cellSize", error.Field);
        Assert.Contains("\"CellSize\"", error.Reason);
        Assert.Contains("case-sensitive", error.Reason);
    }

    [Theory]
    [InlineData("name", "5")]
    [InlineData("name", "[]")]
    [InlineData("name", "\"\"")]
    [InlineData("name", "\"   \"")]
    [InlineData("cellSize", "\"32\"")]
    [InlineData("cellSize", "true")]
    [InlineData("cellSize", "0")]
    [InlineData("cellSize", "-4")]
    [InlineData("cellSize", "1e999")]
    [InlineData("laps", "\"3\"")]
    [InlineData("laps", "0")]
    [InlineData("laps", "-1")]
    [InlineData("laps", "2.5")]
    [InlineData("laps", "1e12")]
    [InlineData("timeLimitSeconds", "{}")]
    [InlineData("timeLimitSeconds", "0")]
    [InlineData("timeLimitSeconds", "-90")]
    [InlineData("crashPolicy", "1")]
    [InlineData("crashPolicy", "\"\"")]
    [InlineData("crashPolicy", "\"Bounce\"")]
    [InlineData("start", "5")]
    [InlineData("start", "[3, 1, 0]")]
    [InlineData("start", "\"3,1\"")]
    [InlineData("grid", "\"########\"")]
    [InlineData("grid", "{}")]
    [InlineData("grid", "[]")]
    [InlineData("background", "5")]
    [InlineData("background", "\"\"")]
    public void FieldWithAnUnusableValue_IsNamed(string field, string rawJson)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Set(field, rawJson).Build());

        Assert.Equal(field, error.Field);
    }

    [Fact]
    public void OutOfRangeNumber_SaysWhatWasFound()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Set("cellSize", "-4").Build());

        Assert.Contains("greater than 0", error.Reason);
        Assert.Contains("-4", error.Reason);
    }

    [Fact]
    public void UnknownCrashPolicy_ListsTheChoices()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Text("crashPolicy", "Bounce").Build());

        Assert.Contains("RestartOnCrash", error.Reason);
        Assert.Contains("StopAtWall", error.Reason);
        Assert.Contains("Bounce", error.Reason);
    }

    [Theory]
    [InlineData("{ \"row\": 1, \"headingDegrees\": 0 }", "start.col")]
    [InlineData("{ \"col\": -1, \"row\": 1, \"headingDegrees\": 0 }", "start.col")]
    [InlineData("{ \"col\": 1.5, \"row\": 1, \"headingDegrees\": 0 }", "start.col")]
    [InlineData("{ \"col\": \"3\", \"row\": 1, \"headingDegrees\": 0 }", "start.col")]
    [InlineData("{ \"col\": 3, \"headingDegrees\": 0 }", "start.row")]
    [InlineData("{ \"col\": 3, \"row\": -2, \"headingDegrees\": 0 }", "start.row")]
    [InlineData("{ \"col\": 3, \"row\": null, \"headingDegrees\": 0 }", "start.row")]
    [InlineData("{ \"col\": 3, \"row\": 1 }", "start.headingDegrees")]
    [InlineData("{ \"col\": 3, \"row\": 1, \"headingDegrees\": \"north\" }", "start.headingDegrees")]
    [InlineData("{ \"Col\": 3, \"row\": 1, \"headingDegrees\": 0 }", "start.col")]
    public void StartWithAnUnusablePart_NamesThePart(string startJson, string expectedField)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Set("start", startJson).Build());

        Assert.Equal(expectedField, error.Field);
    }

    [Theory]
    [InlineData("[\"########\", 5]", "grid[1]")]
    [InlineData("[\"########\", \"\"]", "grid[1]")]
    [InlineData("[[\"#\"]]", "grid[0]")]
    [InlineData("[\"\"]", "grid[0]")]
    public void GridRowThatIsNotText_NamesTheRow(string gridJson, string expectedField)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Set("grid", gridJson).Build());

        Assert.Equal(expectedField, error.Field);
    }

    [Theory]
    [InlineData("/etc/track.png")]
    [InlineData("\\track.png")]
    [InlineData("../track.png")]
    [InlineData("images/../../track.png")]
    [InlineData("..\\track.png")]
    [InlineData("C:\\tracks\\track.png")]
    [InlineData("images//track.png")]
    [InlineData("./track.png")]
    [InlineData("track?.png")]
    [InlineData("images /track.png")]
    public void BackgroundOutsideTheTrackFolder_IsAnError(string background)
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Text("background", background).Build());

        Assert.Equal("background", error.Field);
    }

    [Fact]
    public void EmptyBackground_SaysToRemoveTheField()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Text("background", "  ").Build());

        Assert.Equal("background", error.Field);
        Assert.Contains("Remove the field", error.Reason);
    }

    [Theory]
    [InlineData("track1.png")]
    [InlineData("images/track1.png")]
    [InlineData("images\\level 1\\track1.png")]
    public void BackgroundInsideTheTrackFolder_IsKept(string background)
    {
        string json = new TrackFileBuilder().Text("background", background).Build();

        TrackLoadResult result = new TrackLoader().Parse(json, "test.json");

        Assert.Equal(background, result.Track.BackgroundImage);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void BackgroundSetToNull_MeansNoImage()
    {
        string json = new TrackFileBuilder().Set("background", "null").Build();

        TrackLoadResult result = new TrackLoader().Parse(json, "test.json");

        Assert.Null(result.Track.BackgroundImage);
        Assert.Empty(result.Warnings);
    }
}
