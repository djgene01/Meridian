using CushtyUI.Motion;
using Meridian.Native;

namespace Meridian.Ui;

/// <summary>The themes. Meridian's own, and six drawn after computers people remember. Each of those keeps what made its
/// original look as it did, and why: one tube has one colour, one bit has no grey, sixteen colours need an edge to show
/// what can be pressed. Everything is drawn here; none of it is taken from those systems.</summary>
public static class Skins
{
    private static ColorF Rgb(uint rgb) => ColorF.FromRgb(rgb);

    private static GradientFill Plain(uint rgb) => GradientFill.Linear(Rgb(rgb), Rgb(rgb));

    public static readonly Skin Meridian = new()
    {
        Id = "meridian",
        Name = "Meridian",
        About = "Light or dark, with an accent",
        Control = 6,
        Card = 8,
        Corner = Surface.Corner.Round,
        // Drawn for road signs and instruments.
        Figures = "Bahnschrift",
        Margin = 8,
        Under = 4,
        BarHeight = 40,
        HasDayLine = true,
        AppsAtStart = false,
    };

    public static readonly IReadOnlyList<Skin> BuiltIn =
    [
        Meridian,
        Tube("phosphor", "Phosphor", "Green screen terminals", 1978, 0x5CFF8F, 0x36BD64, 0x1C6B38, 0xD6FFE2, 0x06100A, 0x030805, 0x0D2415),
        Tube("amber", "Amber", "Amber monitors", 1983, 0xFFB638, 0xC98A24, 0x7A500C, 0xFFE7B8, 0x130C03, 0x0A0601, 0x2B1B05),
        OneBit(),
        FourColours(),
        Chiselled(),
        Meadow(),
    ];

    /// <summary>Those Meridian comes with, and then the person's own.</summary>
    public static IReadOnlyList<Skin> All { get; private set; } = BuiltIn;

    public static void TakeOwn(List<Skin> own) => All = [.. BuiltIn, .. own];

    public static Skin Of(string? id)
    {
        foreach (Skin skin in All)
        {
            if (skin.Id == id)
            {
                return skin;
            }
        }

        return Meridian;
    }

    // Things changed at once on these machines: the springs are as good as gone.
    private static Theme Period(Theme theme, float control) => theme with
    {
        CaptionSize = 12,
        SmallSize = 13,
        FontSize = 14,
        LeadSize = 16,
        HeadingSize = 19,
        TitleSize = 26,
        DisplaySize = 48,
        Radius = control,
        CardRadius = 0,
        Spring = new SpringSpec(0.05, 0),
    };

    /// <summary>A terminal: one colour of light, and what is chosen has its light and dark changed over. Set in a font of
    /// one width because a terminal had no other.</summary>
    private static Skin Tube(
        string id, string name, string about, int year, uint text, uint muted, uint line, uint bright, uint surface, uint background, uint raised)
    {
        ColorF glass = Rgb(surface);
        Theme theme = Period(Theme.Dark, 0) with
        {
            CaptionSize = 11,
            SmallSize = 12,
            FontSize = 13,
            LeadSize = 15,
            Fonts = new UiFontFiles { Regular = "Cascadia Mono", Bold = "Cascadia Mono" },
            Background = Rgb(background),
            Surface = glass,
            RaisedSurface = Rgb(raised),
            Border = Rgb(line),
            Text = Rgb(text),
            MutedText = Rgb(muted),
            Field = Rgb(background),
            FieldBorder = Rgb(line),
            Track = Rgb(line),
            Knob = Rgb(text),
            Hover = Rgb(text).WithAlpha(0.14f),
            Pressed = Rgb(text).WithAlpha(0.28f),
            Accent = Rgb(bright),
            OnAccent = glass,
            FocusRing = Rgb(bright),
            Selection = Rgb(text).WithAlpha(0.3f),
            // A tube has no red: what is wrong is brighter, and says so in words.
            Error = Rgb(bright),
            Success = Rgb(text),
            Warning = Rgb(bright),
            Tooltip = Rgb(text),
            TooltipText = glass,
            Scrollbar = Rgb(muted),
            ScrollbarActive = Rgb(bright),
        };
        var changedOver = new Inks(glass, glass, glass);
        return new Skin
        {
            Id = id, Name = name, About = about, Year = year, Panels = theme,
            Advance = 7.6f,
            HeldFill = Rgb(text), HeldInks = changedOver, RowFill = Rgb(text), RowInks = changedOver,
            Caption = Plain(text), CaptionText = glass,
            Pictures = PictureStyle.Tinted, Palette = [Rgb(raised), Rgb(bright)],
            Drawing = id == "amber" ? Drawings.Globe : Drawings.Map,
        };
    }

