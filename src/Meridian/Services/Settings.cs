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

    /// <summary>App ids, in the order they stand on the bar; null until the first run fills it.</summary>
    public List<string>? Pins { get; set; }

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

    /// <summary>Another folder can be named for a test, so that it leaves the person's own things alone.</summary>
    [JsonIgnore]
    public static string Folder { get; } = Environment.GetEnvironmentVariable("MERIDIAN_FOLDER") is { Length: > 0 } other
        ? Path.GetFullPath(other)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meridian");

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
