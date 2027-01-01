using Meridian.Native;

namespace Meridian.Ui;

/// <summary>How a theme redraws the icons of apps, which come in every colour there is.</summary>
public enum PictureStyle
{
    AsTheyAre,

    /// <summary>In the shades of one tube.</summary>
    Tinted,

    /// <summary>Black or white, with nothing between them but a pattern.</summary>
    OneBit,

    /// <summary>In the theme's few colours.</summary>
    Few,
}

/// <summary>How the menu behind the start button is laid out. The ones named after an era follow how menus of that time
/// were arranged; what is drawn in them is Meridian's own.</summary>
public enum StartStyle
{
    Meridian,
    Classic95,
    Classic98,
    TwoColumnXp,
    TwoColumn7,
    Tiles10,
}

public enum Relief
{
    None,
    Raised,
    Sunken,
}

/// <summary>The colours of what is written on something, which change when it is lit.</summary>
public readonly record struct Inks(ColorF Text, ColorF Muted, ColorF Accent);

/// <summary>All of a theme that isn't a colour of the toolkit's own: its shapes, its edges, its bar, its title strips.
/// It travels on the toolkit's theme, so whatever draws can ask for it.</summary>
public sealed class Skin
{
    public required string Id { get; set; }

    public required string Name { get; set; }

    public required string About { get; set; }

    /// <summary>The year of what it is drawn after; 0 for Meridian's own and for those a person had made.</summary>
    public int Year { get; set; }

    /// <summary>Drawn after an older system, and behaving as that did.</summary>
    public bool IsPeriod => Year > 0;

    /// <summary>What pictures made for this theme are kept under: another one when a person's own theme is changed.</summary>
    public string Stamp { get => field ?? Id; set; }

    /// <summary>The toolkit's colours for the panels; null for Meridian's own, which has light, dark and accents.</summary>
    public Theme? Panels { get; set; }

    /// <summary>The bar's, where they aren't the panels'.</summary>
    public Theme? Bar { get; set; }

    // Two radii: things that are pressed, and the surfaces they stand on.
    public float Control { get; set; }

    public float Card { get; set; }

    public Surface.Corner Corner { get; set; } = Surface.Corner.Square;

    /// <summary>What times and figures are set in; null for the theme's own font.</summary>
    public string? Figures { get; set; }

    /// <summary>About how wide a character of small text is, to size a window before anything is laid out.</summary>
    public float Advance { get; set; } = 7.4f;

    // ---- The bar ----

    /// <summary>What is left free at the bar's sides, and between it and a panel.</summary>
    public float Margin { get; set; }

    /// <summary>What is left free under the bar.</summary>
    public float Under { get; set; }

    public float BarHeight { get; set; } = 48;

    public bool HasDayLine { get; set; }

    /// <summary>The apps follow the launcher, as task bars had them, and don't stand in the middle.</summary>
    public bool AppsAtStart { get; set; } = true;

    /// <summary>Windows are named on the bar unless the person says otherwise.</summary>
    public bool NamesWindows { get; set; }

    public GradientFill? BarFill { get; set; }

    /// <summary>The menu this theme opens, until the person chooses another.</summary>
    public StartStyle StartMenu { get; set; }

    public StartButton Start { get; set; } = new();

    public GradientFill? StateFill { get; set; }

    /// <summary>The bar's buttons of apps with a window open.</summary>
    public ColorF? TaskFill { get; set; }

    // ---- Finer looks ----

    public IReadOnlyDictionary<string, PartLook> Parts { get; set; } = new Dictionary<string, PartLook>();

    public PartLook? Part(string name) => Parts.GetValueOrDefault(name);

    public float TitleHigh { get; set; } = 24;

    public string? TitleFont { get; set; }

    public string? MenuFont { get; set; }

    /// <summary>2 puts the date under the time.</summary>
    public int ClockLines { get; set; } = 1;

    /// <summary>Blocks a progress bar is drawn in; 0 for a smooth one.</summary>
    public int ProgressSegments { get; set; }

    /// <summary>"line", "etched" or "fade": how a menu's separators are drawn.</summary>
    public string Separators { get; set; } = "line";

    /// <summary>"none", "soft" or "hard" under cards and popups; null leaves the toolkit's own.</summary>
    public string? ShadowStyle { get; set; }

    public string? BodyFont { get; set; }

    /// <summary>Names on the desktop stand on a soft shadow, with a plate only when chosen.</summary>
    public bool ShadowLabels { get; set; }

