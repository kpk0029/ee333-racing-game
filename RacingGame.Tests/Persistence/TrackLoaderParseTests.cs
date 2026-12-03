using RacingGame.Controller.Persistence;
using RacingGame.Controller.Tracks;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Persistence;

/// <summary>A valid track file, problems with the JSON itself, and warnings.</summary>
public class TrackLoaderParseTests
{
    private const string FileName = "test.json";

    private static TrackLoadResult Parse(string json)
    {
        return new TrackLoader().Parse(json, FileName);
    }

    private static TrackValidationException Fail(string json)
    {
        return Assert.Throws<TrackValidationException>(() => Parse(json));
    }

    [Fact]
    public void ValidTrack_LoadsEveryField()
    {
        TrackLoadResult result = Parse(new TrackFileBuilder().Build());

        TrackDefinition track = result.Track;
        Assert.Equal("Test Track", track.Name);
        Assert.Equal(32.0, track.CellSize);
        Assert.Equal(3, track.Laps);
        Assert.Equal(90.0, track.TimeLimitSeconds);
        Assert.Equal(CrashRule.StopAtWall, track.CrashRule);
        Assert.Null(track.BackgroundImage);
        Assert.Equal(new GridPosition(3, 1), track.StartCell);
        Assert.Equal(0.0, track.StartHeadingDegrees);
        Assert.Equal(8, track.Columns);
        Assert.Equal(5, track.Rows);
        Assert.Equal(2, track.CheckpointCount);
        Assert.Equal(TrackFileBuilder.SmallGrid, track.GridRows);
    }

    [Fact]
    public void ValidTrack_HasNoWarnings()
    {
        Assert.Empty(Parse(new TrackFileBuilder().Build()).Warnings);
    }

    [Fact]
    public void CommentsAndTrailingCommas_AreAllowed()
    {
        string json = new TrackFileBuilder().Build().Replace(
            "\"laps\": 3,", "// three laps on this one\n  \"laps\": 3, /* easy level */");
        json = json.Replace("\n}\n", ",\n}\n");

        Assert.Equal(3, Parse(json).Track.Laps);
    }

    [Theory]
    [InlineData("RestartOnCrash", CrashRule.RestartOnCrash)]
    [InlineData("StopAtWall", CrashRule.StopAtWall)]
    [InlineData("stopatwall", CrashRule.StopAtWall)]
    [InlineData(" RestartOnCrash ", CrashRule.RestartOnCrash)]
    public void CrashPolicy_AcceptsBothRulesInAnyLetterCase(string written, CrashRule expected)
    {
        TrackLoadResult result = Parse(new TrackFileBuilder().Text("crashPolicy", written).Build());

        Assert.Equal(expected, result.Track.CrashRule);
    }

    [Fact]
    public void Name_IsTrimmed()
    {
        TrackLoadResult result = Parse(new TrackFileBuilder().Text("name", "  Level 9  ").Build());

        Assert.Equal("Level 9", result.Track.Name);
    }

    [Fact]
    public void CellSizeAndTimeLimit_MayHaveDecimals()
    {
        string json = new TrackFileBuilder().Set("cellSize", "24.5").Set("timeLimitSeconds", "45.25").Build();

        TrackDefinition track = Parse(json).Track;

        Assert.Equal(24.5, track.CellSize);
        Assert.Equal(45.25, track.TimeLimitSeconds);
    }

    [Fact]
    public void Laps_WrittenWithDecimalPointButWhole_IsAccepted()
    {
        Assert.Equal(4, Parse(new TrackFileBuilder().Set("laps", "4.0").Build()).Track.Laps);
    }

    [Theory]
    [InlineData(-90.0)]
    [InlineData(270.5)]
    [InlineData(720.0)]
    public void StartHeading_IsKeptAsWritten(double degrees)
    {
        TrackLoadResult result = Parse(new TrackFileBuilder().Start(3, 1, degrees).Build());

        Assert.Equal(degrees, result.Track.StartHeadingDegrees);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("this is not json")]
    [InlineData("{ \"name\": ")]
    [InlineData("{ \"name\": \"x\" } extra")]
    [InlineData("{ name: \"x\" }")]
    public void TextThatIsNotJson_IsReportedAgainstJson(string text)
    {
        TrackValidationException error = Fail(text);

        Assert.Equal(TrackLoader.JsonField, error.Field);
        Assert.Equal(FileName, error.FileName);
        Assert.Contains("not valid JSON", error.Reason);
        Assert.NotNull(error.InnerException);
    }

