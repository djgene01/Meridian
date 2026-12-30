using CushtyUI.Imaging;
using Meridian.Native;
using Microsoft.Win32;

namespace Meridian.Services;

/// <summary>Where an icon stands: which screen, and which cell of its grid.</summary>
public sealed record DeskPlace(string Screen, int Column, int Row);

public enum DeskKind
{
    /// <summary>One of Windows' own: this PC, the Recycle Bin. It opens, and that is all.</summary>
    Place,
    Bin,
    Folder,
    Link,
    Picture,
    File,
}

/// <summary>Something on the desktop.</summary>
public sealed class DeskItem
{
    public required long Id { get; init; }

    /// <summary>Its path, or the shell's name for one of Windows' own.</summary>
    public required string Path { get; init; }

    /// <summary>As Windows shows it, with or without its extension.</summary>
    public required string Name { get; init; }

    public required DeskKind Kind { get; init; }

    public DateTime Changed { get; init; }

    public ImageSource? Icon { get; set; }

    public bool IsReal => Kind is not (DeskKind.Place or DeskKind.Bin);

    /// <summary>The end of the file's name that isn't shown, which a new name gets back.</summary>
    public string HiddenEnd
    {
        get
        {
            string real = System.IO.Path.GetFileName(Path);
            return real.Length > Name.Length && real.StartsWith(Name, StringComparison.OrdinalIgnoreCase) ? real[Name.Length..] : "";
        }
    }
}

/// <summary>What is on the desktop: the person's own folder and the one every user of the computer shares.</summary>
public static class Desk
{
    public const string Bin = "::{645FF040-5081-101B-9F08-00AA002F954E}";

    // The shell's own places, and whether Windows shows each unless told otherwise.
    private static readonly (string Name, bool Shows)[] s_places =
    [
        ("{645FF040-5081-101B-9F08-00AA002F954E}", true),
        ("{20D04FE0-3AEA-1069-A2D8-08002B30309D}", false),
        ("{59031A47-3F72-44A7-89C5-5595FE6B30EE}", false),
        ("{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}", false),
        ("{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}", false),
    ];

    private static readonly string[] s_pictures = [".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif", ".tga", ".qoi"];

    public static string Own { get; } = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public static string Shared { get; } = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

    public static bool IsPicture(string path) => s_pictures.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>Everything Windows would show there. Slow enough to belong on another thread.</summary>
    public static List<(string Path, string Name, DeskKind Kind, DateTime Changed)> Read()
    {
        var found = new List<(string, string, DeskKind, DateTime)>();
        using RegistryKey? hidden = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel");
        foreach ((string id, bool shows) in s_places)
        {
            bool shown = hidden?.GetValue(id) is int hides ? hides == 0 : shows;
            if (shown && NameOf("::" + id) is { } name)
            {
                found.Add(("::" + id, name, "::" + id == Bin ? DeskKind.Bin : DeskKind.Place, default));
            }
        }

        foreach (string folder in (string[])[Own, Shared])
        {
            if (folder.Length == 0 || !Directory.Exists(folder))
            {
                continue;
            }

            foreach (FileSystemInfo file in new DirectoryInfo(folder).EnumerateFileSystemInfos())
            {
                if ((file.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                {
                    found.Add((file.FullName, NameOf(file.FullName) ?? file.Name, KindOf(file), file.LastWriteTime));
                }
            }
        }

        return found;
    }

    public static DeskKind KindOf(FileSystemInfo file)
    {
        if (file is DirectoryInfo)
        {
            return DeskKind.Folder;
        }

        return file.Extension.ToLowerInvariant() is ".lnk" or ".url" ? DeskKind.Link
            : IsPicture(file.Name) ? DeskKind.Picture : DeskKind.File;
    }

    private static string? NameOf(string path) =>
        Ole.Item(Shell_(path)) is { } item && item.GetDisplayName(0, out nint shown) >= 0 ? Ole.TakeText(shown) : null;

    // A place of the shell's own is asked for by its name there.
    private static string Shell_(string path) => path.StartsWith("::", StringComparison.Ordinal) ? "shell:" + path : path;

    /// <summary>The item's icon; a picture's is the picture itself, as Windows has it.</summary>
    public static ImageSource? ReadIcon(string path, DeskKind kind) =>
        Pictures.OfItem(Ole.Item(Shell_(path)), 96, thumbnail: kind == DeskKind.Picture);

    /// <summary>What opens it.</summary>
    public static string Opens(DeskItem item) => Shell_(item.Path);
}

/// <summary>Tells when either desktop folder changes, once it has settled.</summary>
public sealed class DeskWatch : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Timer _settle;

    public DeskWatch(Action changed)
    {
        _settle = new Timer(_ => changed(), null, Timeout.Infinite, Timeout.Infinite);
        foreach (string folder in (string[])[Desk.Own, Desk.Shared])
        {
            if (folder.Length == 0 || !Directory.Exists(folder))
            {
                continue;
            }

            var watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName };
            // A copy arrives as many changes: they are read once, a moment after the last.
            watcher.Created += (_, _) => Settle();
            watcher.Deleted += (_, _) => Settle();
            watcher.Renamed += (_, _) => Settle();
            watcher.Error += (_, _) => Settle();
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }
    }

    private void Settle() => _settle.Change(250, Timeout.Infinite);

    public void Dispose()
    {
        foreach (FileSystemWatcher watcher in _watchers)
        {
            watcher.Dispose();
        }

        _settle.Dispose();
    }
}
