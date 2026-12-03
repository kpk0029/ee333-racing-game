using System.Text;
using RacingGame.Controller.Persistence;
using RacingGame.Tests.TestDoubles;

namespace RacingGame.Tests.Persistence;

/// <summary>
/// Reading the progress file. Whatever state the file is in, loading gives the game progress
/// to start with and never throws.
/// </summary>
public sealed class ProgressRepositoryLoadTests : IDisposable
{
    private const int Levels = 5;

    private const string ValidText = """
        {
          "version": 1,
          "highestEarnedLevel": 3,
          "bestTimes": {
            "1": 61.25,
            "2": 48.5
          }
        }
        """;

    private readonly TempFolder _folder = new TempFolder();

    private string ProgressPath
    {
        get { return _folder.PathTo("progress.json"); }
    }

    private string BackupPath
    {
        get { return _folder.PathTo("progress.json.bak"); }
    }

    public void Dispose()
    {
        _folder.Dispose();
    }

    private ProgressRepository Repository()
    {
        return new ProgressRepository(ProgressPath, Levels);
    }

    private string[] FilesInTheFolder()
    {
        return Directory.EnumerateFileSystemEntries(_folder.FullPath).Select(path => Path.GetFileName(path)).Order().ToArray();
    }

    // ----- no file

    [Fact]
    public void Load_NoFile_IsANewPlayer()
    {
        ProgressLoadResult result = Repository().Load();

        Assert.Equal(ProgressLoadOutcome.NoFile, result.Outcome);
        Assert.Same(SavedProgress.Fresh, result.Progress);
        Assert.Null(result.Problem);
        Assert.Null(result.BackupFileName);
        Assert.Empty(FilesInTheFolder());
    }

    [Fact]
    public void Load_FolderThatDoesNotExist_IsANewPlayerAndCreatesNothing()
    {
        var repository = new ProgressRepository(_folder.PathTo("saves", "deeper", "progress.json"), Levels);

        ProgressLoadResult result = repository.Load();

        Assert.Equal(ProgressLoadOutcome.NoFile, result.Outcome);
        Assert.False(Directory.Exists(_folder.PathTo("saves")));
    }

    [Fact]
    public void Load_AFolderWhereTheFileShouldBe_IsTreatedAsNoFile()
    {
        Directory.CreateDirectory(ProgressPath);

        ProgressLoadResult result = Repository().Load();

        Assert.Equal(ProgressLoadOutcome.NoFile, result.Outcome);
        Assert.True(Directory.Exists(ProgressPath));
        Assert.False(File.Exists(BackupPath));
    }

    // ----- a file that can be used

    [Fact]
    public void Load_ValidFile_GivesTheSavedProgress()
    {
        _folder.Write("progress.json", ValidText);

        ProgressLoadResult result = Repository().Load();

        Assert.Equal(ProgressLoadOutcome.Loaded, result.Outcome);
        Assert.Equal(3, result.Progress.HighestEarnedLevel);
        Assert.Equal(2, result.Progress.BestTimes.Count);
        Assert.Equal(61.25, result.Progress.BestTimeFor(1));
        Assert.Equal(48.5, result.Progress.BestTimeFor(2));
        Assert.Null(result.Problem);
        Assert.Null(result.BackupFileName);
    }

    [Fact]
    public void Load_ValidFile_LeavesItAsItWas()
    {
        _folder.Write("progress.json", ValidText);

        Repository().Load();

        Assert.Equal(new[] { "progress.json" }, FilesInTheFolder());
        Assert.Equal(ValidText, File.ReadAllText(ProgressPath));
    }

