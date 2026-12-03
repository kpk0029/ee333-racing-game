using System.Security;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// Helpers for telling file system errors apart from bugs. Used by the track loader and
/// progress repository.
/// </summary>
internal static class FileProblems
{
    /// <summary>Field name used when the problem is the file itself.</summary>
    public const string FileField = "file";

    /// <summary>True for file system I/O exceptions.</summary>
    public static bool IsFileProblem(Exception ex)
    {
        return ex is IOException
            || ex is UnauthorizedAccessException
            || ex is SecurityException
            || ex is NotSupportedException;
    }

    /// <summary>
    /// OS error message with the folder path stripped out.
    /// </summary>
    /// <remarks>
    /// These messages include the full path (often with the user's name), and the view
    /// shows them as-is, so only keep the file name.
    /// </remarks>
    /// <param name="ex">File system exception.</param>
    /// <param name="filePath">Full path of the file.</param>
    public static string Describe(Exception ex, string filePath)
    {
        string message = ex.Message;

        // Handle both separators so Windows paths work anywhere.
        int cut = filePath.LastIndexOfAny(Separators);
        if (cut <= 0)
        {
            return message;
        }

        string folder = filePath.Substring(0, cut);
        if (folder.Length < 2 || folder[folder.Length - 1] == ':')
        {
            // File is at the drive root, nothing to strip.
            return message;
        }

        // ".../RacingGame/progress.json" -> "progress.json".
        message = message.Replace(filePath.Substring(0, cut + 1), string.Empty, StringComparison.Ordinal);

        // Bare folder path -> "RacingGame".
        string folderName = folder.Substring(folder.LastIndexOfAny(Separators) + 1);
        return message.Replace(folder, folderName, StringComparison.Ordinal);
    }

    private static readonly char[] Separators = { '/', '\\' };
}
