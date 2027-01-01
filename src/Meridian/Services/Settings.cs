using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meridian.Services;

public enum LookMode
{
    FollowWindows,
    Light,
    Dark,
}

/// <summary>What the person chose, kept in a file of the shell's own.</summary>
public sealed class Settings
{
    /// <summary>The id of one of <see cref="Ui.Skins"/>.</summary>
    public string Theme { get; set; } = "meridian";

    /// <summary>The layout of the start menu; null for the theme's own.</summary>
    public Ui.StartStyle? StartMenu { get; set; }

    /// <summary>The start button chosen over the theme's; null for the theme's own.</summary>
    public string? StartButton { get; set; }

    /// <summary>The word on the start button, where the person wrote one.</summary>
    public string? StartLabel { get; set; }

    /// <summary>The chosen picture is three frames from top to bottom: rest, hover, pressed.</summary>
    public bool StartPictureStrip { get; set; }

    /// <summary>The pinned apps whose tile is the wide one, in the menu that has tiles.</summary>
    public List<string>? WideTiles { get; set; }

    public LookMode Look { get; set; } = LookMode.FollowWindows;

    public int Accent { get; set; }

    public bool BarOnEveryScreen { get; set; } = true;

    public bool ShowLoad { get; set; } = true;

    public bool ShowTray { get; set; }

    public bool ShowSeconds { get; set; }

    /// <summary>Whether windows are named on the bar; null for what the theme does.</summary>
    public bool? NameWindows { get; set; }

    public bool WinKeyOpensLauncher { get; set; } = true;

    public bool WinTabOpensOverview { get; set; } = true;

    /// <summary>Win+R opens the Run window here in place of Windows' own.</summary>
    public bool WinROpensRun { get; set; } = true;

    /// <summary>App ids, in the order they stand on the bar; null until the first run fills it.</summary>
    public List<string>? Pins { get; set; }

    /// <summary>Whether pinned apps with no window leave the bar for a drawer behind one button, on every bar.</summary>
    public bool PinsInDrawer { get; set; }

    /// <summary>The folder music is played from, when it isn't the Music folder of Windows.</summary>
    public string? MusicFolder { get; set; }

    /// <summary>How loud Meridian plays, from 0 to 1, within the volume of the computer.</summary>
    public float MusicVolume { get; set; } = 1;

    public bool MusicShuffle { get; set; }

    public Repeat MusicRepeat { get; set; }

    /// <summary>Whether Meridian draws the desktop too, over the one of Windows.</summary>
    public bool DrawsDesktop { get; set; } = true;

    public bool ShowDeskIcons { get; set; } = true;

    /// <summary>How large the icons on the desktop are, in logical pixels.</summary>
    public int DeskIconSize { get; set; } = 48;

    /// <summary>Where each icon stands, by its path; null until the first run has taken them over from Windows.</summary>
    public Dictionary<string, DeskPlace>? DeskPlaces { get; set; }

    /// <summary>What is behind the icons, by the id of the theme.</summary>
    public Dictionary<string, Wallpaper> Wallpapers { get; set; } = [];

    /// <summary>Where each widget stands, by its id.</summary>
    public Dictionary<string, WidgetPlace> WidgetPlaces { get; set; } = [];

    /// <summary>Another folder can be named for a test. A run off screen with none named gets one of its own in the temp
    /// folder, so that nothing it writes can reach the person's own things. Read from the command line itself, so that
    /// it holds however early the folder is first asked for.</summary>
    [JsonIgnore]
    public static string Folder { get; } = Environment.GetEnvironmentVariable("MERIDIAN_FOLDER") is { Length: > 0 } other
        ? Path.GetFullPath(other)
        : IsOffScreen
            ? Path.Combine(Path.GetTempPath(), $"meridian-dry-{Environment.ProcessId}-{Guid.NewGuid():N}")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meridian");

    private static bool IsOffScreen => Array.Exists(Environment.GetCommandLineArgs(), a => a is "--headless");

    /// <summary>Takes away the temp folder of a run off screen; a folder that was named, and the person's own, stay.</summary>
    public static void Discard()
    {
        if (!IsOffScreen || Environment.GetEnvironmentVariable("MERIDIAN_FOLDER") is { Length: > 0 })
        {
            return;
        }

        try
        {
            if (Directory.Exists(Folder))
            {
                Directory.Delete(Folder, recursive: true);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // It is only the temp folder.
        }
    }

    private static string File => Path.Combine(Folder, "settings.json");

    public static Settings Load()
    {
        try
        {
            return JsonSerializer.Deserialize(System.IO.File.ReadAllText(File), SettingsJson.Default.Settings) ?? new Settings();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string next = File + ".new";
            System.IO.File.WriteAllText(next, JsonSerializer.Serialize(this, SettingsJson.Default.Settings));
            System.IO.File.Move(next, File, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Shell.Current?.Notify("Your settings weren't saved", error.Message);
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Settings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
