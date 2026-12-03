using RacingGame.Controller.Persistence;

namespace RacingGame.Tests.Persistence;

/// <summary>
/// The operating system's message for a file problem names the full path. Before it goes into
/// a message the player may see, the folder is taken out.
/// </summary>
public class FileProblemsTests
{
    private static string Describe(string message, string filePath)
    {
        return FileProblems.Describe(new IOException(message), filePath);
    }

    [Theory]
    [InlineData(
        "/Users/kpk/Library/Application Support/RacingGame/progress.json",
        "Access to the path '/Users/kpk/Library/Application Support/RacingGame/progress.json' is denied.",
        "Access to the path 'progress.json' is denied.")]
    [InlineData(
        @"C:\Users\kpk\AppData\Roaming\RacingGame\progress.json",
        @"The process cannot access the file 'C:\Users\kpk\AppData\Roaming\RacingGame\progress.json' because it is being used by another process.",
        "The process cannot access the file 'progress.json' because it is being used by another process.")]
    public void Describe_TakesTheFolderOutOfTheFilesOwnPath(string filePath, string message, string expected)
    {
        Assert.Equal(expected, Describe(message, filePath));
    }

    [Fact]
    public void Describe_AlsoShortensAnotherFileInTheSameFolder()
    {
        // The temporary file a save writes first sits beside the real one.
        Assert.Equal(
            "No space left on device : 'progress.json.tmp'",
            Describe("No space left on device : '/home/kpk/saves/progress.json.tmp'", "/home/kpk/saves/progress.json"));
    }

    [Fact]
    public void Describe_NamesTheFolderItselfByItsLastPartOnly()
    {
        Assert.Equal(
            "Could not find a part of the path 'saves'.",
            Describe("Could not find a part of the path '/home/kpk/saves'.", "/home/kpk/saves/progress.json"));
    }

    [Theory]
    [InlineData("The disk is full.", "/home/kpk/saves/progress.json")]
    [InlineData("Access to the path '/somewhere/else/file.txt' is denied.", "/home/kpk/saves/progress.json")]
    public void Describe_LeavesAMessageWithoutThePathAsItIs(string message, string filePath)
    {
        Assert.Equal(message, Describe(message, filePath));
    }

    [Theory]
    [InlineData("progress.json")]
    [InlineData("/progress.json")]
    [InlineData(@"C:\progress.json")]
    public void Describe_AFileWithNoFolderWorthHiding_LeavesTheMessageAsItIs(string filePath)
    {
        string message = $"Access to the path '{filePath}' is denied. Check / and C:\\ too.";

        Assert.Equal(message, Describe(message, filePath));
    }

    [Theory]
    [InlineData(typeof(IOException), true)]
    [InlineData(typeof(FileNotFoundException), true)]
    [InlineData(typeof(UnauthorizedAccessException), true)]
    [InlineData(typeof(System.Security.SecurityException), true)]
    [InlineData(typeof(NotSupportedException), true)]
    [InlineData(typeof(InvalidOperationException), false)]
    [InlineData(typeof(ArgumentException), false)]
    public void IsFileProblem_IsTrueOnlyForWhatTheFileSystemRaises(Type exceptionType, bool expected)
    {
        var ex = (Exception)Activator.CreateInstance(exceptionType)!;

        Assert.Equal(expected, FileProblems.IsFileProblem(ex));
    }
}
