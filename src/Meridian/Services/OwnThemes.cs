using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CushtyUI.Motion;
using Meridian.Native;
using Meridian.Ui;
using Microsoft.Win32;

namespace Meridian.Services;

/// <summary>A theme as a person or an agent writes it: a few colours, and how things are shaped. What isn't said is worked
/// out from what is.</summary>
public sealed class ThemeFile
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string? About { get; set; }

    /// <summary>A theme Meridian comes with, to start from: what is left as that one has it looks as it does there.</summary>
    public string? From { get; set; }

    // ---- Colours, as #rrggbb ----

    public string? Background { get; set; }

    public string? Panel { get; set; }

    public string? Raised { get; set; }

    public string? Border { get; set; }

    public string? Text { get; set; }

    public string? MutedText { get; set; }

    public string? Accent { get; set; }

    public string? Field { get; set; }

    public string? Error { get; set; }

    public string? Success { get; set; }

    public string? Warning { get; set; }

    public string? Highlight { get; set; }

    public string? HighlightText { get; set; }

    public string? TitleBar { get; set; }

    public string? TitleText { get; set; }

    public string? Bar { get; set; }

    public string? BarText { get; set; }

    public string? BarAccent { get; set; }

    public string? Desktop { get; set; }

    public string? DesktopLines { get; set; }

    // ---- Shapes ----

    public string? Font { get; set; }

    public string? FigureFont { get; set; }

    public int? Corners { get; set; }

    public int? FrameWidth { get; set; }

    public bool? Chiselled { get; set; }

    public bool? FloatingBar { get; set; }

    public int? BarHeight { get; set; }

    public bool? AppsInMiddle { get; set; }

    public bool? NamesWindows { get; set; }

    public string? StartLabel { get; set; }

    /// <summary>meridian, classic95, classic98, xp, seven or tiles.</summary>
    public string? StartMenu { get; set; }

    public ThemeStartButton? StartButton { get; set; }

    /// <summary>original, tinted or black-and-white.</summary>
    public string? Icons { get; set; }

    /// <summary>plain, globe, map, hills or ridges.</summary>
    public string? Drawing { get; set; }

    // ---- Finer looks, each optional ----

    /// <summary>Parts painted their own way; the names are those of <see cref="PartLook.Names"/>.</summary>
    public Dictionary<string, ThemeLook>? Parts { get; set; }

    public int? TitleHeight { get; set; }

    public string? TitleFont { get; set; }

    public string? BarFont { get; set; }

    public string? MenuFont { get; set; }

    public int? ClockLines { get; set; }

    public int? ProgressSegments { get; set; }

    public string? FrameColor { get; set; }

    public string? Scrollbar { get; set; }

    /// <summary>The scrollbar at rest, in pixels.</summary>
    public int? ScrollbarWidth { get; set; }

    /// <summary>line, etched or fade.</summary>
    public string? Separators { get; set; }

    /// <summary>none, soft or hard.</summary>
    public string? Shadow { get; set; }

    public string? BodyFont { get; set; }

    public bool? ShadowLabels { get; set; }

    /// <summary>The smaller text and quicker changes of the older themes.</summary>
    public bool? Compact { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(ThemeFile))]
internal sealed partial class ThemeJson : JsonSerializerContext
{
    private static ThemeJson? s_plain;

    /// <summary>For writing: what a person or an agent reads has its quotes and letters as they are.</summary>
    public static ThemeJson Plain => s_plain ??= new(new JsonSerializerOptions(Default.Options) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}

/// <summary>Something in a file that can't be used, said so that whoever wrote it can put it right.</summary>
public sealed class FileProblemException(string message) : Exception(message);

/// <summary>The themes kept as files in a folder of the shell's own.</summary>
public static partial class OwnThemes
{
    public const int Most = 60;

    public static string Folder { get; } = Path.Combine(Settings.Folder, "themes");

    public static string FileOf(string id) => Path.Combine(Folder, id + ".json");

    public static bool IsBuiltIn(string id) => Skins.BuiltIn.Any(skin => skin.Id == id);

