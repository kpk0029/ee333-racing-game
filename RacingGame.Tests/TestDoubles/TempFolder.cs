using System.Text;

namespace RacingGame.Tests.TestDoubles;

/// <summary>A folder of its own for one test, deleted when the test ends.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        FullPath = Path.Combine(Path.GetTempPath(), "RacingGameTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(FullPath);
    }

    public string FullPath { get; }

    public string PathTo(params string[] parts)
    {
        return Path.Combine(FullPath, Path.Combine(parts));
    }

    /// <summary>Writes a text file as UTF-8 without a byte order mark and returns its path.</summary>
    public string Write(string fileName, string content)
    {
        string path = PathTo(fileName);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    /// <summary>Creates an empty file, in a subfolder if the parts name one, and returns its path.</summary>
    public string Touch(params string[] parts)
    {
        string path = PathTo(parts);
        string? folder = Path.GetDirectoryName(path);
        if (folder is null)
        {
            folder = FullPath;
        }

        Directory.CreateDirectory(folder);
        File.WriteAllBytes(path, Array.Empty<byte>());
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(FullPath, recursive: true);
        }
        catch (IOException)
        {
            // Leaving a temp folder behind must not fail a test.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