    /// <summary>After the first Macintosh: a pixel is black or white. Greys are patterns, and what is chosen is changed
    /// over. Franklin Gothic Medium is as sturdy as the lettering drawn for that screen.</summary>
    private static Skin OneBit()
    {
        Theme theme = Period(Theme.Light, 4) with
        {
            Fonts = new UiFontFiles { Regular = "Franklin Gothic Medium", Bold = "Franklin Gothic Medium" },
            Background = ColorF.White,
            Surface = ColorF.White,
            RaisedSurface = Rgb(0xEDEDED),
            Border = ColorF.Black,
            Text = ColorF.Black,
            MutedText = Rgb(0x4A4A4A),
            Field = ColorF.White,
            FieldBorder = ColorF.Black,
            Track = Rgb(0xB4B4B4),
            Knob = ColorF.White,
            KnobShadow = ColorF.Black,
            Hover = ColorF.Black.WithAlpha(0.09f),
            Pressed = ColorF.Black.WithAlpha(0.22f),
            Accent = ColorF.Black,
            OnAccent = ColorF.White,
            FocusRing = ColorF.Black,
            Selection = ColorF.Black.WithAlpha(0.2f),
            Error = ColorF.Black,
            Success = ColorF.Black,
            Warning = ColorF.Black,
            Tooltip = ColorF.White,
            TooltipText = ColorF.Black,
        };
        var changedOver = new Inks(ColorF.White, ColorF.White, ColorF.White);
        return new Skin
        {
            Id = "onebit", Name = "One bit", About = "The first Macintosh", Year = 1984, Panels = theme,
            Control = 4,
            HeldFill = ColorF.Black, HeldInks = changedOver, RowFill = ColorF.Black, RowInks = changedOver,
            Caption = GradientFill.Stripes(ColorF.White, ColorF.Black, 2), CaptionText = ColorF.Black, CaptionIsCentred = true,
            Backdrop = GradientFill.Checker(ColorF.White, Rgb(0x8C8C8C), 2), Drawing = Drawings.Plain,
            Pictures = PictureStyle.OneBit,
        };
    }

    /// <summary>After the Amiga's Workbench: four colours, blue, white, black and orange, picked to be told apart on a
    /// television.</summary>
    private static Skin FourColours()
    {
        ColorF blue = Rgb(0x0055AA), orange = Rgb(0xFF8800);
        Theme theme = Period(Theme.Dark, 0) with
        {
            CaptionSize = 11,
            SmallSize = 12,
            FontSize = 13,
            LeadSize = 15,
            Fonts = new UiFontFiles { Regular = "Lucida Console", Bold = "Lucida Console" },
            Background = blue,
            Surface = blue,
            RaisedSurface = Rgb(0x00478F),
            Border = ColorF.White,
            Text = ColorF.White,
            MutedText = Rgb(0xCFE2F5),
            Field = Rgb(0x003B78),
            FieldBorder = ColorF.White,
            Track = Rgb(0x002F61),
            Knob = ColorF.White,
            Hover = ColorF.White.WithAlpha(0.16f),
            Pressed = ColorF.White.WithAlpha(0.3f),
            Accent = Rgb(0xFFA033),
            OnAccent = ColorF.Black,
            FocusRing = Rgb(0xFFA033),
            Selection = ColorF.White.WithAlpha(0.3f),
            Error = Rgb(0xFFB866),
            Success = ColorF.White,
            Warning = Rgb(0xFFB866),
            Tooltip = ColorF.White,
            TooltipText = Rgb(0x00397A),
        };
        var onOrange = new Inks(ColorF.Black, ColorF.Black, ColorF.Black);
        return new Skin
        {
            Id = "fourcolours", Name = "Four colours", About = "The Amiga's Workbench", Year = 1985, Panels = theme,
            Advance = 8.2f,
            Frame = 2,
            HeldFill = orange, HeldInks = onOrange, RowFill = orange, RowInks = onOrange,
            Caption = Plain(0xFFFFFF), CaptionText = blue,
            Pictures = PictureStyle.Few, Palette = [ColorF.White, ColorF.Black, orange, Rgb(0x66A3E0)],
            GroundPalette = [blue, ColorF.White, ColorF.Black, orange], Drawing = Drawings.Ridges,
        };
    }