    /// <summary>What a scrollbar widens to under the pointer; 0 keeps it as it is.</summary>
    public int ScrollbarWidth { get; set; }

    public static Theme Dressed(Theme theme, Skin skin)
    {
        if (skin.ScrollbarWidth > 0)
        {
            theme = theme with { ScrollbarHoverThickness = skin.ScrollbarWidth + 2 };
        }

        return Shaded(theme, skin.ShadowStyle);
    }

    private static Theme Shaded(Theme theme, string? style)
    {
        if (style == null)
        {
            return theme;
        }

        BoxShadow shadow = style switch
        {
            "soft" => new BoxShadow(0, 4, 14, ColorF.Black.WithAlpha(0.32f)),
            "hard" => new BoxShadow(3, 3, 0, ColorF.Black.WithAlpha(0.45f)),
            _ => new BoxShadow(0, 0, 0, ColorF.Transparent),
        };
        return theme with { CardShadow = shadow, PopupShadow = shadow };
    }

    /// <summary>The same look again, to be changed where a file says something else.</summary>
    public Skin Again() => (Skin)MemberwiseClone();

    /// <summary>This look under another name and in other colours.</summary>
    public Skin Copy(string id, string name, Theme panels, Theme bar, IReadOnlyDictionary<string, PartLook> parts, ColorF rows, ColorF? frame)
    {
        var copy = (Skin)MemberwiseClone();
        copy.Id = id;
        copy.Name = name;
        copy.Panels = panels;
        copy.Bar = bar;
        copy.Parts = parts;
        copy.RowFill = rows;
        copy.FrameColor = frame;
        return copy;
    }

    // ---- Edges ----

    /// <summary>Things stand out of the surface or are pressed into it, by a light and a dark edge.</summary>
    public bool IsChiselled { get; set; }

    public ColorF Light { get; set; }

    public ColorF Shade { get; set; }

    public ColorF Dark { get; set; }

    public float Frame { get; set; } = 1;

    public ColorF? FrameColor { get; set; }

    // ---- What is lit ----

    /// <summary>A button of the bar that is open or in front.</summary>
    public ColorF? HeldFill { get; set; }

    public Inks? HeldInks { get; set; }

    /// <summary>The row of a list that the keys are on.</summary>
    public ColorF? RowFill { get; set; }

    public Inks? RowInks { get; set; }

    // ---- Title strips, and what is behind everything ----

    public GradientFill? Caption { get; set; }

    public ColorF CaptionText { get; set; }

    /// <summary>The name stands in the middle, on a gap in the strip's pattern.</summary>
    public bool CaptionIsCentred { get; set; }

    public GradientFill? Backdrop { get; set; }

    /// <summary>The colour the desktop stands on, where that isn't the panels' background.</summary>
    public ColorF? Ground { get; set; }

    /// <summary>What is written on it.</summary>
    public ColorF? GroundText { get; set; }

    /// <summary>The colours a wallpaper is drawn in where <see cref="Pictures"/> is <see cref="PictureStyle.Few"/>.</summary>
    public ColorF[] GroundPalette { get; set; } = [];

    /// <summary>Which of <see cref="Drawings"/> it has until the person chooses.</summary>
    public int Drawing { get; set; } = Drawings.Globe;

    public PictureStyle Pictures { get; set; }

    public ColorF[] Palette { get; set; } = [];

    public Inks HeldInksOr(Theme theme, bool on) => on && HeldInks is { } inks ? inks : new Inks(theme.Text, theme.MutedText, theme.Accent);

    public Inks RowInksOr(Theme theme, bool on) => on && RowInks is { } inks ? inks : new Inks(theme.Text, theme.MutedText, theme.Accent);
}

/// <summary>The setters a theme's shapes come down to, for anything that can be pressed.</summary>
public static class Shapes
{
    public static Skin Skin(this Theme theme) => theme.AppColors as Skin ?? Skins.Meridian;

    /// <summary>A light edge and a dark one. The far pair is a hard shadow a pixel out, as a border has one colour.</summary>
    public static Container Edge(this Container on, Skin skin, Relief relief) => !skin.IsChiselled || relief == Relief.None
        ? on
        : relief == Relief.Raised
            ? on.Border(new Edges(1, 1, 0, 0), skin.Light).Shadow(1, 1, 0, skin.Dark)
            : on.Border(new Edges(1, 1, 0, 0), skin.Shade).Shadow(1, 1, 0, skin.Light);

