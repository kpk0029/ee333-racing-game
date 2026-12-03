using System.Text;

namespace RacingGame.Controller.Persistence;

/// <summary>Saves and loads player progress (best times, unlocks).</summary>
/// <remarks>
/// <para>Saves write to a temp file and then replace the real one, so a crash can't corrupt it.</para>
/// <para>
/// Load never throws for file problems. Invalid files are moved to <c>progress.json.bak</c>
/// and progress resets. Unreadable files (locked, no permission) are left alone.
/// </para>
/// <para>Stateless.</para>
/// </remarks>
public sealed class ProgressRepository
{
    /// <summary>Progress file name.</summary>
    public const string DefaultFileName = "progress.json";

    /// <summary>Folder name under app data.</summary>
    public const string AppFolderName = "RacingGame";

    /// <summary>Suffix for a set-aside bad file.</summary>
    public const string BackupSuffix = ".bak";

    /// <summary>Max file size to read (64 KiB; real files are a few hundred bytes).</summary>
    public const long MaxFileBytes = 64 * 1024;

    /// <summary>Field name used when the problem is the file itself.</summary>
    public const string FileField = FileProblems.FileField;

    private const string TempSuffix = ".tmp";

    private readonly int _levelCount;

    /// <param name="filePath">Progress file path (may not exist yet).</param>
    /// <param name="levelCount">Number of levels.</param>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is blank or not a file name.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="levelCount"/> is below 1.</exception>
    public ProgressRepository(string filePath, int levelCount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentOutOfRangeException.ThrowIfLessThan(levelCount, 1);

        FilePath = Path.GetFullPath(filePath);
        FileName = Path.GetFileName(FilePath);
        if (FileName.Length == 0)
        {
            throw new ArgumentException("The path must name a file, not a folder.", nameof(filePath));
        }

        _levelCount = levelCount;
    }

    /// <summary>
    /// Default path: <c>RacingGame/progress.json</c> under <c>%APPDATA%</c> (Windows) or
    /// <c>~/Library/Application Support</c> (Mac).
    /// </summary>
    public static string DefaultFilePath
    {
        get
        {
            string appData = Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrWhiteSpace(appData))
            {
                // No app data folder, fall back to the exe folder.
                appData = AppContext.BaseDirectory;
            }

            return Path.Combine(appData, AppFolderName, DefaultFileName);
        }
    }

    /// <summary>Full path.</summary>
    public string FilePath { get; }

    /// <summary>File name only, for messages.</summary>
    public string FileName { get; }

    /// <summary>Backup path for a bad file (only the latest is kept).</summary>
    public string BackupPath
    {
        get { return FilePath + BackupSuffix; }
    }

    private string TempPath
    {
        get { return FilePath + TempSuffix; }
    }

    /// <summary>
    /// Loads progress. Doesn't throw for file problems: missing = new player, invalid = set
    /// aside, unreadable = left alone. Check the result.
    /// </summary>
    public ProgressLoadResult Load()
    {
        // A directory with this name counts as no file.
        if (!File.Exists(FilePath))
        {
            return new ProgressLoadResult(SavedProgress.Fresh, ProgressLoadOutcome.NoFile);
        }

        try
        {
            string? json = ReadText();
            if (json is null)
            {
                return new ProgressLoadResult(SavedProgress.Fresh, ProgressLoadOutcome.NoFile);
            }

            SavedProgress progress = ProgressFormat.Read(json, _levelCount);
            return new ProgressLoadResult(progress, ProgressLoadOutcome.Loaded);
        }
        catch (ProgressFormatException ex)
        {
            // Invalid contents; file is closed now so it can be moved.
            string? backupFileName = null;
            if (TrySetAside())
            {
                backupFileName = Path.GetFileName(BackupPath);
            }

            return new ProgressLoadResult(SavedProgress.Fresh, ProgressLoadOutcome.Reset)
            {
                Problem = $"{FileName}: {ex.Field}: {ex.Reason}",
                BackupFileName = backupFileName,
            };
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            // Couldn't read it, but it might be fine (e.g. temporarily locked). Don't move it,
            // and the caller shouldn't save over it.
            return new ProgressLoadResult(SavedProgress.Fresh, ProgressLoadOutcome.Unreadable)
            {
                Problem = $"{FileName}: {FileField}: The file could not be read. {FileProblems.Describe(ex, FilePath)}",
            };
        }
    }

    /// <summary>Writes the progress file, creating the folder if needed.</summary>
    /// <exception cref="ArgumentException">Progress references a level that doesn't exist.</exception>
    /// <exception cref="ProgressSaveException">Write failed; existing file is unchanged.</exception>
    public void Save(SavedProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);

        // Best times can't go past the highest level, so this covers them too.
        if (progress.HighestEarnedLevel > _levelCount)
        {
            throw new ArgumentException(
                $"Level {progress.HighestEarnedLevel} is marked as earned but the game has {_levelCount} levels.",
                nameof(progress));
        }

        byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(progress.ToJson());
        string tempPath = TempPath;
        try
        {
            string? folder = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);

                // Flush to disk before replacing the old file.
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, FilePath, overwrite: true);
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            TryDelete(tempPath);
            throw new ProgressSaveException(
                FileName, "The file could not be saved. " + FileProblems.Describe(ex, FilePath), ex);
        }
    }

    /// <summary>File text, or null if it was deleted before opening.</summary>
    /// <exception cref="ProgressFormatException">File is too large.</exception>
    /// <exception cref="IOException">Couldn't open or read the file.</exception>
    private string? ReadText()
    {
        try
        {
            using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaxFileBytes)
            {
                throw new ProgressFormatException(
                    FileField,
                    $"The file is {stream.Length} bytes; a progress file can be at most {MaxFileBytes} bytes.");
            }

            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
        {
            return null;
        }
    }

    private bool TrySetAside()
    {
        try
        {
            File.Move(FilePath, BackupPath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            // Leftover temp file is fine, next save overwrites it.
        }
    }
}
