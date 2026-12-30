namespace Meridian.Services;

/// <summary>What went wrong, for whoever has to find out why: a small file beside the settings.</summary>
public static class Log
{
    private static readonly Lock Gate = new();
    private static string? s_last;

    public static void Write(string where, Exception error)
    {
        string line = $"{where}: {error.GetType().Name}: {error.Message}";
        lock (Gate)
        {
            // A reading that fails every second is written once.
            if (line == s_last)
            {
                return;
            }

            s_last = line;
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                string path = Path.Combine(Settings.Folder, "log.txt");
                if (new FileInfo(path) is { Exists: true, Length: > 256 * 1024 })
                {
                    File.Delete(path);
                }

                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}{error.StackTrace}{Environment.NewLine}");
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
