using System.Globalization;
using RacingGame.Controller.Persistence;

namespace RacingGame.Tests.Persistence;

/// <summary>
/// The text of the progress file: what is accepted, and the field and reason reported for
/// everything that is not.
/// </summary>
public class ProgressFormatTests
{
    private const int Levels = 5;

    /// <summary>A valid progress file with one piece swapped out. Each piece is written as raw JSON.</summary>
    private static string Text(string version = "1", string highest = "2", string bestTimes = "{ \"1\": 61.25 }")
    {
        return $$"""{ "version": {{version}}, "highestEarnedLevel": {{highest}}, "bestTimes": {{bestTimes}} }""";
    }

    // ----- text that is accepted

    [Fact]
    public void Read_ValidText_GivesTheProgress()
    {
        SavedProgress progress = ProgressFormat.Read(Text(highest: "3", bestTimes: "{ \"1\": 61.25, \"2\": 48.5 }"), Levels);

        Assert.Equal(3, progress.HighestEarnedLevel);
        Assert.Equal(2, progress.BestTimes.Count);
        Assert.Equal(61.25, progress.BestTimeFor(1));
        Assert.Equal(48.5, progress.BestTimeFor(2));
    }

    [Fact]
    public void Read_NothingFinishedYet_IsValid()
    {
        SavedProgress progress = ProgressFormat.Read(Text(highest: "1", bestTimes: "{}"), Levels);

        Assert.Equal(1, progress.HighestEarnedLevel);
        Assert.Empty(progress.BestTimes);
    }

    [Fact]
    public void Read_EveryLevelFinished_IsValid()
    {
        string json = Text(highest: "5", bestTimes: "{ \"1\": 10, \"2\": 20, \"3\": 30, \"4\": 40, \"5\": 50 }");

        SavedProgress progress = ProgressFormat.Read(json, Levels);

        Assert.Equal(5, progress.HighestEarnedLevel);
        Assert.Equal(new[] { 10.0, 20.0, 30.0, 40.0, 50.0 }, progress.BestTimes.Values);
    }

    [Fact]
    public void Read_BestTimeOnALevelThatIsUnlockedButNotThePrevious_IsValid()
    {
        // Level 3 was reached past a level whose track file was missing, so level 2 has no time.
        SavedProgress progress = ProgressFormat.Read(Text(highest: "4", bestTimes: "{ \"1\": 61.25, \"3\": 70 }"), Levels);

        Assert.Null(progress.BestTimeFor(2));
        Assert.Equal(70.0, progress.BestTimeFor(3));
    }

    [Fact]
    public void Read_AFieldItDoesNotKnow_IsIgnored()
    {
        const string json = """
            { "version": 1, "player": "Keller", "highestEarnedLevel": 2, "bestTimes": { "1": 61.25 }, "notes": [1, 2] }
            """;

        SavedProgress progress = ProgressFormat.Read(json, Levels);

        Assert.Equal(2, progress.HighestEarnedLevel);
        Assert.Equal(61.25, progress.BestTimeFor(1));
    }

    [Fact]
    public void Read_WholeNumbersWrittenWithADecimalPoint_AreAccepted()
    {
        SavedProgress progress = ProgressFormat.Read(Text(version: "1.0", highest: "2.0"), Levels);

        Assert.Equal(2, progress.HighestEarnedLevel);
    }

    [Fact]
    public void Read_TheLevelCountDecidesWhichLevelsExist()
    {
        string json = Text(highest: "6", bestTimes: "{ \"6\": 33.5 }");

        SavedProgress progress = ProgressFormat.Read(json, levelCount: 6);
        Assert.Equal(33.5, progress.BestTimeFor(6));

        var ex = Assert.Throws<ProgressFormatException>(() => ProgressFormat.Read(json, levelCount: 5));
        Assert.Equal("highestEarnedLevel", ex.Field);
    }

    // ----- text that is refused

