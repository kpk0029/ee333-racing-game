namespace RacingGame.Controller.Persistence;

/// <summary>The progress file could not be written. The progress file already on disk, if any, is unchanged.</summary>
public sealed class ProgressSaveException : Exception
{
    /// <summary>Creates the exception. The message reads "file: reason".</summary>
    public ProgressSaveException(string fileName, string reason, Exception? innerException = null)
        : base($"{fileName}: {reason}", innerException)
    {
        FileName = fileName;
        Reason = reason;
    }

    /// <summary>The file name without its folder, for example <c>progress.json</c>.</summary>
    public string FileName { get; }

    /// <summary>What went wrong, as a sentence.</summary>
    public string Reason { get; }
}
