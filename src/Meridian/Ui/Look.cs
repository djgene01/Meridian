using CushtyUI.Imaging;
using CushtyUI.Motion;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>How the shell looks in its own theme; the others are in <see cref="Skins"/>. Two neutrals, ink and paper, and one accent, which only ever says "now" or "on":
/// the time of day, the window in front, the desktop shown, a level that can be set. Bahnschrift, drawn for road signs
/// and instruments, sets times and figures; Segoe UI Variable sets everything that is read.</summary>
public static class Look
{
    public static readonly string[] AccentNames = ["Noon", "Dawn", "Tide", "Moss", "Paper", "Windows"];

    private static readonly ColorF[] OnDark =
    [
        ColorF.FromRgb(0xF5B04A), ColorF.FromRgb(0xF08C78), ColorF.FromRgb(0x6CC5C1), ColorF.FromRgb(0xA3C46C), ColorF.FromRgb(0xE4E7E6),
    ];

    private static readonly ColorF[] OnLight =
    [
        ColorF.FromRgb(0x9A5B00), ColorF.FromRgb(0xB23F2B), ColorF.FromRgb(0x0C6F6C), ColorF.FromRgb(0x4B6B14), ColorF.FromRgb(0x2A3133),
    ];

    private static readonly ColorF Ink = ColorF.FromRgb(0x101416);

    internal static readonly Theme DarkBase = Theme.Dark with
    {
        CaptionSize = 12,
        SmallSize = 13,
        FontSize = 14,
        LeadSize = 16,
        HeadingSize = 20,
        TitleSize = 28,
        DisplaySize = 56,
        Background = Ink,
        Surface = ColorF.FromRgb(0x161B1E),
        RaisedSurface = ColorF.FromRgb(0x20272A),
        Border = ColorF.FromRgb(0x2C3539),
        Text = ColorF.FromRgb(0xE8EDED),
        MutedText = ColorF.FromRgb(0x9BA7AA),
        Field = ColorF.FromRgb(0x0B0E10),
        FieldBorder = ColorF.FromRgb(0x364145),
        Track = ColorF.FromRgb(0x323C40),
        Knob = ColorF.FromRgb(0xF4F7F7),
        Hover = new ColorF(1, 1, 1, 0.06f),
        Pressed = new ColorF(1, 1, 1, 0.11f),
        Error = ColorF.FromRgb(0xFF8478),
        Success = ColorF.FromRgb(0x8CCB8A),
        Warning = ColorF.FromRgb(0xF5B04A),
        Tooltip = ColorF.FromRgb(0x2A3336),
        TooltipText = ColorF.FromRgb(0xE8EDED),
        Radius = 6,
        CardRadius = 8,
        Spring = new SpringSpec(0.22, 0),
    };

    internal static readonly Theme LightBase = Theme.Light with
    {
        CaptionSize = 12,
        SmallSize = 13,
        FontSize = 14,
        LeadSize = 16,
        HeadingSize = 20,
        TitleSize = 28,
        DisplaySize = 56,
        Background = ColorF.FromRgb(0xEDF0EF),
        Surface = ColorF.FromRgb(0xF8FAF9),
        RaisedSurface = ColorF.FromRgb(0xE6EAE9),
        Border = ColorF.FromRgb(0xD0D7D6),
        Text = ColorF.FromRgb(0x12181A),
        MutedText = ColorF.FromRgb(0x515E61),
        Field = ColorF.FromRgb(0xFFFFFF),
        FieldBorder = ColorF.FromRgb(0xB9C3C2),
        Track = ColorF.FromRgb(0xCBD3D2),
        Knob = ColorF.FromRgb(0xFFFFFF),
        Hover = new ColorF(0, 0, 0, 0.05f),
        Pressed = new ColorF(0, 0, 0, 0.09f),
        Error = ColorF.FromRgb(0xAE2418),
        Success = ColorF.FromRgb(0x2B6A2C),
        Warning = ColorF.FromRgb(0x8A5200),
        Tooltip = ColorF.FromRgb(0x20272A),
        TooltipText = ColorF.FromRgb(0xF4F7F7),
        Radius = 6,
        CardRadius = 8,
        Spring = new SpringSpec(0.22, 0),
    };

