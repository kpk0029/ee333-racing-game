using System.Security;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// Tells a problem with a file or its folder (missing, locked, no permission, disk full) from
/// a mistake in the program. The track loader and the progress repository both use it.
/// </summary>
internal static class FileProblems
{
    /// <summary>The field reported when the file itself is the problem, not what is written in it.</summary>
    public const string FileField = "file";

    /// <summary>True for the exceptions the file system raises when a file cannot be opened, read, written or moved.</summary>
    public static bool IsFileProblem(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException or NotSupportedException;

    /// <summary>
    /// The operating system's own words for what went wrong, with the folder taken out of them.
    /// </summary>
    /// <remarks>
    /// Those messages name the full path ("Access to the path '/Users/…/progress.json' is
    /// denied."), the view may show a message to the player exactly as it is, and the folder is
    /// usually under the player's own name. The file's own name is enough to act on.
    /// </remarks>
    /// <param name="ex">The exception the file system raised.</param>
    /// <param name="filePath">The full path of the file that was being read or written.</param>
    public static string Describe(Exception ex, string filePath)
    {
        string message = ex.Message;

        // Either kind of separator, so a Windows path is handled the same way on any system.
        int cut = filePath.LastIndexOfAny(Separators);
        if (cut <= 0)
        {
            return message;
        }

        string folder = filePath.Substring(0, cut);
        if (folder.Length < 2 || folder[^1] == ':')
        {
            // The file sits at the top of a drive. There is no folder worth hiding.
            return message;
        }

        // ".../RacingGame/progress.json" becomes "progress.json", and so does any other file in that folder.
        message = message.Replace(filePath.Substring(0, cut + 1), string.Empty, StringComparison.Ordinal);

        // The folder named on its own becomes just its last part: "RacingGame".
        string folderName = folder.Substring(folder.LastIndexOfAny(Separators) + 1);
        return message.Replace(folder, folderName, StringComparison.Ordinal);
    }

    private static readonly char[] Separators = { '/', '\\' };
}