    public static TheoryData<string, string, string> TextThatFailsACheck
    {
        get
        {
            return new TheoryData<string, string, string>
            {
                // Not a JSON object at all.
                { string.Empty, "json", "The file is not valid JSON." },
                { "   ", "json", "The file is not valid JSON." },
                { "progress", "json", "The file is not valid JSON." },
                { "{ \"version\": 1, \"highestEarnedLevel\": 2, \"bestTi", "json", "The file is not valid JSON." },
                { "[1, 2]", "json", "The top level must be a JSON object, but it is a list." },
                { "null", "json", "The top level must be a JSON object, but it is null." },
                { "42", "json", "The top level must be a JSON object, but it is a number." },

                // The game writes plain JSON, so the extras a track file may have are not allowed here.
                { "{ \"version\": 1, \"highestEarnedLevel\": 2, \"bestTimes\": {}, }", "json", "The file is not valid JSON." },
                { "// mine\n" + Text(), "json", "The file is not valid JSON." },

                // Lone surrogate: Parse accepts it, reading the name throws.
                { "{ \"version\": 1, \"highestEarnedLevel\": 2, \"bestTimes\": {}, \"\\uD800\": 1 }", "json", "The text in the file could not be read." },
                { Text(bestTimes: "{ \"\\uD800\": 40 }"), "json", "The text in the file could not be read." },
                { Text(bestTimes: "{ \"1\\uDC00\": 40 }"), "json", "The text in the file could not be read." },

                // version
                { "{ \"highestEarnedLevel\": 2, \"bestTimes\": {} }", "version", "The required field is missing." },
                { Text(version: "null"), "version", "The required field is null." },
                { Text(version: "\"1\""), "version", "Must be a whole number, but it is text." },
                { Text(version: "true"), "version", "Must be a whole number, but it is true/false." },
                { Text(version: "1.5"), "version", "Must be a whole number (found 1.5)." },
                { Text(version: "1e30"), "version", "Must be a whole number (found 1e30)." },
                { Text(version: "0"), "version", "Must be 1 (found 0)." },
                { Text(version: "-1"), "version", "Must be 1 (found -1)." },
                { Text(version: "2"), "version", "The file was written by a newer version of the game (format 2; this version reads format 1)." },
                { "{ \"version\": 1, \"version\": 1, \"highestEarnedLevel\": 2, \"bestTimes\": {} }", "version", "The field appears more than once." },
                { "{ \"Version\": 1, \"highestEarnedLevel\": 2, \"bestTimes\": {} }", "version", "The required field is missing." },

                // highestEarnedLevel
                { "{ \"version\": 1, \"bestTimes\": {} }", "highestEarnedLevel", "The required field is missing." },
                { Text(highest: "null"), "highestEarnedLevel", "The required field is null." },
                { Text(highest: "\"2\""), "highestEarnedLevel", "Must be a whole number, but it is text." },
                { Text(highest: "2.5"), "highestEarnedLevel", "Must be a whole number (found 2.5)." },
                { Text(highest: "0", bestTimes: "{}"), "highestEarnedLevel", "Must be between 1 and 5, the number of levels (found 0)." },
                { Text(highest: "-3", bestTimes: "{}"), "highestEarnedLevel", "Must be between 1 and 5, the number of levels (found -3)." },
                { Text(highest: "6"), "highestEarnedLevel", "Must be between 1 and 5, the number of levels (found 6)." },

                // bestTimes as a whole
                { "{ \"version\": 1, \"highestEarnedLevel\": 2 }", "bestTimes", "The required field is missing." },
                { Text(bestTimes: "null"), "bestTimes", "The required field is null." },
                { Text(bestTimes: "[61.25]"), "bestTimes", "Must be an object holding one best time per finished level, but it is a list." },
                { Text(bestTimes: "61.25"), "bestTimes", "Must be an object holding one best time per finished level, but it is a number." },

                // which level a best time belongs to
                { Text(bestTimes: "{ \"0\": 40 }"), "bestTimes.0", "\"0\" is not a level number. Levels are written as 1 to 5." },
                { Text(bestTimes: "{ \"01\": 40 }"), "bestTimes.01", "\"01\" is not a level number." },
                { Text(bestTimes: "{ \"one\": 40 }"), "bestTimes.one", "\"one\" is not a level number." },
                { Text(bestTimes: "{ \"-1\": 40 }"), "bestTimes.-1", "\"-1\" is not a level number." },
                { Text(bestTimes: "{ \"+1\": 40 }"), "bestTimes.+1", "\"+1\" is not a level number." },
                { Text(bestTimes: "{ \" 1\": 40 }"), "bestTimes. 1", "\" 1\" is not a level number." },
                { Text(bestTimes: "{ \"1.0\": 40 }"), "bestTimes.1.0", "\"1.0\" is not a level number." },
                { Text(bestTimes: "{ \"\": 40 }"), "bestTimes.", "\"\" is not a level number." },
                { Text(bestTimes: "{ \"1234567890\": 40 }"), "bestTimes.1234567890", "\"1234567890\" is not a level number." },
                { Text(highest: "5", bestTimes: "{ \"6\": 40 }"), "bestTimes.6", "There is no level 6. Levels run from 1 to 5." },
                { Text(bestTimes: "{ \"1\": 40, \"1\": 39 }"), "bestTimes.1", "The level appears more than once." },
                { Text(bestTimes: "{ \"3\": 40 }"), "bestTimes.3", "Level 3 has a best time but highestEarnedLevel says only levels 1 to 2 have been earned." },

                // the time itself
                { Text(bestTimes: "{ \"1\": \"61.25\" }"), "bestTimes.1", "Must be a time in seconds, but it is text." },
                { Text(bestTimes: "{ \"1\": null }"), "bestTimes.1", "Must be a time in seconds, but it is null." },
                { Text(bestTimes: "{ \"1\": false }"), "bestTimes.1", "Must be a time in seconds, but it is true/false." },
                { Text(bestTimes: "{ \"1\": [61.25] }"), "bestTimes.1", "Must be a time in seconds, but it is a list." },
                { Text(bestTimes: "{ \"1\": { \"seconds\": 61.25 } }"), "bestTimes.1", "Must be a time in seconds, but it is an object." },
                { Text(bestTimes: "{ \"1\": 1e999 }"), "bestTimes.1", "Must be an ordinary number (found 1e999)." },
                { Text(bestTimes: "{ \"1\": 0 }"), "bestTimes.1", "Must be greater than 0 (found 0)." },
                { Text(bestTimes: "{ \"1\": -12.5 }"), "bestTimes.1", "Must be greater than 0 (found -12.5)." },
            };
        }
    }

