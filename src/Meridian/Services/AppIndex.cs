using System.Diagnostics;
using CushtyUI.Imaging;
using Meridian.Native;

namespace Meridian.Services;

/// <summary>An app as Windows lists it in Start: a desktop program or a store app alike.</summary>
public sealed class AppEntry(string id, string name, string? target)
{
    /// <summary>The app's user model id: what launches it, and what its windows carry.</summary>
    public string Id { get; } = id;

    public string Name { get; } = name;

    public string? Target { get; } = target;

    public ImageSource? Icon { get; set; }
}

/// <summary>Every app installed, read from the shell's Applications folder.</summary>
public sealed class AppIndex
{
    private const int IconSize = 64;
    private Dictionary<string, AppEntry> _byId = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, AppEntry> _byTarget = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<AppEntry> Apps { get; private set; } = [];

    public bool IsLoaded { get; private set; }

    public AppEntry? ById(string? id) => id != null && _byId.TryGetValue(id, out AppEntry? app) ? app : null;

    public AppEntry? ByTarget(string? path) => path != null && _byTarget.TryGetValue(path, out AppEntry? app) ? app : null;

    /// <summary>Puts a list read elsewhere (another thread) in place.</summary>
    public void Set(List<AppEntry> apps)
    {
        var byId = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
        var byTarget = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < apps.Count; i++)
        {
            // An app already known keeps its entry, and so its icon.
            if (_byId.TryGetValue(apps[i].Id, out AppEntry? known) && known.Name == apps[i].Name)
            {
                apps[i] = known;
            }

            byId.TryAdd(apps[i].Id, apps[i]);
            if (apps[i].Target is { } target)
            {
                byTarget.TryAdd(target, apps[i]);
            }
        }

        (Apps, _byId, _byTarget, IsLoaded) = (apps, byId, byTarget, true);
    }

    public static List<AppEntry> Read()
    {
        var apps = new List<AppEntry>();
        IShellItem2? folder = Ole.Item("shell:AppsFolder");
        Guid enumerate = new("94f60519-2850-4924-aa5a-d15e84868039");
        Guid iid = new("70629033-e363-4a28-a567-0db78006e6d7");
        if (folder == null || folder.BindToHandler(0, enumerate, iid, out nint pointer) < 0)
        {
            return apps;
        }

        IEnumShellItems items = Ole.Take<IEnumShellItems>(pointer)!;
        while (items.Next(1, out nint found, out uint count) == 0 && count == 1)
        {
            if (Ole.Take<IShellItem2>(found) is not { } item || item.GetDisplayName(0, out nint shown) < 0)
            {
                continue;
            }

            string? name = Ole.TakeText(shown);
            // The name to parse, relative to the folder: the app's id.
            string? id = item.GetDisplayName(0x80018001, out nint parsing) < 0 ? null : Ole.TakeText(parsing);
            string? target = item.GetString(Ole.LinkTarget, out nint link) < 0 ? null : Ole.TakeText(link);
            if (name is { Length: > 0 } && id is { Length: > 0 } && !IsNoise(name, id, target))
            {
                apps.Add(new AppEntry(id, name, target));
            }
        }

        apps.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return apps;
    }

    public static ImageSource? ReadIcon(AppEntry app) => Pictures.OfItem(Ole.Item("shell:AppsFolder\\" + app.Id), IconSize);

    public static ImageSource? ReadIcon(string path) => Pictures.OfItem(Ole.Item(path), IconSize);

    // Start menu folders are full of links to manuals, websites and uninstallers.
    private static bool IsNoise(string name, string id, string? target)
    {
        if (id.StartsWith("http", StringComparison.OrdinalIgnoreCase) || name.Contains("uninstall", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string? extension = target == null ? null : Path.GetExtension(target).ToLowerInvariant();
        return extension is ".url" or ".htm" or ".html" or ".chm" or ".pdf" or ".txt" or ".rtf" or ".hlp";
    }

    public static void Launch(string id, bool elevated = false) => Open("shell:AppsFolder\\" + id, elevated ? "runas" : null);

    /// <summary>Opens a file, a folder, an address or a settings page as Explorer would.</summary>
    public static void Open(string path, string? verb = null, string? arguments = null)
    {
        // What opens may come to the front, whichever process of the app shows its window.
        Win.AllowSetForegroundWindow(uint.MaxValue);
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var start = new ProcessStartInfo(path) { UseShellExecute = true, Arguments = arguments ?? "" };
                if (verb != null)
                {
                    start.Verb = verb;
                }

                Process.Start(start)?.Dispose();
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
            {
                // 1223: the person said no to the elevation prompt.
                if (error is not System.ComponentModel.Win32Exception { NativeErrorCode: 1223 })
                {
                    Shell.Current?.Notify("Couldn't open that", error.Message);
                }
            }
        });
    }
}