    /// <summary>The colours of the panels and of the bar, each carrying the theme's shapes.</summary>
    public static (Theme Panels, Theme Bar) Make(Skin skin, LookMode mode, int accent, ColorF? windows)
    {
        if (skin.Panels is { } panels)
        {
            return (Skin.Dressed(panels, skin) with { AppColors = skin }, Skin.Dressed(skin.Bar ?? panels, skin) with { AppColors = skin });
        }

        Theme own = Own(mode, accent, windows);
        return (own, own);
    }

    private static Theme Own(LookMode mode, int accent, ColorF? windows)
    {
        Theme dark = Accented(DarkBase, Pick(OnDark, accent, windows));
        Theme light = Accented(LightBase, Pick(OnLight, accent, windows));
        return mode switch
        {
            LookMode.Light => light,
            LookMode.Dark => dark,
            _ => Theme.Follow(light, dark),
        };
    }

    /// <summary>An accent as the settings show it, over the colours in use.</summary>
    public static ColorF Swatch(int accent, bool dark, ColorF? windows) => Pick(dark ? OnDark : OnLight, accent, windows);

    private static ColorF Pick(ColorF[] accents, int accent, ColorF? windows) =>
        accent == accents.Length ? windows ?? accents[0] : accents[Math.Clamp(accent, 0, accents.Length - 1)];

    private static Theme Accented(Theme theme, ColorF color)
    {
        // Set as text, the accent has to be read on every surface; the Windows one may be any colour at all.
        ColorF text = color.ReadableOn(theme.RaisedSurface, 4.5f);
        ColorF on = text.Contrast(Ink) >= text.Contrast(ColorF.White) ? Ink : ColorF.White;
        return theme with
        {
            Accent = text,
            OnAccent = on,
            FocusRing = text,
            Selection = theme.Text.WithAlpha(0.1f),
            AppColors = Skins.Meridian,
        };
    }
}

/// <summary>The shell's own marks: 24 px, a 1.6 px line with square ends and mitred corners, like the legend on a panel
/// of instruments.</summary>
public static class Marks
{
    private static VectorPath Line(string path) => VectorPath.Parse(path).WithStroke(1.6f, LineCap.Butt, LineJoin.Miter);

    private static VectorPath Solid(string path) => VectorPath.Parse(path);

    /// <summary>A globe with one meridian.</summary>
    public static readonly VectorPath Meridian =
        Line("M12 3a9 9 0 1 1 0 18 9 9 0 0 1 0-18zM12 3c5.2 4.6 5.2 13.4 0 18M12 1v3M12 20v3");

    public static readonly VectorPath Search = Line("M10.5 4a6.5 6.5 0 1 1 0 13 6.5 6.5 0 0 1 0-13zM20.5 20.5l-5.4-5.4");
    public static readonly VectorPath Up = Line("M5 15l7-7 7 7");
    public static readonly VectorPath Down = Line("M5 9l7 7 7-7");
    public static readonly VectorPath Left = Line("M15 5l-7 7 7 7");
    public static readonly VectorPath Right = Line("M9 5l7 7-7 7");
    public static readonly VectorPath Plus = Line("M12 4v16M4 12h16");
    public static readonly VectorPath Close = Line("M5.5 5.5l13 13M18.5 5.5l-13 13");
    public static readonly VectorPath Check = Line("M4 12.5l5.5 5.5L20 6.5");
    public static readonly VectorPath Overview = Line("M3 5h8v14H3zM14 5h7v6h-7zM14 14h7v5h-7z");
    public static readonly VectorPath Window = Line("M3 5h18v14H3zM3 9h18");
    public static readonly VectorPath LeftHalf = Line("M3 5h18v14H3zM12 5v14M5 9h5M5 12h5M5 15h5");
    public static readonly VectorPath RightHalf = Line("M3 5h18v14H3zM12 5v14M14 9h5M14 12h5M14 15h5");

    public static readonly VectorPath[] Wifi =
    [
        Line("M12 17.5v3"),
        Line("M12 17.5v3M8.5 15a5 5 0 0 1 7 0"),
        Line("M12 17.5v3M8.5 15a5 5 0 0 1 7 0M5.5 11.6a9.4 9.4 0 0 1 13 0"),
        Line("M12 17.5v3M8.5 15a5 5 0 0 1 7 0M5.5 11.6a9.4 9.4 0 0 1 13 0M2.5 8.2a13.8 13.8 0 0 1 19 0"),
    ];