    public static Element Edge(this Element on, Skin skin, Relief relief) => !skin.IsChiselled || relief == Relief.None
        ? on
        : relief == Relief.Raised
            ? on.Border(new Edges(1, 1, 0, 0), skin.Light).Shadow(1, 1, 0, skin.Dark)
            : on.Border(new Edges(1, 1, 0, 0), skin.Shade).Shadow(1, 1, 0, skin.Light);

    /// <summary>Something that is pressed: its corners, and its fill at rest, under the pointer, and while held.</summary>
    public static Container Key(this Container on, Theme theme, bool held = false, bool raised = false)
    {
        Skin skin = theme.Skin();
        ColorF lit = skin.HeldFill ?? theme.Selection;
        bool stands = skin.IsChiselled && raised && !held;
        return on.Radius(skin.Control)
            .Fill(held ? lit : stands ? theme.Surface : ColorF.Transparent)
            .HoverFill(held ? lit : stands ? ColorF.Over(theme.Surface, theme.Hover) : theme.Hover)
            .PressedFill(held ? lit : stands ? ColorF.Over(theme.Surface, theme.Pressed) : theme.Pressed)
            .Edge(skin, held ? Relief.Sunken : raised ? Relief.Raised : Relief.None);
    }

    /// <summary>A larger thing to press that stands by itself: a switch with its state, a way to leave.</summary>
    public static Container Tile(this Container on, Theme theme, bool held)
    {
        Skin skin = theme.Skin();
        if (!skin.IsPeriod)
        {
            return on.Radius(skin.Control).Fill(held ? theme.RaisedSurface : ColorF.Transparent)
                .Border(1, held ? theme.RaisedSurface : theme.Border).HoverFill(theme.RaisedSurface).PressedFill(theme.Pressed);
        }

        on.Key(theme, held, raised: true);
        return skin.IsChiselled ? on : on.Border(1, theme.Border);
    }

    /// <summary>The well of a chiselled field or box: a grey line round it, and a white one outside below and after
    /// it where the light catches. An element has one border colour and one shadow, so this is all of the bevel.</summary>
    public static Element Well(this Element on, Skin skin) => on.Border(1, skin.Shade).Shadow(1, 1, 0, skin.Light);

    /// <summary>A field or a choice as the theme shapes it; themes that say nothing keep the toolkit's.</summary>
    public static Element Fielded(this Element on, Theme theme)
    {
        Skin skin = theme.Skin();
        if (skin.Part("field") is not { } look)
        {
            return skin.IsChiselled ? on.Well(skin) : on;
        }

        on.Fill(look.First ?? theme.Field).Gradient(look.Two).Border(1, look.Edge ?? theme.FieldBorder);
        return skin.IsChiselled ? on.Well(skin) : on.Radius(look.Radius.Length > 0 ? look.Radius[0] : skin.Control);
    }

    /// <summary>A scrollbar as wide at rest as the theme asks.</summary>
    public static Container Bars(this Container on, Theme theme, bool gutter = false) =>
        on.Scrollbars(theme.Skin().ScrollbarWidth is > 0 and var wide ? wide : 6, gutter: gutter);

    /// <summary>A button with words as the theme shapes it, with its warm edge under the pointer where it has one.</summary>
    public static Element Pushed(this Element on, Theme theme)
    {
        Skin skin = theme.Skin();
        if (skin.Part("button") is not { } look)
        {
            return skin.IsChiselled ? on.Fill(theme.Surface).TextColor(theme.Text).Edge(skin, Relief.Raised) : on;
        }

        on.Fill(look.First ?? theme.Surface).Gradient(look.Two).Border(1, look.Edge ?? theme.Border);
        if (look.Radius.Length > 0)
        {
            on.Radius(look.Radius[0]);
        }

        if (skin.Part("buttonHover") is { } over)
        {
            on.HoverBorder(over.Thickness, over.Edge ?? theme.Accent);
        }

        return on.TextColor(look.Text ?? theme.Text);
    }

    /// <summary>A row of a list, lit when the keys are on it.</summary>
    public static Container ListRow(this Container on, Theme theme, bool lit)
    {
        Skin skin = theme.Skin();
        ColorF fill = skin.RowFill ?? theme.Selection;
        PartLook? look = skin.Part("row");
        return on.Radius(skin.Control).Fill(lit ? look?.First ?? fill : ColorF.Transparent).Gradient(lit ? look?.Two : null)
            .HoverFill(lit ? look?.First ?? fill : theme.Hover).PressedFill(lit ? look?.First ?? fill : theme.Pressed);
    }
}