    /// <summary>Whether a name can be a file's here, whatever else is in it.</summary>
    public static bool IsId(string? id) =>
        id is { Length: >= 1 and <= 40 } && char.IsAsciiLetterOrDigit(id[0]) && id.All(static c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
        && !(id.Length <= 4 && id is "con" or "prn" or "aux" or "nul" || (id.Length == 4 && (id.StartsWith("com", StringComparison.Ordinal) || id.StartsWith("lpt", StringComparison.Ordinal))));

    /// <summary>Reads every theme there is. One that can't be used is left out, and written down.</summary>
    public static List<Skin> Read()
    {
        List<Skin> read = [];
        if (!Directory.Exists(Folder))
        {
            return read;
        }

        foreach (string file in Directory.EnumerateFiles(Folder, "*.json").Order(StringComparer.OrdinalIgnoreCase).Take(Most))
        {
            try
            {
                string text = File.ReadAllText(file);
                ThemeFile theme = Parse(text);
                if (IsBuiltIn(theme.Id) || theme.Id != Path.GetFileNameWithoutExtension(file))
                {
                    throw new FileProblemException($"{Path.GetFileName(file)} has to be named after its id, which is \"{theme.Id}\", and not after a theme Meridian comes with.");
                }

                read.Add(Make(theme, out _));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or FileProblemException)
            {
                Log.Write("Theme " + Path.GetFileName(file), error);
            }
        }

        return read;
    }

    public static ThemeFile Parse(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, ThemeJson.Default.ThemeFile) ?? throw new FileProblemException("The theme is empty.");
        }
        catch (JsonException error)
        {
            throw new FileProblemException($"The theme can't be read: {error.Message}");
        }
    }

    public static string Write(ThemeFile theme) => JsonSerializer.Serialize(theme, ThemeJson.Plain.ThemeFile);

    public static void Save(ThemeFile theme) => WriteWhole(FileOf(theme.Id), Write(theme));