    public static readonly VectorPath Cable = Line("M8 3h8v6H8zM12 9v5M4 14h16M4 14v3M12 14v3M20 14v3M2 17h4v4H2zM10 17h4v4h-4zM18 17h4v4h-4z");
    public static readonly VectorPath Offline = Line("M12 3a9 9 0 1 1 0 18 9 9 0 0 1 0-18zM5.6 5.6l12.8 12.8");
    public static readonly VectorPath Bluetooth = Line("M7 7.5l10 9-5 4.5V3l5 4.5-10 9");
    public static readonly VectorPath Silent = Line("M3 9.5h4L12 5v14l-5-4.5H3zM16 9.5l5 5M21 9.5l-5 5");
    public static readonly VectorPath Quiet = Line("M3 9.5h4L12 5v14l-5-4.5H3zM15.5 9.2a4 4 0 0 1 0 5.6");
    public static readonly VectorPath Loud = Line("M3 9.5h4L12 5v14l-5-4.5H3zM15.5 9.2a4 4 0 0 1 0 5.6M18 6.5a7.8 7.8 0 0 1 0 11");
    public static readonly VectorPath Microphone = Line("M9 3h6v10H9zM5.5 11v2a6.5 6.5 0 0 0 13 0v-2M12 19.5V22");
    public static readonly VectorPath MicrophoneOff = Line("M9 3h6v10H9zM5.5 11v2a6.5 6.5 0 0 0 13 0v-2M12 19.5V22M3.5 3.5l17 17");
    public static readonly VectorPath Bright = Line("M12 8a4 4 0 1 1 0 8 4 4 0 0 1 0-8zM12 2v3M12 19v3M2 12h3M19 12h3M5 5l2 2M17 17l2 2M19 5l-2 2M7 17l-2 2");
    public static readonly VectorPath Dark = Line("M12 3a9 9 0 1 1 0 18 9 9 0 0 1 0-18zM12 3v18M12 7h4.5M12 11h6.5M12 15h5.5");
    public static readonly VectorPath Awake = Line("M4 8h13v7a5 5 0 0 1-5 5H9a5 5 0 0 1-5-5zM17 10h4v5h-4M8 2v3.5M13 2v3.5");
    public static readonly VectorPath Charging = Line("M13 2.5L6 13.5h6l-1 8 7-11h-6z");

    public static readonly VectorPath Power = Line("M12 3v9M7.5 5.8a8 8 0 1 0 9 0");
    public static readonly VectorPath Lock = Line("M5 11h14v9H5zM8 11V7.5a4 4 0 0 1 8 0V11M12 14v3");
    public static readonly VectorPath Sleep = Line("M4 6h8l-8 9h8M14 12h6l-6 7h6");
    public static readonly VectorPath SignOut = Line("M13 4H5v16h8M10 12h11M17 8l4 4-4 4");
    public static readonly VectorPath Restart = Line("M19.5 12a7.5 7.5 0 1 1-2.6-5.7M17.5 2v5h-5");
    public static readonly VectorPath Sliders = Line("M3 7h10M18 7h3M3 17h4M12 17h9M13 4.5h5v5h-5zM7 14.5h5v5H7z");
    public static readonly VectorPath Pin = Line("M8 3h8M9.5 3v6L6 13h12l-3.5-4V3M12 13v8");
    public static readonly VectorPath Drawer = Line("M3 4h18v16H3zM3 12h18M10 8h4M10 16h4");
    /// <summary>Toward the start of the bar, where the drawer's button will stand.</summary>
    public static readonly VectorPath Tuck = Line("M17 6l-6 6 6 6M7 5v14");
    public static readonly VectorPath Shield = Line("M12 3l8 3v6c0 4.5-3.3 7.6-8 9-4.700-1.400-8-4.500-8-9V6z");
    public static readonly VectorPath Bell = Line("M6 17v-7a6 6 0 0 1 12 0v7M3.500 17h17M10 20.500h4");

