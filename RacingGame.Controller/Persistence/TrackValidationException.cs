namespace RacingGame.Controller.Persistence;

/// <summary>
/// Invalid track file, with the file name, field and reason.
/// </summary>
public sealed class TrackValidationException : Exception
{
    /// <summary>Creates the exception. The message reads "file: field: reason".</summary>
    public TrackValidationException(string fileName, string field, string reason, Exception? innerException = null)
        : base($"{fileName}: {field}: {reason}", innerException)
    {
        FileName = fileName;
        Field = field;
        Reason = reason;
    }

    /// <summary>The file name without its folder, for example <c>level1.json</c>.</summary>
    public string FileName { get; }

    /// <summary>
    /// Bad field, e.g. <c>cellSize</c> or <c>grid[3]</c>. <c>file</c> = couldn't read it,
    /// <c>json</c> = invalid JSON.
    /// </summary>
    public string Field { get; }

    /// <summary>What is wrong, as a sentence.</summary>
    public string Reason { get; }
}