    /// <summary>In one move, so whoever watches the folder never reads half a file.</summary>
    public static void WriteWhole(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".new", text);
        File.Move(file + ".new", file, overwrite: true);
    }

    /// <summary>Takes a file out of use, but keeps it, so it can be brought back by hand.</summary>
    public static void PutAside(string file)
    {
        string kept = Path.Combine(Path.GetDirectoryName(file)!, "removed");
        Directory.CreateDirectory(kept);
        File.Move(file, Path.Combine(kept, Path.GetFileName(file)), overwrite: true);
    }

    /// <summary>Makes the theme, with what had to be changed for it to be readable.</summary>
    public static Skin Make(ThemeFile file, out List<string> notes)
    {
        notes = [];
        if (!IsId(file.Id))
        {
            throw new FileProblemException("\"id\" has to be 1 to 40 lower-case letters, digits and hyphens, such as \"night-garden\".");
        }

        string name = Words(file.Name, "name", 30) ?? throw new FileProblemException("\"name\" is missing: what the theme is called in the settings, such as \"Night garden\".");
        string about = Words(file.About, "about", 60) ?? "Made for you";
        ColorF background = Color(file.Background, "background") ?? throw Missing("background");
        ColorF text = Color(file.Text, "text") ?? throw Missing("text");
        ColorF accent = Color(file.Accent, "accent") ?? throw Missing("accent");
        bool isDark = background.Contrast(ColorF.White) > background.Contrast(ColorF.Black);
        ColorF against = isDark ? ColorF.White : ColorF.Black;
        ColorF panel = Color(file.Panel, "panel") ?? background.Mix(against, 0.03f);
        ColorF raised = Color(file.Raised, "raised") ?? panel.Mix(against, 0.07f);
        ColorF[] grounds = [background, panel, raised];
        text = Readable(text, grounds, "text", notes);
        ColorF muted = Readable(Color(file.MutedText, "mutedText") ?? text.Mix(panel, 0.32f), grounds, file.MutedText == null ? null : "mutedText", notes);
        accent = Readable(accent, grounds, "accent", notes);
        ColorF border = Color(file.Border, "border") ?? panel.Mix(text, 0.2f);
        ColorF field = Color(file.Field, "field") ?? (isDark ? background.Mix(ColorF.Black, 0.25f) : ColorF.White);
        if (text.Contrast(field) < 4.5f)
        {
            field = background;
            notes.Add("field was too close to text to read what is typed, so it is the background's colour.");
        }

        Theme basis = isDark ? Look.DarkBase : Look.LightBase;
        ColorF highlight = Color(file.Highlight, "highlight") ?? panel.Mix(text, 0.16f);
        ColorF lit = Readable(Color(file.HighlightText, "highlightText") ?? text, [highlight], file.HighlightText == null ? null : "highlightText", notes);
        float corners = Within(file.Corners, "corners", 0, 12) ?? 6;
        bool isChiselled = file.Chiselled ?? false;
        if (isChiselled && corners > 0)
        {
            corners = 0;
            notes.Add("chiselled edges need square corners, so corners is 0.");
        }

        string? font = Font(file.Font, "font");
        Theme panels = basis with
        {
            Background = background,
            Surface = panel,
            RaisedSurface = raised,
            Border = border,
            Text = text,
            MutedText = muted,
            Field = field,
            FieldBorder = border.Mix(text, 0.12f),
            Track = panel.Mix(text, 0.26f),
            Knob = isDark ? text : ColorF.White,
            Hover = text.WithAlpha(0.07f),
            Pressed = text.WithAlpha(0.13f),
            Accent = accent,
            OnAccent = On(accent),
            FocusRing = accent,
            Selection = text.WithAlpha(0.14f),
            Error = Readable(Color(file.Error, "error") ?? basis.Error, grounds, file.Error == null ? null : "error", notes),
            Success = Readable(Color(file.Success, "success") ?? basis.Success, grounds, file.Success == null ? null : "success", notes),
            Warning = Readable(Color(file.Warning, "warning") ?? basis.Warning, grounds, file.Warning == null ? null : "warning", notes),
            Tooltip = raised,
            TooltipText = text,
            Scrollbar = muted.WithAlpha(0.6f),
            ScrollbarActive = muted,
            Radius = corners,
            CardRadius = corners == 0 ? 0 : corners + 2,
        };
        if (font != null)
        {
            panels = panels with { Fonts = new UiFontFiles { Regular = font, Bold = font } };
        }

        if (Color(file.Scrollbar, "scrollbar") is { } handle)
        {
            panels = panels with { Scrollbar = handle, ScrollbarActive = handle };
        }

        if (file.Compact == true)
        {
            panels = panels with { CaptionSize = 12, SmallSize = 13, FontSize = 14, LeadSize = 16, HeadingSize = 19, TitleSize = 26, DisplaySize = 48, Spring = new SpringSpec(0.05, 0) };
        }

        Theme bar = panels;
        if (Color(file.Bar, "bar") is { } strip)
        {
            ColorF barRaised = strip.Mix(On(strip), 0.1f);
            ColorF barText = Readable(Color(file.BarText, "barText") ?? On(strip), [strip, barRaised], file.BarText == null ? null : "barText", notes);
            ColorF barAccent = Readable(Color(file.BarAccent, "barAccent") ?? accent, [strip, barRaised], file.BarAccent == null ? null : "barAccent", notes);
            bar = panels with
            {
                Surface = strip,
                RaisedSurface = barRaised,
                Border = strip.Mix(barText, 0.25f),
                Text = barText,
                MutedText = Readable(barText.Mix(strip, 0.25f), [strip, barRaised], null, notes),
                Hover = barText.WithAlpha(0.1f),
                Pressed = barText.WithAlpha(0.18f),
                Accent = barAccent,
                OnAccent = On(barAccent),
                FocusRing = barAccent,
                Selection = barText.WithAlpha(0.2f),
                Error = Readable(panels.Error, [strip, barRaised], null, notes),
            };
        }
        else if (file.BarText != null || file.BarAccent != null)
        {
            notes.Add("barText and barAccent only count together with bar, the bar's own colour.");
        }

        ColorF? title = Color(file.TitleBar, "titleBar");
        ColorF titleText = title is { } under ? Readable(Color(file.TitleText, "titleText") ?? On(under), [under], file.TitleText == null ? null : "titleText", notes) : default;
        bool floats = file.FloatingBar ?? false;
        float high = Within(file.BarHeight, "barHeight", 40, 64) ?? (floats ? 40 : 48);
        ColorF ground = Color(file.Desktop, "desktop") ?? background;
        ColorF lines = Readable(Color(file.DesktopLines, "desktopLines") ?? (ground.Contrast(text) >= 4.5f ? text : On(ground)), [ground], file.DesktopLines == null ? null : "desktopLines", notes);
        if (Font(file.BarFont, "barFont") is { } barFont)
        {
            bar = bar with { Fonts = new UiFontFiles { Regular = barFont, Bold = barFont } };
        }

        var made = new Skin
        {
            Parts = PartsOf(file.Parts, notes),
            TitleHigh = Within(file.TitleHeight, "titleHeight", 20, 36) ?? 24,
            TitleFont = Font(file.TitleFont, "titleFont"),
            MenuFont = Font(file.MenuFont, "menuFont"),
            ClockLines = Within(file.ClockLines, "clockLines", 1, 2) ?? 1,
            ProgressSegments = Within(file.ProgressSegments, "progressSegments", 0, 40) ?? 0,
            FrameColor = Color(file.FrameColor, "frameColor"),
            ScrollbarWidth = Within(file.ScrollbarWidth, "scrollbarWidth", 6, 16) ?? 0,
            Separators = OneOf(file.Separators, "separators", "line", "etched", "fade") ?? "line",
            ShadowStyle = OneOf(file.Shadow, "shadow", "none", "soft", "hard"),
            BodyFont = Font(file.BodyFont, "bodyFont"),
            ShadowLabels = file.ShadowLabels ?? false,
            Id = file.Id,
            Name = name,
            About = about,
            Stamp = $"{file.Id}#{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Write(file))), 0, 8)}",
            Panels = panels,
            Bar = bar,
            Control = corners,
            Card = corners == 0 ? 0 : corners + 2,
            Corner = corners == 0 ? Surface.Corner.Square : corners < 6 ? Surface.Corner.Small : Surface.Corner.Round,
            Figures = Font(file.FigureFont, "figureFont"),
            Advance = font != null && s_wide.Any(word => font.Contains(word, StringComparison.OrdinalIgnoreCase)) ? 8.4f : 7.6f,
            Margin = floats ? 8 : 0,
            Under = floats ? 4 : 0,
            BarHeight = high,
            AppsAtStart = !(file.AppsInMiddle ?? floats),
            NamesWindows = file.NamesWindows ?? false,
            // A built-in's own button is taken as it is: it says more than a file can, and isn't judged as a written one.
            Start = file.From != null && KeepsStart(file) ? new StartButton() : StartOf(file, bar.Surface, notes),
            StartMenu = MenuOf(file.StartMenu),
            IsChiselled = isChiselled,
            Light = panel.Mix(ColorF.White, isDark ? 0.3f : 0.85f),
            Shade = panel.Mix(ColorF.Black, 0.35f),
            Dark = panel.Mix(ColorF.Black, 0.75f),
            Frame = Within(file.FrameWidth, "frameWidth", 1, 4) ?? 1,
            HeldFill = highlight,
            HeldInks = new Inks(lit, lit, lit),
            RowFill = highlight,
            RowInks = new Inks(lit, lit, lit),
            Caption = title is { } fill ? GradientFill.Linear(fill, fill) : null,
            CaptionText = titleText,
            Ground = ground,
            GroundText = lines,
            Pictures = One(file.Icons, "icons", ["original", "tinted", "black-and-white"]) switch { 1 => PictureStyle.Tinted, 2 => PictureStyle.OneBit, _ => PictureStyle.AsTheyAre },
            Palette = [isDark ? raised : text, isDark ? text : background],
            Drawing = One(file.Drawing, "drawing", s_drawings) ?? Drawings.Globe,
        };
        return file.From == null ? made : Based(file, made, notes);
    }

    /// <summary>The nearest a file can say to a theme Meridian comes with, as somewhere to start from.</summary>
    public static ThemeFile Describe(Skin skin, Theme panels, Theme bar)
    {
        ColorF ground = skin.Ground ?? panels.Background;
        return new ThemeFile
        {
            Id = skin.Id, Name = skin.Name, About = skin.About, From = IsBuiltIn(skin.Id) ? skin.Id : null,
            Background = Hex(panels.Background), Panel = Hex(panels.Surface), Raised = Hex(panels.RaisedSurface), Border = Hex(panels.Border),
            Text = Hex(panels.Text), MutedText = Hex(panels.MutedText), Accent = Hex(panels.Accent), Field = Hex(panels.Field),
            Error = Hex(panels.Error), Success = Hex(panels.Success), Warning = Hex(panels.Warning),
            Highlight = skin.RowFill is { } row ? Hex(row) : null, HighlightText = skin.RowInks is { } inks ? Hex(inks.Text) : null,
            TitleBar = skin.Caption == null || skin.CaptionIsCentred ? null : Hex(skin.RowFill ?? panels.Accent), TitleText = skin.Caption == null || skin.CaptionIsCentred ? null : Hex(skin.CaptionText),
            Bar = Hex(bar.Surface), BarText = Hex(bar.Text), BarAccent = Hex(bar.Accent),
            Desktop = Hex(ground), DesktopLines = Hex(skin.GroundText ?? panels.Text),
            Font = panels.Fonts?.Regular, FigureFont = skin.Figures, Corners = (int)skin.Control, FrameWidth = (int)skin.Frame,
            Chiselled = skin.IsChiselled, FloatingBar = skin.Margin > 0, BarHeight = (int)skin.BarHeight, AppsInMiddle = !skin.AppsAtStart,
            NamesWindows = skin.NamesWindows, StartMenu = Menus[(int)skin.StartMenu], StartButton = DescribeStart(skin.Start),
            StartLabel = DescribeStart(skin.Start) == null ? skin.Start.Label : null,
            Icons = skin.Pictures switch { PictureStyle.AsTheyAre => "original", PictureStyle.OneBit => "black-and-white", _ => "tinted" },
            Drawing = s_drawings[skin.Drawing],
            Parts = DescribeParts(skin),
            TitleHeight = skin.TitleHigh == 24 ? null : (int)skin.TitleHigh, TitleFont = skin.TitleFont, MenuFont = skin.MenuFont,
            BarFont = bar.Fonts?.Regular == panels.Fonts?.Regular ? null : bar.Fonts?.Regular,
            ClockLines = skin.ClockLines == 1 ? null : skin.ClockLines, ProgressSegments = skin.ProgressSegments == 0 ? null : skin.ProgressSegments,
            FrameColor = skin.FrameColor is { } round ? Hex(round) : null, Scrollbar = null,
            ScrollbarWidth = skin.ScrollbarWidth == 0 ? null : skin.ScrollbarWidth, Separators = skin.Separators == "line" ? null : skin.Separators,
            Shadow = skin.ShadowStyle, BodyFont = skin.BodyFont, ShadowLabels = skin.ShadowLabels ? true : null,
            Compact = panels.Spring.Equals(new SpringSpec(0.05, 0)) ? true : null,
        };
    }

    // In the order of Drawings.Names, in the words a file uses.
    private static readonly string[] s_drawings = ["plain", "globe", "map", "hills", "ridges", "lattice", "lights", "planes"];

    // ---- What a file may say ---------------------------------------------------------------------------------------

    private static readonly string[] s_wide = ["mono", "console", "courier", "consolas", "typewriter", "verdana"];

    private static FileProblemException Missing(string what) => new($"\"{what}\" is missing: a colour such as \"#1b2a33\".");

    private static string Hex(ColorF color) =>
        $"#{(int)MathF.Round(Math.Clamp(color.R, 0, 1) * 255):x2}{(int)MathF.Round(Math.Clamp(color.G, 0, 1) * 255):x2}{(int)MathF.Round(Math.Clamp(color.B, 0, 1) * 255):x2}";

    private static ColorF On(ColorF ground) => ground.Contrast(ColorF.White) >= ground.Contrast(ColorF.Black) ? ColorF.White : ColorF.Black;

    private static ColorF? Color(string? hex, string what)
    {
        if (hex == null)
        {
            return null;
        }

        return hex.Length is 4 or 7 && ColorF.TryParseHex(hex, out ColorF color)
            ? color
            : throw new FileProblemException($"\"{what}\" is \"{Short(hex)}\", which isn't a colour. Write it as \"#rrggbb\".");
    }

    // Everything that is written has to be readable on everything it may stand on.
    private static ColorF Readable(ColorF ink, ColorF[] grounds, string? what, List<string> notes)
    {
        ColorF asked = ink;
        foreach (ColorF ground in grounds.OrderByDescending(ground => ink.Contrast(ground)))
        {
            if (ink.Contrast(ground) < 4.5f)
            {
                ink = ink.ReadableOn(ground, 4.55f);
            }
        }

        foreach (ColorF ground in grounds)
        {
            if (ink.Contrast(ground) < 4.4f)
            {
                throw new FileProblemException(
                    $"No colour for {(what == null ? "the text" : $"\"{what}\"")} can be read on all of {string.Join(", ", grounds.Select(Hex))}. Make background, panel and raised either all dark or all light.");
            }
        }

        if (what != null && asked != ink)
        {
            notes.Add($"{what} was {Hex(asked)}, too close to what it stands on to read easily (it needs a contrast of 4.5), so it is shown as {Hex(ink)}.");
        }

        return ink;
    }

    internal static string? Words(string? words, string what, int most)
    {
        if (string.IsNullOrWhiteSpace(words))
        {
            return null;
        }

        words = words.Trim();
        return words.Length <= most && !words.Any(char.IsControl) ? words : throw new FileProblemException($"\"{what}\" has to be one line of at most {most} characters.");
    }

    private static int? Within(int? value, string what, int least, int most) =>
        value is null || (value >= least && value <= most) ? value : throw new FileProblemException($"\"{what}\" is {value}; it goes from {least} to {most}.");

    private static int? One(string? value, string what, string[] of)
    {
        int at = value == null ? -1 : Array.FindIndex(of, one => one.Equals(value, StringComparison.OrdinalIgnoreCase));
        return value == null ? null : at >= 0 ? at : throw new FileProblemException($"\"{what}\" is \"{Short(value)}\"; it is one of {string.Join(", ", of)}.");
    }

    internal static string Short(string text) => text.Length <= 60 ? text : text[..60] + "…";

    private static string? OneOf(string? word, string what, params string[] words) =>
        string.IsNullOrWhiteSpace(word) ? null
        : words.FirstOrDefault(w => w.Equals(word.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new FileProblemException($"\"{what}\" is \"{Short(word)}\"; it is one of {string.Join(", ", words)}.");

    private static string? Font(string? name, string what)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        foreach (RegistryKey root in (RegistryKey[])[Registry.LocalMachine, Registry.CurrentUser])
        {
            using RegistryKey? fonts = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts");
            if (fonts?.GetValueNames().Any(font => font.Split('&').Any(part => part.Trim().StartsWith(name, StringComparison.OrdinalIgnoreCase))) == true)
            {
                return name;
            }
        }

        throw new FileProblemException($"\"{what}\" is \"{Short(name)}\", which isn't installed on this computer. Every Windows 11 has Segoe UI, Bahnschrift, Cascadia Mono, Consolas, Georgia, Tahoma, Trebuchet MS and Verdana.");
    }
}