    [Fact]
    public void Load_FileSavedWithAByteOrderMark_IsRead()
    {
        // What some Windows editors add when a file is saved by hand.
        File.WriteAllText(ProgressPath, ValidText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        ProgressLoadResult result = Repository().Load();

        Assert.Equal(ProgressLoadOutcome.Loaded, result.Outcome);
        Assert.Equal(3, result.Progress.HighestEarnedLevel);
    }

    [Fact]
    public void Load_FileOfExactlyTheSizeLimit_IsRead()
    {
        // Spaces after the closing brace are still valid JSON, so only the size is in question.
        _folder.Write("progress.json", ValidText.PadRight((int)ProgressRepository.MaxFileBytes));
        Assert.Equal(ProgressRepository.MaxFileBytes, new FileInfo(ProgressPath).Length);

        ProgressLoadResult result = Repository().Load();

        Assert.Equal(ProgressLoadOutcome.Loaded, result.Outcome);
    }

    // ----- a file that cannot be used

    [Theory]
    [InlineData("", "json")]
    [InlineData("this is not a progress file", "json")]
    [InlineData("{ \"version\": 1, \"highestEarnedLevel\": 3, \"bestTi", "json")]
    [InlineData("[1, 2, 3]", "json")]
    [InlineData("{ \"highestEarnedLevel\": 3, \"bestTimes\": {} }", "version")]
    [InlineData("{ \"version\": 2, \"highestEarnedLevel\": 3, \"bestTimes\": {} }", "version")]
    [InlineData("{ \"version\": 1, \"highestEarnedLevel\": 9, \"bestTimes\": {} }", "highestEarnedLevel")]
    [InlineData("{ \"version\": 1, \"highestEarnedLevel\": 3, \"bestTimes\": { \"1\": -4 } }", "bestTimes.1")]
    public void Load_UnusableFile_IsSetAsideAndProgressStartsAgain(string text, string field)
    {
        _folder.Write("progress.json", text);

        ProgressLoadResult result = Repository().Load();

        Assert.Equal(ProgressLoadOutcome.Reset, result.Outcome);
        Assert.Same(SavedProgress.Fresh, result.Progress);
        Assert.StartsWith($"progress.json: {field}: ", result.Problem);
        Assert.Equal("progress.json.bak", result.BackupFileName);

        // The file was moved, not copied or deleted: nothing the player had is thrown away.
        Assert.Equal(new[] { "progress.json.bak" }, FilesInTheFolder());
        Assert.Equal(text, File.ReadAllText(BackupPath));
    }

    [Fact]
    public void Load_UnusableFile_ReplacesAnOlderBackup()
    {
        _folder.Write("progress.json.bak", "the file set aside last time");
        _folder.Write("progress.json", "the file being set aside now");

        ProgressLoadResult result = Repository().Load();

        Assert.Equal("progress.json.bak", result.BackupFileName);
        Assert.Equal("the file being set aside now", File.ReadAllText(BackupPath));
    }

    [Fact]
    public void Load_AfterAnUnusableFileWasSetAside_FindsNoFile()
    {
        _folder.Write("progress.json", "not json");
        ProgressRepository repository = Repository();
        Assert.Equal(ProgressLoadOutcome.Reset, repository.Load().Outcome);

        ProgressLoadResult second = repository.Load();

        Assert.Equal(ProgressLoadOutcome.NoFile, second.Outcome);
        Assert.Null(second.Problem);
        Assert.True(File.Exists(BackupPath));
    }

    [Fact]
    public void Load_FileOverTheSizeLimit_IsRefusedForItsSize()
    {
        // Valid JSON, one byte too long: it would load if the size were not checked first.
        _folder.Write("progress.json", ValidText.PadRight((int)ProgressRepository.MaxFileBytes + 1));

        ProgressLoadResult result = Repository().Load();

        Assert.Equal(ProgressLoadOutcome.Reset, result.Outcome);
        Assert.Equal(
            "progress.json: file: The file is 65537 bytes; a progress file can be at most 65536 bytes.",
            result.Problem);
        Assert.Equal("progress.json.bak", result.BackupFileName);
    }

    // ----- a file that cannot be read at all

    [Fact]
    public void Load_FileThatCannotBeOpened_IsLeftAloneAndSaysWhy()
    {
        _folder.Write("progress.json", ValidText);

        ProgressLoadResult result;
        using (new FileStream(ProgressPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            // Another program has the file open and is not sharing it.
            result = Repository().Load();
        }

        // Not being able to read a file says nothing about what is in it.
        Assert.Equal(ProgressLoadOutcome.Unreadable, result.Outcome);
        Assert.Same(SavedProgress.Fresh, result.Progress);
        Assert.StartsWith("progress.json: file: The file could not be read. ", result.Problem);
        Assert.Null(result.BackupFileName);

        // Nothing was moved or changed, so the progress is all still there the next time.
        Assert.Equal(new[] { "progress.json" }, FilesInTheFolder());
        Assert.Equal(ValidText, File.ReadAllText(ProgressPath));
        Assert.Equal(ProgressLoadOutcome.Loaded, Repository().Load().Outcome);
    }

    [Fact]
    public void Load_FileThatCannotBeOpened_DoesNotSayWhichFolderItIsIn()
    {
        _folder.Write("progress.json", ValidText);

        ProgressLoadResult result;
        using (new FileStream(ProgressPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            result = Repository().Load();
        }

        // The view may show this to the player as it is, and the folder is under the player's own name.
        Assert.DoesNotContain(_folder.FullPath, result.Problem);
    }

    [Fact]
    public void Load_UnusableFileThatCannotBeSetAside_StillStartsAgain()
    {
        // A folder with something in it sits where the backup would go, so the move fails.
        _folder.Touch("progress.json.bak", "in-the-way.txt");
        _folder.Write("progress.json", "not json");

        ProgressLoadResult result = Repository().Load();

        Assert.Equal(ProgressLoadOutcome.Reset, result.Outcome);
        Assert.Same(SavedProgress.Fresh, result.Progress);
        Assert.StartsWith("progress.json: json: ", result.Problem);
        Assert.Null(result.BackupFileName);
        Assert.Equal("not json", File.ReadAllText(ProgressPath));
        Assert.True(File.Exists(Path.Combine(BackupPath, "in-the-way.txt")));
    }
}
