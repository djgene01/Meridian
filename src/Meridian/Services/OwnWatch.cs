namespace Meridian.Services;

/// <summary>Says when a theme's or a widget's file came, went or changed.</summary>
public sealed class OwnWatch : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Timer _settle;

    public OwnWatch(Action changed)
    {
        _settle = new Timer(_ => changed(), null, Timeout.Infinite, Timeout.Infinite);
        foreach (string folder in (string[])[OwnThemes.Folder, Widget.Folder])
        {
            try
            {
                Directory.CreateDirectory(folder);
                var watcher = new FileSystemWatcher(folder, "*.json") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
                watcher.Created += Settle;
                watcher.Changed += Settle;
                watcher.Deleted += Settle;
                watcher.Renamed += Settle;
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Log.Write("Watching " + Path.GetFileName(folder), error);
            }
        }
    }

    private void Settle(object? sender, FileSystemEventArgs change) => _settle.Change(250, Timeout.Infinite);

    public void Dispose()
    {
        foreach (FileSystemWatcher watcher in _watchers)
        {
            watcher.Dispose();
        }

        _settle.Dispose();
    }
}