    [Theory]
    [MemberData(nameof(TextThatFailsACheck))]
    public void Read_TextThatFailsACheck_NamesTheFieldAndTheReason(string json, string field, string reasonStart)
    {
        var ex = Assert.Throws<ProgressFormatException>(() => ProgressFormat.Read(json, Levels));

        Assert.Equal(field, ex.Field);
        Assert.StartsWith(reasonStart, ex.Reason);
        Assert.Equal($"{ex.Field}: {ex.Reason}", ex.Message);
    }

    [Fact]
    public void Read_ReportsTheFirstProblemOnly()
    {
        // The version, the highest level and a best time are all wrong.
        var ex = Assert.Throws<ProgressFormatException>(
            () => ProgressFormat.Read(Text(version: "7", highest: "0", bestTimes: "{ \"1\": -1 }"), Levels));

        Assert.Equal("version", ex.Field);
    }

    [Fact]
    public void Read_ALongFieldName_IsCutShortInTheMessage()
    {
        string name = new string('x', 200);

        var ex = Assert.Throws<ProgressFormatException>(
            () => ProgressFormat.Read(Text(bestTimes: "{ \"" + name + "\": 40 }"), Levels));

        Assert.Equal("bestTimes." + new string('x', 32) + "...", ex.Field);
        Assert.DoesNotContain(name, ex.Message);
    }

    [Fact]
    public void Read_NullText_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ProgressFormat.Read(null!, Levels));
    }

    // ----- writing

    [Fact]
    public void Write_ThenRead_GivesTheSameProgress()
    {
        var saved = new SavedProgress(
            4, new Dictionary<int, double> { [1] = 61.25, [2] = 1.0 / 3.0, [3] = 5400 / 60.0 });

        SavedProgress read = ProgressFormat.Read(ProgressFormat.Write(saved), Levels);

        Assert.Equal(saved.HighestEarnedLevel, read.HighestEarnedLevel);

        // Exactly equal, not just close: a time that changed on the way through the file could beat itself.
        Assert.Equal(saved.BestTimes, read.BestTimes);
    }

    [Fact]
    public void Write_UsesTheSameTextWhateverTheSystemLanguage()
    {
        var progress = new SavedProgress(2, new Dictionary<int, double> { [1] = 61.25 });
        string expected = ProgressFormat.Write(progress);

        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            // German writes 61,25. The file must not.
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            string written = ProgressFormat.Write(progress);

            Assert.Equal(expected, written);
            Assert.Contains("\"1\": 61.25", written);
            Assert.Equal(61.25, ProgressFormat.Read(written, Levels).BestTimeFor(1));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Write_UsesTheSameLineEndingsOnEverySystem()
    {
        string written = ProgressFormat.Write(new SavedProgress(2, new Dictionary<int, double> { [1] = 61.25 }));

        Assert.DoesNotContain("\r", written);
        Assert.EndsWith("}\n", written);
    }

    [Fact]
    public void Write_NullProgress_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ProgressFormat.Write(null!));
    }
}