    /// <summary>
    /// Track files whose text holds an escape such as <c>\uD800</c>: half of a character that
    /// is written in two parts. <c>JsonDocument.Parse</c> lets it through, and only reading
    /// the text finds it.
    /// </summary>
    public static TheoryData<string> TracksWithHalfACharacter
    {
        get
        {
            return new TheoryData<string>
            {
                // in a value
                new TrackFileBuilder().Set("name", "\"Oval \\uD800\"").Build(),
                new TrackFileBuilder().Set("crashPolicy", "\"\\uD800\"").Build(),
                new TrackFileBuilder().Set("background", "\"\\uDC00.png\"").Build(),
                new TrackFileBuilder().Set("grid", "[\"\\uD800\"]").Build(),

                // the first half followed by an ordinary letter instead of the second half
                new TrackFileBuilder().Set("name", "\"Oval \\uD800A\"").Build(),

                // in a field name: one the loader knows, and one it does not
                new TrackFileBuilder().Build().Replace("\"col\"", "\"c\\uD800l\""),
                new TrackFileBuilder().Set("extra", "1").Build().Replace("\"extra\"", "\"ex\\uD800tra\""),
            };
        }
    }

    [Theory]
    [MemberData(nameof(TracksWithHalfACharacter))]
    public void EscapeThatIsHalfACharacter_IsReportedAgainstJson(string json)
    {
        TrackValidationException error = Fail(json);

        Assert.Equal(TrackLoader.JsonField, error.Field);
        Assert.Equal(FileName, error.FileName);
        Assert.StartsWith("The text in the file could not be read.", error.Reason);
        Assert.IsType<InvalidOperationException>(error.InnerException);
    }

    [Fact]
    public void EscapedCharacterWrittenInBothParts_IsRead()
    {
        // The chequered flag, U+1F3C1, written the way JSON escapes it.
        TrackLoadResult result = Parse(new TrackFileBuilder().Set("name", "\"Finish \\uD83C\\uDFC1\"").Build());

        Assert.Equal("Finish \U0001F3C1", result.Track.Name);
    }

    [Theory]
    [InlineData("[]", "a list")]
    [InlineData("\"text\"", "text")]
    [InlineData("42", "a number")]
    [InlineData("true", "true/false")]
    [InlineData("null", "null")]
    public void TopLevelThatIsNotAnObject_IsReportedAgainstJson(string text, string found)
    {
        TrackValidationException error = Fail(text);

        Assert.Equal(TrackLoader.JsonField, error.Field);
        Assert.Contains("JSON object", error.Reason);
        Assert.Contains(found, error.Reason);
    }

    [Fact]
    public void FieldWrittenTwice_IsAnError()
    {
        TrackValidationException error = Fail(new TrackFileBuilder().Duplicate("laps", "5").Build());

        Assert.Equal("laps", error.Field);
        Assert.Contains("more than once", error.Reason);
    }

    [Fact]
    public void StartFieldWrittenTwice_IsAnError()
    {
        string json = new TrackFileBuilder()
            .Set("start", "{ \"col\": 3, \"col\": 4, \"row\": 1, \"headingDegrees\": 0 }")
            .Build();

        Assert.Equal("start.col", Fail(json).Field);
    }

    [Fact]
    public void UnknownField_IsAWarningAndTheTrackStillLoads()
    {
        TrackLoadResult result = Parse(new TrackFileBuilder().Text("author", "Keller").Build());

        string warning = Assert.Single(result.Warnings);
        Assert.Contains("\"author\"", warning);
        Assert.Equal("Test Track", result.Track.Name);
    }

    [Fact]
    public void UnknownFieldInsideStart_IsAWarning()
    {
        string json = new TrackFileBuilder()
            .Set("start", "{ \"col\": 3, \"row\": 1, \"headingDegrees\": 0, \"speed\": 5 }")
            .Build();

        string warning = Assert.Single(Parse(json).Warnings);
        Assert.Contains("\"start.speed\"", warning);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankFileName_IsRejected(string fileName)
    {
        string json = new TrackFileBuilder().Build();

        Assert.Throws<ArgumentException>(() => new TrackLoader().Parse(json, fileName));
    }
}