    public static readonly VectorPath Play = Solid("M7 4.500v15l12.500-7.500z");
    public static readonly VectorPath Pause = Solid("M6.500 5h4v14h-4zM13.500 5h4v14h-4z");
    public static readonly VectorPath Next = Solid("M5 5v14l10-7zM16.500 5h2.500v14h-2.500z");
    public static readonly VectorPath Previous = Solid("M19 5v14L9 12zM5 5h2.500v14H5z");

    public static readonly VectorPath Note = Line("M9 18V5l11-2v13M9 9l11-2M6 15.500a2.500 2.500 0 1 1 0 5 2.500 2.500 0 0 1 0-5zM17 13.500a2.500 2.500 0 1 1 0 5 2.500 2.500 0 0 1 0-5z");
    public static readonly VectorPath Shuffle = Line("M3 7h4l10 10h4M3 17h4L17 7h4M18 4l3 3-3 3M18 14l3 3-3 3");
    public static readonly VectorPath Repeat = Line("M4 12V9a2 2 0 0 1 2-2h13M16 4l3 3-3 3M20 12v3a2 2 0 0 1-2 2H5M8 14l-3 3 3 3");
    public static readonly VectorPath RepeatOne = Line("M4 12V9a2 2 0 0 1 2-2h13M16 4l3 3-3 3M20 12v3a2 2 0 0 1-2 2H5M8 14l-3 3 3 3M11 11l1.500-1v5");
    public static readonly VectorPath Folder = Line("M3 5h7l2 3h9v11H3z");
    public static readonly VectorPath Document = Line("M5.500 3h8.500l4.500 4.500V21h-13zM14 3v5h4.500");
    public static readonly VectorPath Sum = Line("M5 3h14v18H5zM8 7h8M8 12h2M14 12h2M8 16.500h2M14 16.500h2");
    public static readonly VectorPath Web = Line("M12 3a9 9 0 1 1 0 18 9 9 0 0 1 0-18zM3 12h18M12 3c-4.500 5-4.500 13 0 18M12 3c4.500 5 4.500 13 0 18");
    public static readonly VectorPath Command = Line("M4 6l6 6-6 6M12 18h8");
    public static readonly VectorPath Timer = Line("M12 6a7.500 7.500 0 1 1 0 15 7.500 7.500 0 0 1 0-15zM9.500 2.500h5M12 9.500v4h3.500");
    public static readonly VectorPath Minimize = Line("M5 18h14");
    public static readonly VectorPath Maximize = Line("M4 5h16v14H4zM4 8h16");
    public static readonly VectorPath Crop = Line("M7 2v15h15M2 7h15v15");
    public static readonly VectorPath Bin = Line("M4 6h16M9 6V3h6v3M6 6l1 15h10l1-15");
    public static readonly VectorPath Desktop = Line("M3 4h18v12H3zM8 20h8M12 16v4");
    public static readonly VectorPath Picture = Line("M3 4h18v16H3zM3 17l6-6 5 5 2.500-2.500L21 18M15.500 7.500h2v2h-2z");
    public static readonly VectorPath Run = Line("M3 5h18v14H3zM7 9l3 3-3 3M13 15h4");
    public static readonly VectorPath More = Solid("M5 10.5a1.5 1.5 0 1 0 0 3a1.5 1.5 0 0 0 0-3zM12 10.5a1.5 1.5 0 1 0 0 3a1.5 1.5 0 0 0 0-3zM19 10.5a1.5 1.5 0 1 0 0 3a1.5 1.5 0 0 0 0-3z");
    public static readonly VectorPath Copy = Line("M8 8h12v13H8zM16 8V3H4v13h4");
    public static readonly VectorPath Cut = Line("M7 3l9 13M17 3L8 16M6.500 15.500a2.750 2.750 0 1 1 0 5.500 2.750 2.750 0 0 1 0-5.500zM17.500 15.500a2.750 2.750 0 1 1 0 5.500 2.750 2.750 0 0 1 0-5.500z");
    public static readonly VectorPath Paste = Line("M5 5h14v16H5zM9 7V3h6v4z");
    public static readonly VectorPath Rename = Line("M4 20l1-5L16 4l4 4L9 19zM13 7l4 4");
    public static readonly VectorPath Sort = Line("M4 6h7M4 12h10M4 18h13M19 4v16M16 17l3 3 3-3");
    public static readonly VectorPath Gauge = Line("M4.200 18a9.500 9.500 0 1 1 15.600 0M12 13l4.500-5");
}
