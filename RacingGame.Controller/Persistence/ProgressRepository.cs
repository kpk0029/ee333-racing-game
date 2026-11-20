using System.Text;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// Keeps the player's progress in a file, so best times and unlocked levels are still there
/// the next time the game is opened.
/// </summary>
/// <remarks>
/// <para>
/// Saving cannot damage what is already saved: the new text is written to a temporary file
/// beside the real one and then moved over it in one step. If the game closes or the computer
/// loses power part-way, the old file is still whole.
/// </para>
/// <para>
/// Loading never stops the game. A file that was read and fails a check is kept under the
/// name <c>progress.json.bak</c> and the player starts again from level 1. A file that could
/// not be opened or read at all (locked by another program, permission refused) is left
/// exactly as it is, because nothing is known about what it holds. Either way the result
/// says what was wrong so the player can be told.
/// </para>
/// <para>A repository holds no state between calls.</para>
/// </remarks>
public sealed class ProgressRepository
{
    /// <summary>The progress file's name.</summary>
    public const string DefaultFileName = "progress.json";

    /// <summary>The game's own folder inside the user's application-data folder.</summary>
    public const string AppFolderName = "RacingGame";

    /// <summary>Added to the file name when an unusable progress file is set aside.</summary>
    public const string BackupSuffix = ".bak";

    /// <summary>Largest progress file that will be read: 64 KiB. A real one is a few hundred bytes.</summary>
    public const long MaxFileBytes = 64 * 1024;

    /// <summary>The field reported in <see cref="ProgressLoadResult.Problem"/> when the file itself is the problem.</summary>
    public const string FileField = FileProblems.FileField;

    private const string TempSuffix = ".tmp";

    private readonly int _levelCount;

    /// <summary>Creates a repository for one progress file. Nothing is read or written yet.</summary>
    /// <param name="filePath">Where the progress file is, or will be once something is saved.</param>
    /// <param name="levelCount">How many levels the game has.</param>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is blank or does not name a file.</exception>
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
    /// Where the game keeps its progress unless told otherwise: <c>RacingGame/progress.json</c>
    /// in the user's application-data folder. That is <c>%APPDATA%</c> on Windows and
    /// <c>~/Library/Application Support</c> on a Mac.
    /// </summary>
    public static string DefaultFilePath
    {
        get
        {
            string appData = Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrWhiteSpace(appData))
            {
                // No application-data folder on this system: keep the file beside the program.
                appData = AppContext.BaseDirectory;
            }

            return Path.Combine(appData, AppFolderName, DefaultFileName);
        }
    }

    /// <summary>The full path of the progress file.</summary>
    public string FilePath { get; }

    /// <summary>The file name without its folder, for messages.</summary>
    public string FileName { get; }

    /// <summary>Where an unusable progress file is moved to. Only the latest one is kept.</summary>
    public string BackupPath => FilePath + BackupSuffix;

    private string TempPath => FilePath + TempSuffix;

    /// <summary>
    /// Reads the progress file. Problems with the file are never thrown: a missing file means a
    /// new player, one that was read and fails a check is set aside, and one that could not be
    /// read at all is left alone. The result says which.
    /// </summary>
    public ProgressLoadResult Load()
    {
        // Also false for a folder of that name, which is treated as no file at all.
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
            // The content was read and failed a check. The file is closed by now, so it can be moved.
            bool setAside = TrySetAside();
            return new ProgressLoadResult(SavedProgress.Fresh, ProgressLoadOutcome.Reset)
            {
                Problem = $"{FileName}: {ex.Field}: {ex.Reason}",
                BackupFileName = setAside ? Path.GetFileName(BackupPath) : null,
            };
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            // The file could not be opened or read. That says nothing about what is in it: it
            // may be perfectly good and only locked for a moment. So it is neither moved nor
            // judged, and the caller must not save over it.
            return new ProgressLoadResult(SavedProgress.Fresh, ProgressLoadOutcome.Unreadable)
            {
                Problem = $"{FileName}: {FileField}: The file could not be read. {FileProblems.Describe(ex, FilePath)}",
            };
        }
    }

    /// <summary>
    /// Writes the progress file, replacing the one that is there. The folder is created if needed.
    /// </summary>
    /// <exception cref="ArgumentException">The progress names a level the game does not have.</exception>
    /// <exception cref="ProgressSaveException">
    /// The file could not be written. The progress file already on disk, if any, is unchanged.
    /// </exception>
    public void Save(SavedProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);

        // Best times only exist for levels up to the highest one earned, so this one check covers them too.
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

                // Onto the disk itself, not just into the system's cache, before the old file is replaced.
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

    /// <summary>The text of the file, or null if it vanished between being found and being opened.</summary>
    /// <exception cref="ProgressFormatException">The file is larger than a progress file can be.</exception>
    /// <exception cref="IOException">The file could not be opened or read. Other file-system exceptions are possible too.</exception>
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
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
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
            // A leftover temporary file is harmless: the next save writes over it.
        }
    }
}
