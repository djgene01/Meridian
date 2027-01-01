namespace Meridian.Ui;

/// <summary>One narrow column with a name set sideways down its edge, and submenus beside it.</summary>
public sealed partial class LauncherApp
{
    private const float ClassicRow = 40, StripWide = 26;

    private float ClassicHeight
    {
        get
        {
            bool later = Style == StartStyle.Classic98;
            int rows = 6 + (later ? 1 : 0) + (later && Shell.Settings.Pins is { Count: > 0 } ? 1 : 0);
            // Two to spare: at 125% and 150% the lines round up to a pixel more than their sum.
            return (rows * ClassicRow) + 9 + 18;
        }
    }

    private void Classic(Theme theme)
    {
        bool later = Style == StartStyle.Classic98;
        using (Row().FillWidth().Grow().MinHeight(0).Pad(1))
        {
            Strip(theme, later);
            using (Column().Grow().MinWidth(0).FillHeight())
            {
                SearchBox(theme, always: false);
                if (_powerOpen)
                {
                    PowerView(theme);
                }
                else if (IsSearching)
                {
                    Found(theme);
                }
                else
                {
                    using (Column(label: "Start menu").FillWidth().Grow().MinHeight(0).PadX(3).PadY(5).ScrollY())
                    {
                        if (later && Pinned() is { Count: > 0 } pinned)
                        {
                            Node(theme, new MenuNode("Favourites") { Mark = Marks.Folder, Sub = () => pinned }, ClassicRow, icon: 28);
                        }

                        Node(theme, new MenuNode("Programs") { Mark = Marks.Window, Sub = Programs }, ClassicRow, icon: 28);
                        Node(theme, new MenuNode("Documents") { Mark = Marks.Document, Sub = DocumentsMenu }, ClassicRow, icon: 28);
                        Node(theme, new MenuNode("Settings") { Mark = Marks.Sliders, Sub = SettingsMenu }, ClassicRow, icon: 28);
                        Node(theme, new MenuNode("Find") { Mark = Marks.Search, Open = Find }, ClassicRow, icon: 28);
                        Node(theme, Command("Run a command", "Run..."), ClassicRow, icon: 28);
                        Node(theme, MenuNode.Line, ClassicRow);
                        if (later)
                        {
                            Node(theme, new MenuNode("Log Off...") { Mark = Marks.SignOut, Open = () => AskToLeave(Leaving.SignOut) }, ClassicRow, icon: 28);
                        }

                        Node(theme, new MenuNode("Shut Down...") { Mark = Marks.Power, Open = ShowPower }, ClassicRow, icon: 28);
                    }
                }
            }
        }
    }

    /// <summary>The name, turned a quarter and read from the bottom up.</summary>
    private void Strip(Theme theme, bool later)
    {
        Skin skin = Skin;
        float high = Math.Max(120, ClassicHeight - 4);
        // Darkened, whatever the theme's colours, so that the white name reads on it.
        ColorF tone = skin.IsChiselled && !later ? skin.Shade : theme.Accent;
        ColorF top = ColorF.Over(tone, ColorF.Black.WithAlpha(0.45f)), foot = ColorF.Over(tone, ColorF.Black.WithAlpha(0.7f));
        PartLook? side = skin.Part("menuSide");
        using (Column(id: 92).Width(StripWide).KeepSize().FillHeight().Fill(side?.First ?? top)
            .Gradient(side != null ? side.Two : later ? GradientFill.Linear(top, foot) : null).Decorative())
        {
            // Turned about its middle, so it is placed where its middle ends up.
            Text("Meridian").FontSize(17).Bold().TextColor(side?.Text ?? ColorF.White).PadX(6)
                .Absolute((StripWide / 2) - (high / 2), (high / 2) - 18).Size(high, 36).Rotate(-90);
            if (later)
            {
                // What sets the later column apart: a light edge beside the lines, and three dots at its head.
                Box().Absolute(StripWide - 1, 0).Size(1, high).Fill(ColorF.White.WithAlpha(0.35f));
                for (int dot = 0; dot < 3; dot++)
                {
                    Box(id: 93 + dot).Absolute((StripWide / 2) - 2.5f, 9 + (dot * 9)).Size(5, 5).Radius(2.5f).Fill(ColorF.White.WithAlpha(0.85f - (dot * 0.25f)));
                }
            }
        }
    }

    private List<MenuNode> DocumentsMenu() =>
    [
        Folder("My documents", Marks.Folder, Environment.SpecialFolder.MyDocuments),
        Folder("My pictures", Marks.Picture, Environment.SpecialFolder.MyPictures),
        Folder("My music", Marks.Note, Environment.SpecialFolder.MyMusic),
        MenuNode.Line,
        .. RecentFiles(),
    ];

    private void Find()
    {
        _finding = true;
        Invalidate();
        Focus(FieldId);
    }
}
