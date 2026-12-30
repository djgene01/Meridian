using Meridian.Native;
using Microsoft.Win32;

namespace Meridian.Services;

public enum WallpaperFrom
{
    /// <summary>One that Meridian draws.</summary>
    Drawn,

    /// <summary>The picture Windows has.</summary>
    Windows,
    Picture,

    /// <summary>A folder of pictures, one after the other.</summary>
    Folder,
}

public enum WallpaperFit
{
    Fill,
    Fit,
    Stretch,
    Centre,
    Tile,
}

/// <summary>What is behind the icons. Every theme keeps its own.</summary>
public sealed class Wallpaper
{
    public WallpaperFrom From { get; set; }

    /// <summary>One of <see cref="Ui.Drawings.Names"/>; null for the theme's own.</summary>
    public int? Drawing { get; set; }

    public string? Picture { get; set; }

    /// <summary>A picture of its own for a screen, by the screen's name.</summary>
    public Dictionary<string, string> Screens { get; set; } = [];

    public string? Folder { get; set; }

    public int Minutes { get; set; } = 30;

    public WallpaperFit Fit { get; set; }

    /// <summary>Whether a picture is drawn again in the theme's colours; null for what suits the theme.</summary>
    public bool? InColours { get; set; }
}

/// <summary>Finds the picture a screen shows.</summary>
public static class Wallpapers
{
    /// <summary>The picture Windows has on its desktop, or null when it has a plain colour.</summary>
    public static string? OfWindows()
    {
        using RegistryKey? desktop = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
        string? path = desktop?.GetValue("WallPaper") as string;
        if (path is { Length: > 0 } && File.Exists(path))
        {
            return path;
        }

        // What Windows made of it, when the picture itself is gone. The file has no extension; it is a JPEG or a PNG.
        string kept = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
        return path is { Length: > 0 } && File.Exists(kept) ? kept : null;
    }

    /// <summary>The pictures of a folder in an order that is mixed, and the same until the folder changes.</summary>
    public static List<string> In(string folder)
    {
        List<string> found = [];
        try
        {
            found = [.. Directory.EnumerateFiles(folder).Where(Desk.IsPicture)];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return found;
        }

        found.Sort(static (a, b) => Mix(a).CompareTo(Mix(b)));
        return found;
    }

    private static uint Mix(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text)
        {
            hash = (hash ^ c) * 16777619;
        }

        return hash;
    }
}
