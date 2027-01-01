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
        Recoloured(Meadow(), "meadow-olive", "Meadow olive", "Olive bar, green start, rolling hills", ColorF.FromRgb(0x6E8040)),
        Recoloured(Meadow(), "meadow-silver", "Meadow silver", "Silver bar, green start, rolling hills", ColorF.FromRgb(0x6A7088)),
        Harbour(),
        Lagoon(),
        Slate(),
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
            Id = "chiselled", Name = "Chiselled", About = "Grey, chiselled edges", Year = 1995, Panels = theme,
            IsChiselled = true, Light = ColorF.White, Shade = Rgb(0x808080), Dark = Rgb(0x303030),
            NamesWindows = true, Start = new() { Label = "Start" }, StartMenu = StartStyle.Classic95,
            HeldFill = Rgb(0xD8D8D8), RowFill = navy, RowInks = new Inks(ColorF.White, Rgb(0xDADAF2), ColorF.White),
            Caption = Plain(0x000080), CaptionText = ColorF.White,
            Backdrop = Plain(0x008080), Ground = Rgb(0x008080), GroundText = ColorF.White, Drawing = Drawings.Plain,
        };
    }

    // A part's colours from top to bottom, each with where it stands in hundredths.
    private static PartLook Look(params (uint Color, int At)[] stops) => new()
    {
        Fill = [.. stops.Select(static s => ColorF.FromRgb(s.Color))],
        At = stops.Length > 1 ? [.. stops.Select(static s => s.At / 100f)] : [],
    };

    private static float[] Round(float all) => [all, all, all, all];

    /// <summary>The same look in another colour: what is blue in it is given the new hue and keeps its lightness, so
    /// that words read on it as well as before.</summary>
    private static Skin Recoloured(Skin of, string id, string name, string about, ColorF hue)
    {
        ColorF Turn(ColorF color)
        {
            if (color.B <= color.R + 0.1f)
            {
                return color;
            }

            static float Light(ColorF c) => (0.299f * c.R) + (0.587f * c.G) + (0.114f * c.B);
            float want = Light(color), has = Light(hue);
            ColorF made = want < has ? ColorF.Black.Mix(hue, want / has) : hue.Mix(ColorF.White, (want - has) / (1 - has));
            return made with { A = color.A };
        }

        ColorF? Maybe(ColorF? color) => color is { } c ? Turn(c) : null;
        Theme Themed(Theme t) => t with
        {
            Background = Turn(t.Background), Surface = Turn(t.Surface), RaisedSurface = Turn(t.RaisedSurface), Border = Turn(t.Border),
            Accent = Turn(t.Accent), FocusRing = Turn(t.FocusRing), Selection = Turn(t.Selection), Hover = Turn(t.Hover), Pressed = Turn(t.Pressed),
            FieldBorder = Turn(t.FieldBorder), Track = Turn(t.Track), Scrollbar = Turn(t.Scrollbar), ScrollbarActive = Turn(t.ScrollbarActive),
        };

        Skin made = of.Copy(id, name, Themed(of.Panels!), Themed(of.Bar!), of.Parts.ToDictionary(
            static p => p.Key,
            p => p.Key.StartsWith("close", StringComparison.Ordinal) || p.Key is "allPrograms" or "progress" or "taskAttention" ? p.Value : p.Value with
            {
                Fill = [.. p.Value.Fill.Select(Turn)], Edge = Maybe(p.Value.Edge), Top = Maybe(p.Value.Top), Bottom = Maybe(p.Value.Bottom),
                Left = Maybe(p.Value.Left), Shadow = Maybe(p.Value.Shadow),
            }), Turn(of.RowFill ?? of.Panels!.Accent), Maybe(of.FrameColor));
        made.About = about;
        made.HeldFill = Maybe(of.HeldFill);
        return made;
    }

    /// <summary>After the desktop of 2001: a moulded blue bar with a green button, warm grey panels, Tahoma.</summary>
    private static Skin Meadow()
    {
        ColorF blue = Rgb(0x316AC5);
        var tahoma = new UiFontFiles { Regular = "Tahoma", Bold = "Tahoma" };
        Theme theme = Period(Theme.Light, 3) with
        {
            Fonts = tahoma,
            Background = Rgb(0xECE9D8),
            Surface = Rgb(0xF3F1E7),
            RaisedSurface = Rgb(0xE6E3D2),
            Border = Rgb(0xC2BEA8),
            Text = ColorF.Black,
            MutedText = Rgb(0x45443C),
            Field = ColorF.White,
            FieldBorder = Rgb(0x7F9DB9),
            Track = Rgb(0xCBC8B8),
            Knob = ColorF.White,
            Scrollbar = Rgb(0xA9C0F0),
            ScrollbarActive = Rgb(0x8BA9E8),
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
            Surface = Rgb(0x245EDB),
            RaisedSurface = Rgb(0x1C4CB8),
            Border = Rgb(0x5E93F2),
            Text = ColorF.White,
            MutedText = Rgb(0xEAF1FE),
            Hover = ColorF.White.WithAlpha(0.18f),
            Pressed = ColorF.Black.WithAlpha(0.2f),
            Accent = Rgb(0xFFC46B),
            OnAccent = ColorF.Black,
            FocusRing = ColorF.White,
            Selection = ColorF.White.WithAlpha(0.3f),
            Error = Rgb(0xFFD0C8),
        };
        ColorF white = ColorF.White, orange = Rgb(0xE8912F);
        var parts = new Dictionary<string, PartLook>
        {
            ["bar"] = Look((0x3A78E0, 0), (0x55A0F5, 7), (0x2C66DE, 18), (0x245EDB, 78), (0x1F50BE, 90), (0x173C96, 100)),
            ["tray"] = Look((0x1166C8, 0), (0x3CC0F6, 8), (0x1593E8, 24), (0x128BE2, 74), (0x0C62BE, 100)) with { Left = Rgb(0x0B3F94), Text = white },
            ["task"] = Look((0x7FB4FB, 0), (0x4288F4, 14), (0x3A7CEA, 75), (0x2D66CC, 100)) with { Radius = Round(3), Edge = Rgb(0x2455B4), Text = white, Shadow = Rgb(0x163C80) },
            ["taskHover"] = Look((0x9CCBFF, 0), (0x5BA0FA, 14), (0x4F93F4, 75), (0x3A78DA, 100)) with { Radius = Round(3), Edge = Rgb(0x2455B4), Text = white, Shadow = Rgb(0x163C80) },
            ["taskActive"] = Look((0x143A86, 0), (0x1C4CA8, 18), (0x2257BC, 80), (0x2D66CC, 100)) with { Radius = Round(3), Edge = Rgb(0x10306E), Text = white, Shadow = Rgb(0x0A1F4C) },
            ["taskAttention"] = Look((0xFFCB84, 0), (0xEE8E2C, 15), (0xE07C1C, 75), (0xBC6010, 100)) with { Radius = Round(3), Edge = Rgb(0x8E4A08), Text = white, Shadow = Rgb(0x5C2E00) },
            ["title"] = Look((0x2B92FF, 0), (0x0862EE, 14), (0x0553DD, 45), (0x0A66FA, 86), (0x0440C4, 100)) with { Radius = [7, 7, 0, 0], Text = white, Shadow = Rgb(0x0A246A) },
            ["close"] = Look((0xEE9A80, 0), (0xDD5A3A, 45), (0xB83418, 100)) with { Radius = Round(4), Edge = white, Text = white },
            ["closeHover"] = Look((0xFFB8A0, 0), (0xF4704E, 45), (0xD04424, 100)) with { Radius = Round(4), Edge = white, Text = white },
            ["menuHeader"] = Look((0x4C98EE, 0), (0x1762C8, 12), (0x2271D4, 60), (0x3A85E4, 100)) with { Bottom = orange, Thickness = 2, Radius = [6, 6, 0, 0], Text = white, Shadow = Rgb(0x0C3670) },
            ["menuFooter"] = Look((0x3D86E0, 0), (0x2A77D6, 50), (0x1660C4, 100)) with { Top = Rgb(0x6FB0F5), Text = white },
            ["menuLeft"] = Look((0xFFFFFF, 0)),
            ["menuRight"] = Look((0xD5E5FA, 0)) with { Left = Rgb(0x8FB6EA) },
            ["picture"] = new PartLook { Edge = Rgb(0xD8E6FF) },
            ["allPrograms"] = Look((0x2F8F2F, 0)),
            ["separator"] = Look((0xD4D4D4, 0)),
            ["button"] = Look((0xFFFFFF, 0), (0xE2DFCE, 100)) with { Edge = Rgb(0x1C4C80), Text = ColorF.Black, Radius = Round(4) },
            ["buttonHover"] = new PartLook { Edge = Rgb(0xF2B23C), Thickness = 2 },
            ["field"] = Look((0xE4E2D6, 0), (0xFFFFFF, 35)) with { At = [0f, 0.35f], Edge = Rgb(0x7F9DB9) },
            ["check"] = Look((0xD8D8D0, 0), (0xFFFFFF, 100)) with { Edge = Rgb(0x1C4C80), Text = Rgb(0x1E9A1E) },
            ["closePressed"] = Look((0x8E2A14, 0), (0xB84022, 100)) with { Radius = Round(4), Edge = white, Text = white },
            ["progress"] = Look((0x3CB83C, 0)),
        };
        return new Skin
        {
            Id = "meadow", Name = "Meadow", About = "Blue bar, green start, rolling hills", Year = 2001, Panels = theme, Bar = bar,
            Control = 3, Card = 0, Corner = Surface.Corner.Small, BarHeight = 40, Parts = parts,
            TitleHigh = 28, TitleFont = "Trebuchet MS", ProgressSegments = 18,
            ShadowLabels = true, ScrollbarWidth = 12,
            NamesWindows = true, Start = MeadowStart, StartMenu = StartStyle.TwoColumnXp,
            HeldFill = Rgb(0x163C94), HeldInks = new Inks(ColorF.White, ColorF.White, Rgb(0xFFC46B)),
            RowFill = blue, RowInks = new Inks(ColorF.White, ColorF.White, ColorF.White),
            Frame = 3, FrameColor = Rgb(0x0A52DC),
            Caption = GradientFill.Linear(Rgb(0x0862EE), Rgb(0x0440C4)), CaptionText = ColorF.White,
            Backdrop = GradientFill.Linear(Rgb(0x5B8FE0), Rgb(0x5F9A3A)),
            Ground = Rgb(0x1F5FB0), GroundText = ColorF.White, Drawing = Drawings.Hills,
        };
    }

    // A moulded green, flush in the bar's corner, with the word leaning.
    private static StartButton MeadowStart => new()
    {
        Label = "start", Font = "Trebuchet MS", Italic = true, TextSize = 19, Shape = StartShape.OuterRound, TextShadow = Rgb(0x14401A),
        Icon = StartIcon.Meridian, IconSize = 19,
        Rest = new([Rgb(0x8ACB82), Rgb(0x45A343), Rgb(0x358E35), Rgb(0x2F842F), Rgb(0x1D5E1D)], ColorF.White),
        Hover = new([Rgb(0x9FDB96), Rgb(0x52B650), Rgb(0x3F9F3F), Rgb(0x389438), Rgb(0x236D23)], ColorF.White),
        Open = new([Rgb(0x123D12), Rgb(0x1B571B), Rgb(0x1F5F1F), Rgb(0x2A6E2A)], ColorF.White),
    };

    /// <summary>After the desktop of 1998: the grey of the earlier one, with titles that run from navy to sky.</summary>
    private static Skin Harbour()
    {
        Skin grey = Chiselled();
        var side = Look((0x0A246A, 0), (0x1F5FA8, 100));
        Theme theme = grey.Panels! with { Accent = Rgb(0x0A246A), Selection = Rgb(0x0A246A).WithAlpha(0.2f) };
        return new Skin
        {
            Id = "harbour", Name = "Harbour", About = "Grey with two-colour titles", Year = 1998, Panels = theme,
            IsChiselled = true, Light = grey.Light, Shade = grey.Shade, Dark = grey.Dark,
            NamesWindows = true, BarHeight = 40, Start = new() { Label = "Start", Icon = StartIcon.Meridian }, StartMenu = StartStyle.Classic98,
            HeldFill = grey.HeldFill, RowFill = Rgb(0x0A246A), RowInks = grey.RowInks,
            Caption = GradientFill.Linear(Rgb(0x0A246A), Rgb(0x3A78B8), 90), CaptionText = ColorF.White,
            TitleHigh = 24, ProgressSegments = 24,
            Parts = new Dictionary<string, PartLook>
            {
                ["title"] = Look((0x0A246A, 0), (0x4C86C6, 100)) with { Angle = 90, Text = ColorF.White },
                ["close"] = Look((0xC0C0C0, 0)) with { Top = ColorF.White, Left = ColorF.White, Bottom = Rgb(0x404040), Right = Rgb(0x404040), Text = ColorF.Black },
                ["menuSide"] = side with { Text = ColorF.White },
            },
            Backdrop = Plain(0x3A6EA5), Ground = Rgb(0x3A6EA5), GroundText = ColorF.White, Drawing = Drawings.Diamonds,
        };
    }

    /// <summary>After the desktop of 2009: a deep glossy bar, pale glassy frames and a round button.</summary>
    private static Skin Lagoon()
    {
        ColorF blue = Rgb(0x2C7CC4), ink = Rgb(0x10253C);
        var font = new UiFontFiles { Regular = "Segoe UI", Bold = "Segoe UI" };
        Theme theme = Theme.Light with
        {
            Fonts = font, Background = Rgb(0xEEF3F9), Surface = Rgb(0xFAFCFE), RaisedSurface = Rgb(0xE4EEF9), Border = Rgb(0xBCCCE0),
            Text = ink, MutedText = Rgb(0x47596F), Field = ColorF.White, FieldBorder = Rgb(0x9AB0CA), Accent = blue, OnAccent = ColorF.White,
            FocusRing = blue, Selection = blue.WithAlpha(0.2f), Hover = blue.WithAlpha(0.1f), Pressed = blue.WithAlpha(0.2f),
        };
        Theme bar = theme with
        {
            Surface = Rgb(0x24364E), RaisedSurface = Rgb(0x31486A), Border = Rgb(0x7E9AC0), Text = ColorF.White, MutedText = Rgb(0xD5E2F2),
            Hover = ColorF.White.WithAlpha(0.16f), Pressed = ColorF.Black.WithAlpha(0.2f), Accent = Rgb(0x7CC4F4), OnAccent = ColorF.Black,
            FocusRing = ColorF.White, Selection = ColorF.White.WithAlpha(0.22f),
        };
        var held = new PartLook { Radius = Round(3), Text = ColorF.White };
        var parts = new Dictionary<string, PartLook>
        {
            ["bar"] = Look((0x6F89AC, 0), (0x45628A, 45), (0x22354F, 50), (0x2C4668, 100)) with { Top = Rgb(0xB4CAE6) },
            ["task"] = held with { Fill = PartLook.Of(0x5E7CA6, 0x38557E, 0x2A4368, 0x3C5C88), At = [0, 0.46f, 0.52f, 1], Edge = Rgb(0x8FB0DC) },
            ["taskHover"] = held with { Fill = PartLook.Of(0x86A8D4, 0x55769F, 0x3E5E88, 0x5C86BC), At = [0, 0.46f, 0.52f, 1], Edge = Rgb(0xC0DAFA) },
            ["taskActive"] = held with { Fill = PartLook.Of(0x9DBBE2, 0x6A8CBA, 0x52759F, 0x6FA0D8), At = [0, 0.46f, 0.52f, 1], Edge = Rgb(0xD8ECFF), Shadow = Rgb(0x1A2F4C) },
            ["taskAttention"] = held with { Fill = PartLook.Of(0xF2C078, 0xD88A30, 0xC4761C, 0xE09A38), At = [0, 0.46f, 0.52f, 1], Edge = Rgb(0xFFE0B0), Shadow = Rgb(0x5C3000) },
            ["title"] = Look((0xE9F3FD, 0), (0xC6DCF4, 48), (0xAFCDEE, 52), (0xC9E0F8, 100)) with { Radius = [6, 6, 0, 0], Text = ink, Shadow = Rgb(0xF4FAFF) },
            ["close"] = Look((0xE7A79C, 0), (0xC9604C, 48), (0xAE3A24, 52), (0xC8583C, 100)) with { Radius = Round(3), Edge = Rgb(0x6A2A20), Text = ColorF.White },
            ["closeHover"] = Look((0xF8C0B4, 0), (0xE8735A, 48), (0xD2452A, 52), (0xEC7A52, 100)) with { Radius = Round(3), Edge = Rgb(0x6A2A20), Text = ColorF.White },
            ["close"] = Look((0xE4A090, 0), (0xC85440, 50), (0xA8301C, 100)) with { Radius = [0, 0, 4, 4], Edge = Rgb(0x6E2014), Text = ColorF.White },
            ["closeHover"] = Look((0xFFC0B0, 0), (0xEC6448, 50), (0xD0341A, 100)) with { Radius = [0, 0, 4, 4], Edge = Rgb(0x6E2014), Text = ColorF.White },
            ["menuLeft"] = Look((0xFFFFFF, 0)),
            ["menuRight"] = Look((0xDCE9F8, 0), (0xC2D8F0, 100)),
            ["button"] = Look((0xFBFDFF, 0), (0xD4E2F2, 100)) with { Edge = Rgb(0x6E8CB0), Text = ink, Radius = Round(4) },
            ["buttonHover"] = new PartLook { Edge = blue },
            ["field"] = Look((0xF0F6FC, 0), (0xFFFFFF, 100)) with { Edge = Rgb(0x9AB0CA), Radius = Round(4) },
            ["check"] = Look((0xFFFFFF, 0), (0xDCE9F8, 100)) with { Edge = Rgb(0x6E8CB0), Text = ink, Radius = Round(3) },
            ["progress"] = Look((0x35B04A, 0)),
        };
        return new Skin
        {
            Id = "lagoon", Name = "Lagoon", About = "Glossy bar and pale frames", Year = 2009, Panels = theme, Bar = bar,
            Control = 4, Card = 0, BarHeight = 44, Parts = parts, TitleHigh = 28, Frame = 4, FrameColor = Rgb(0xA8C6EA),
            StartMenu = StartStyle.TwoColumn7,
            Start = new()
            {
                Shape = StartShape.Circle, Icon = StartIcon.Meridian, IconSize = 24,
                Rest = new([Rgb(0x9ADCF8), Rgb(0x2E86CC), Rgb(0x14508C), Rgb(0x2C9CD8)], ColorF.White, Rgb(0xB8E4FA)),
                Hover = new([Rgb(0xC8F0FF), Rgb(0x48A6E8), Rgb(0x1C68AC), Rgb(0x50C4F0)], ColorF.White, Rgb(0xE8FAFF)),
                Open = new([Rgb(0x0E3A64), Rgb(0x1C5C94), Rgb(0x2A80BC)], ColorF.White, Rgb(0x8AC4E8)),
            },
            Caption = GradientFill.Linear(Rgb(0xD8E9FA), Rgb(0xB8D3F0)), CaptionText = ink,
            Backdrop = GradientFill.Linear(Rgb(0x0E3A6C), Rgb(0x1C6FA8)), Ground = Rgb(0x10467A), GroundText = ColorF.White, Drawing = Drawings.Aurora,
        };
    }

    /// <summary>After the desktop of 2015: flat, dark and square, with one colour.</summary>
    private static Skin Slate()
    {
        ColorF blue = Rgb(0x3794E0), line = Rgb(0x76C0F5);
        var font = new UiFontFiles { Regular = "Segoe UI", Bold = "Segoe UI" };
        Theme theme = Theme.Dark with
        {
            Fonts = font, Background = Rgb(0x1A1C20), Surface = Rgb(0x1F2227), RaisedSurface = Rgb(0x2B2F36), Border = Rgb(0x3C424C),
            Text = ColorF.White, MutedText = Rgb(0xB6BCC6), Field = Rgb(0x14161A), FieldBorder = Rgb(0x5A626E), Accent = blue,
            OnAccent = ColorF.Black, FocusRing = line, Selection = blue.WithAlpha(0.3f),
        };
        Theme bar = theme with { Surface = Rgb(0x101216), RaisedSurface = Rgb(0x23272E), Border = Rgb(0x2E333B) };
        var parts = new Dictionary<string, PartLook>
        {
            ["button"] = Look((0x2B2F36, 0)) with { Edge = Rgb(0x5A626E), Text = ColorF.White, Radius = Round(0) },
            ["buttonHover"] = new PartLook { Edge = line, Thickness = 2 },
            ["field"] = Look((0x14161A, 0)) with { Edge = Rgb(0x8A929E), Radius = Round(0) },
            ["check"] = Look((0x14161A, 0)) with { Edge = Rgb(0xB6BCC6), Text = ColorF.White },
            ["bar"] = Look((0x101216, 0)),
            ["task"] = Look((0x101216, 0)) with { Bottom = Rgb(0x55799A), Thickness = 2, Text = ColorF.White },
            ["taskHover"] = Look((0x2A2F37, 0)) with { Bottom = line, Thickness = 2, Text = ColorF.White },
            ["taskActive"] = Look((0x343A44, 0)) with { Bottom = line, Thickness = 3, Text = ColorF.White },
            ["taskAttention"] = Look((0x8A5A10, 0)) with { Bottom = Rgb(0xFFC04C), Thickness = 3, Text = ColorF.White },
            ["title"] = Look((0x15171B, 0)) with { Text = ColorF.White },
            ["close"] = Look((0x15171B, 0)) with { Text = ColorF.White },
            ["closeHover"] = Look((0xC42B1C, 0)) with { Text = ColorF.White },
            ["close"] = Look((0x15171B, 0)) with { Text = ColorF.White },
            ["closeHover"] = Look((0xC42B1C, 0)) with { Text = ColorF.White },
        };
        return new Skin
        {
            Id = "slate", Name = "Slate", About = "Flat, dark and square", Year = 2015, Panels = theme, Bar = bar,
            Control = 0, Card = 0, Corner = Surface.Corner.Square, BarHeight = 40, Parts = parts, TitleHigh = 28,
            StartMenu = StartStyle.Tiles10, ClockLines = 2,
            Start = new() { Shape = StartShape.Square, Icon = StartIcon.Meridian, IconSize = 20, IconColor = ColorF.White },
            Caption = Plain(0x15171B), CaptionText = ColorF.White,
            Backdrop = GradientFill.Linear(Rgb(0x0B1220), Rgb(0x123A66)), Ground = Rgb(0x0D1B30), GroundText = ColorF.White, Drawing = Drawings.Facets,
        };
    }
}
