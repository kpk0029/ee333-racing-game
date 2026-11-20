namespace RacingGame.Controller.Persistence;

/// <summary>
/// A track file could not be used. Carries the file name, the field at fault and the reason,
/// so the view can show a message a level designer can act on.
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
    /// The field at fault, for example <c>cellSize</c>, <c>start.col</c> or <c>grid[3]</c>.
    /// <c>file</c> means the file itself could not be read and <c>json</c> means it is not valid JSON
    /// or holds text that cannot be read.
    /// </summary>
    public string Field { get; }

    /// <summary>What is wrong, as a sentence.</summary>
    public string Reason { get; }
}
