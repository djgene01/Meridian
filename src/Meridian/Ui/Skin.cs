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
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string About { get; init; }

    /// <summary>The year of what it is drawn after; 0 for Meridian's own and for those a person had made.</summary>
    public int Year { get; init; }

    /// <summary>Drawn after an older system, and behaving as that did.</summary>
    public bool IsPeriod => Year > 0;

    /// <summary>What pictures made for this theme are kept under: another one when a person's own theme is changed.</summary>
    public string Stamp { get => field ?? Id; init; }

    /// <summary>The toolkit's colours for the panels; null for Meridian's own, which has light, dark and accents.</summary>
    public Theme? Panels { get; init; }

    /// <summary>The bar's, where they aren't the panels'.</summary>
    public Theme? Bar { get; init; }

    // Two radii: things that are pressed, and the surfaces they stand on.
    public float Control { get; init; }

    public float Card { get; init; }

    public Surface.Corner Corner { get; init; } = Surface.Corner.Square;

    /// <summary>What times and figures are set in; null for the theme's own font.</summary>
    public string? Figures { get; init; }

    /// <summary>About how wide a character of small text is, to size a window before anything is laid out.</summary>
    public float Advance { get; init; } = 7.4f;

    // ---- The bar ----

    /// <summary>What is left free at the bar's sides, and between it and a panel.</summary>
    public float Margin { get; init; }

    /// <summary>What is left free under the bar.</summary>
    public float Under { get; init; }

    public float BarHeight { get; init; } = 48;

    public bool HasDayLine { get; init; }

    /// <summary>The apps follow the launcher, as task bars had them, and don't stand in the middle.</summary>
    public bool AppsAtStart { get; init; } = true;

    /// <summary>Windows are named on the bar unless the person says otherwise.</summary>
    public bool NamesWindows { get; init; }

    public GradientFill? BarFill { get; init; }

    public string? StartLabel { get; init; }

    public GradientFill? StartFill { get; init; }

    public bool StartLeans { get; init; }

    /// <summary>The launcher's button while its panel is open, where its rest is a gradient.</summary>
    public ColorF StartHeld { get; init; }

    public GradientFill? StateFill { get; init; }

    /// <summary>The bar's buttons of apps with a window open.</summary>
    public ColorF? TaskFill { get; init; }

    // ---- Edges ----

    /// <summary>Things stand out of the surface or are pressed into it, by a light and a dark edge.</summary>
    public bool IsChiselled { get; init; }

    public ColorF Light { get; init; }

    public ColorF Shade { get; init; }

    public ColorF Dark { get; init; }

    public float Frame { get; init; } = 1;

    public ColorF? FrameColor { get; init; }

    // ---- What is lit ----

    /// <summary>A button of the bar that is open or in front.</summary>
    public ColorF? HeldFill { get; init; }

    public Inks? HeldInks { get; init; }

    /// <summary>The row of a list that the keys are on.</summary>
    public ColorF? RowFill { get; init; }

    public Inks? RowInks { get; init; }

    // ---- Title strips, and what is behind everything ----

    public GradientFill? Caption { get; init; }

    public ColorF CaptionText { get; init; }

    /// <summary>The name stands in the middle, on a gap in the strip's pattern.</summary>
    public bool CaptionIsCentred { get; init; }

    public GradientFill? Backdrop { get; init; }

    /// <summary>The colour the desktop stands on, where that isn't the panels' background.</summary>
    public ColorF? Ground { get; init; }

    /// <summary>What is written on it.</summary>
    public ColorF? GroundText { get; init; }

    /// <summary>The colours a wallpaper is drawn in where <see cref="Pictures"/> is <see cref="PictureStyle.Few"/>.</summary>
    public ColorF[] GroundPalette { get; init; } = [];

    /// <summary>Which of <see cref="Drawings"/> it has until the person chooses.</summary>
    public int Drawing { get; init; } = Drawings.Globe;

    public PictureStyle Pictures { get; init; }

    public ColorF[] Palette { get; init; } = [];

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

    /// <summary>A row of a list, lit when the keys are on it.</summary>
    public static Container ListRow(this Container on, Theme theme, bool lit)
    {
        Skin skin = theme.Skin();
        ColorF fill = skin.RowFill ?? theme.Selection;
        return on.Radius(skin.Control).Fill(lit ? fill : ColorF.Transparent)
            .HoverFill(lit ? fill : theme.Hover).PressedFill(lit ? fill : theme.Pressed);
    }
}