    /// <summary>After Windows 95: grey, with a light from the top left. What stands out can be pressed, what is sunk is
    /// on; the edges say it, so they are on everything that can be pressed.</summary>
    private static Skin Chiselled()
    {
        ColorF navy = Rgb(0x000080), grey = Rgb(0xC0C0C0);
        Theme theme = Period(Theme.Light, 0) with
        {
            Fonts = new UiFontFiles { Regular = "Microsoft Sans Serif", Bold = "Microsoft Sans Serif" },
            Background = grey,
            Surface = grey,
            RaisedSurface = Rgb(0xD2D2D2),
            Border = Rgb(0x808080),
            Text = ColorF.Black,
            MutedText = Rgb(0x3C3C3C),
            Field = ColorF.White,
            FieldBorder = Rgb(0x808080),
            Track = Rgb(0x868686),
            Knob = Rgb(0xDADADA),
            KnobShadow = ColorF.Black,
            Hover = ColorF.White.WithAlpha(0.35f),
            Pressed = ColorF.Black.WithAlpha(0.12f),
            Accent = navy,
            OnAccent = ColorF.White,
            FocusRing = ColorF.Black,
            Selection = navy.WithAlpha(0.2f),
            Error = Rgb(0x800000),
            Success = Rgb(0x004F00),
            Warning = Rgb(0x5A4300),
            Tooltip = Rgb(0xFFFFE1),
            TooltipText = ColorF.Black,
        };
        return new Skin
        {
            Id = "chiselled", Name = "Chiselled", About = "Windows 95", Year = 1995, Panels = theme,
            IsChiselled = true, Light = ColorF.White, Shade = Rgb(0x808080), Dark = Rgb(0x303030),
            NamesWindows = true, StartLabel = "Start",
            HeldFill = Rgb(0xD8D8D8), RowFill = navy, RowInks = new Inks(ColorF.White, Rgb(0xDADAF2), ColorF.White),
            Caption = Plain(0x000080), CaptionText = ColorF.White,
            Backdrop = Plain(0x008080), Ground = Rgb(0x008080), GroundText = ColorF.White, Drawing = Drawings.Plain,
        };
    }

    /// <summary>After Windows XP: a blue bar with a green button, white panels, Tahoma. The gradients are its likeness:
    /// they made each part look moulded.</summary>
    private static Skin Meadow()
    {
        ColorF blue = Rgb(0x316AC5);
        var tahoma = new UiFontFiles { Regular = "Tahoma", Bold = "Tahoma" };
        Theme theme = Period(Theme.Light, 3) with
        {
            Fonts = tahoma,
            Background = Rgb(0xECE9D8),
            Surface = ColorF.White,
            RaisedSurface = Rgb(0xE6EEFB),
            Border = Rgb(0xB9C6DC),
            Text = ColorF.Black,
            MutedText = Rgb(0x4C5768),
            Field = ColorF.White,
            FieldBorder = Rgb(0x7F9DB9),
            Track = Rgb(0xC3CEDF),
            Knob = ColorF.White,
            Hover = blue.WithAlpha(0.12f),
            Pressed = blue.WithAlpha(0.24f),
            Accent = blue,
            OnAccent = ColorF.White,
            FocusRing = blue,
            Selection = blue.WithAlpha(0.22f),
            Error = Rgb(0xB01C10),
            Success = Rgb(0x2C7A1E),
            Warning = Rgb(0x8A5200),
            Tooltip = Rgb(0xFFFFE1),
            TooltipText = ColorF.Black,
        };
        Theme bar = theme with
        {
            Surface = Rgb(0x2258D0),
            RaisedSurface = Rgb(0x1C4CB8),
            Border = Rgb(0x5E93F2),
            Text = ColorF.White,
            MutedText = Rgb(0xE3ECFD),
            Hover = ColorF.White.WithAlpha(0.18f),
            Pressed = ColorF.Black.WithAlpha(0.2f),
            Accent = Rgb(0xFFC46B),
            OnAccent = ColorF.Black,
            FocusRing = ColorF.White,
            Selection = ColorF.White.WithAlpha(0.3f),
            Error = Rgb(0xFFD0C8),
        };
        return new Skin
        {
            Id = "meadow", Name = "Meadow", About = "Windows XP", Year = 2001, Panels = theme, Bar = bar,
            Control = 3, Card = 0, Corner = Surface.Corner.Small,
            NamesWindows = true, StartLabel = "Start", StartLeans = true,
            BarFill = GradientFill.Linear(Rgb(0x245BD6), Rgb(0x1A47B4)),
            StartFill = GradientFill.Linear(Rgb(0x2A7F2A), Rgb(0x1E661E)),
            StartHeld = Rgb(0x1B571B), TaskFill = Rgb(0x326CDD),
            StateFill = GradientFill.Linear(Rgb(0x0F69BA), Rgb(0x0B559E)),
            HeldFill = Rgb(0x163C94), HeldInks = new Inks(ColorF.White, ColorF.White, Rgb(0xFFC46B)),
            RowFill = blue, RowInks = new Inks(ColorF.White, ColorF.White, ColorF.White),
            Frame = 2, FrameColor = Rgb(0x1C50C8),
            Caption = GradientFill.Linear(Rgb(0x1C66E0), Rgb(0x0B3DB8)), CaptionText = ColorF.White,
            Backdrop = GradientFill.Linear(Rgb(0x5B8FE0), Rgb(0x5F9A3A)),
            Ground = Rgb(0x1F5FB0), GroundText = ColorF.White, Drawing = Drawings.Hills,
        };
    }
}
