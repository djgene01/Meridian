using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The shell's settings, in a window of its own. Each takes effect at once.</summary>
public sealed partial class SettingsApp(Shell shell) : SkinnedApp
{
    /// <summary>The window, for the shell to place, raise and close.</summary>
    public AppWindow Own => Window;

    private Settings Settings => shell.Settings;

    protected override void Started(UiContext ui)
    {
        shell.Opened(this);
        _isOpen = true;
        if (_opensAt is { } part)
        {
            ScrollIntoView(part);
        }
    }

    public override void OnClosed(UiContext ui) => shell.Closed(this);

    protected override void Render()
    {
        Theme theme = Colors;
        Root.Fill(theme.Background);
        Shortcut(Keys.Escape, LeaveCommand);
        if (Skin.Caption is { } strip)
        {
            PeriodTitle(strip);
        }
        else
        {
            using (TitleBar())
            {
                WindowButtons(TitleBarSide.Start);
                using (Row().Grow().PadX(12).Gap(10).ItemsCenter())
                {
                    Icon(Marks.Meridian).Size(16).TextColor(theme.Text).Decorative();
                    Text("Meridian settings").Small();
                }

                WindowButtons();
            }
        }

        using (Column().FillWidth().Grow().MinHeight(0).ScrollY().Scrollbars().PadX(28).PadY(24).Gap(28))
        {
            Themes(theme);
            if (Skin.Panels == null)
            {
                Appearance(theme);
            }

            WallpaperChoices(theme);
            DesktopIcons();
            Agents(theme);
            using (Section("Bar"))
            {
                Choice(1, "Bar on every screen", "Otherwise only on the main one", Settings.BarOnEveryScreen);
                Choice(8, "Names of windows", "Beside their icons, while there is room", Settings.NameWindows ?? Skin.NamesWindows);
                Choice(2, "Processor load", "The last minute as a line, beside the clock", Settings.ShowLoad);
                Choice(3, "Icons of running apps", "In the bar itself; otherwise behind an arrow", Settings.ShowTray);
                Choice(4, "Seconds", "On the clock", Settings.ShowSeconds);
            }

            using (Section("Keys"))
            {
                Choice(5, "Windows key", "Opens apps and search instead of the Start menu", Settings.WinKeyOpensLauncher);
                Choice(6, "Win+Tab", "Opens all windows instead of Task View", Settings.WinTabOpensOverview);
            }

            using (Section("Meridian"))
            {
                Choice(7, "Start with Windows", "Opens when you sign in", shell.StartsWithWindows);
                using (Row().FillWidth().Gap(16).ItemsCenter().PadTop(4))
                {
                    using (Column().Grow().MinWidth(0).Gap(2))
                    {
                        Text("Quit");
                        Text("Closes the bar and brings the Windows taskbar back").Small().Muted().Wrap();
                    }

                    Push("Quit Meridian", QuitCommand);
                }
            }
        }
    }

    /// <summary>The title strip as the theme's panels have it, with its buttons in the strip's own colours.</summary>
    private void PeriodTitle(GradientFill strip)
    {
        Theme theme = Colors;
        Skin skin = Skin;
        Container bar = TitleBar().Height(32).PadX(4).Gap(4).ItemsCenter();
        using (skin.CaptionIsCentred ? bar.Fill(theme.Surface).BorderBottom(1, theme.Border) : bar.Gradient(strip))
        {
            if (skin.CaptionIsCentred)
            {
                Box().Absolute(0, 8).Size(Context.Width - 8, 14).Gradient(strip).HitTest(false).Decorative();
            }

            using (Row().Grow().MinWidth(0).ItemsCenter())
            {
                Container name = Row().Height(24).PadX(8).Gap(8).ItemsCenter();
                using (skin.CaptionIsCentred ? name.Fill(theme.Surface) : name)
                {
                    Icon(Marks.Meridian).Size(16).TextColor(skin.CaptionText).Decorative();
                    Text("Meridian settings").Small().Bold(!skin.CaptionIsCentred).TextColor(skin.CaptionText);
                }
            }

            Container buttons = Row().Gap(4);
            using (skin.CaptionIsCentred ? buttons.Fill(theme.Surface) : buttons)
            {
                TitleButton(1, Marks.Minimize, "Minimize", MinimizeCommand);
                TitleButton(2, Marks.Maximize, "Maximize", MaximizeCommand);
                TitleButton(3, Marks.Close, "Close", LeaveCommand);
            }
        }
    }

    private void TitleButton(int id, VectorPath mark, string name, Command click)
    {
        Theme theme = Colors;
        Skin skin = Skin;
        bool plain = skin.IsChiselled || skin.CaptionIsCentred;
        Container button = Column(id: id, label: name).Size(24, 24).Center().OnClick(click).Role(Role.Button).RingsFocus();
        using (plain
            ? button.Key(theme, raised: true).Fill(theme.Surface)
            : button.Radius(skin.Control).HoverFill(skin.CaptionText.WithAlpha(0.2f)).PressedFill(skin.CaptionText.WithAlpha(0.32f)))
        {
            Icon(mark).Size(14).TextColor(plain ? theme.Text : skin.CaptionText).Decorative();
        }
    }

    [Command]
    private void Minimize() => Window.Minimize();

    [Command]
    private void Maximize() => Window.ToggleMaximize();

    private Container Section(string name)
    {
        Container section = Column(id: name[0], label: name).FillWidth().Gap(14);
        Text(name).Heading().HeadingLevel(2);
        return section;
    }

    private void Themes(Theme theme)
    {
        using (Section("Theme"))
        using (RadioGroup(label: "Theme").FillWidth())
        using (Grid().FillWidth().Columns([Track.Fr(1), Track.Fr(1)]).Gap(8))
        {
            for (int i = 0; i < Skins.All.Count; i++)
            {
                Skin skin = Skins.All[i];
                bool picked = skin.Id == Settings.Theme;
                Inks inks = Skin.HeldInksOr(theme, picked);
                using (Row(id: i + 1, label: skin.Name).FillWidth().Pad(8).Gap(12).ItemsCenter().Key(theme, picked)
                    .OnClick(PickThemeCommand(i)).Role(Role.RadioButton, picked).RingsFocus())
                {
                    Miniature(theme, skin);
                    using (Column().Grow().MinWidth(0).Gap(2))
                    {
                        Text(skin.Name).TextColor(inks.Text).Ellipsis();
                        Text(skin.About).Caption().TextColor(inks.Muted).Wrap();
                        if (skin.Year > 0)
                        {
                            Text($"{skin.Year}").Caption().TextColor(inks.Muted);
                        }
                    }
                }
            }
        }
    }

    /// <summary>A theme in small: a panel over the bar, in its own colours.</summary>
    private void Miniature(Theme theme, Skin skin)
    {
        (Theme panel, Theme bar) = Meridian.Ui.Look.Make(skin, Settings.Look, Settings.Accent, shell.WindowsAccent);
        ColorF edge = skin.IsChiselled ? skin.Shade : skin.FrameColor ?? panel.Border;
        int drawing = Settings.Wallpapers.GetValueOrDefault(skin.Id)?.Drawing ?? skin.Drawing;
        using (Column().Size(88, 58).KeepSize().Clip().Fill(skin.Ground ?? panel.Background).Border(1, theme.Border).Decorative())
        {
            if (shell.ThumbOf(skin, panel, drawing) is { } thumb)
            {
                Image(thumb).Absolute(0, 0).Size(86, 56).Fit(ImageFit.Cover);
            }
            else if (skin.Ground == null)
            {
                Box().Absolute(0, 0).Size(86, 56).Gradient(skin.Backdrop);
            }

            using (Column().Absolute(6, 6).Size(52, 32).Fill(panel.Surface).Border(1, edge).Radius(skin.Card / 3).Clip())
            {
                if (skin.Caption is { } caption)
                {
                    Box().Absolute(0, 0).Size(50, 7).Gradient(caption);
                }

                float top = skin.Caption == null ? 5 : 11;
                Box().Absolute(5, top).Size(30, 2).Fill(panel.Text);
                Box().Absolute(5, top + 5).Size(38, 2).Fill(panel.MutedText);
                Box().Absolute(5, top + 11).Size(18, 4).Fill(skin.RowFill ?? panel.Accent);
            }

            bool floats = skin.Margin > 0;
            using (Row().Absolute(floats ? 4 : 0, 44).Size(floats ? 78 : 86, floats ? 9 : 12).Fill(bar.Surface).Gradient(skin.BarFill)
                .Border(1, skin.IsChiselled ? skin.Light : bar.Border).Radius(floats ? 2 : 0).Clip())
            {
                Box().Absolute(2, 1).Size(skin.StartLabel != null ? 16 : 6, floats ? 5 : 8)
                    .Fill(skin.StartFill != null ? skin.StartHeld : bar.MutedText);
            }
        }
    }

    [Command]
    private void PickTheme(int which) => shell.SetTheme(Skins.All[which].Id);

    private void Appearance(Theme theme)
    {
        using (Section("Appearance"))
        {
            using (Segmented(label: "Light or dark"))
            {
                Segment("As Windows", Settings.Look == LookMode.FollowWindows, LookCommand(0), id: 1);
                Segment("Light", Settings.Look == LookMode.Light, LookCommand(1), id: 2);
                Segment("Dark", Settings.Look == LookMode.Dark, LookCommand(2), id: 3);
            }

            bool dark = theme.Text.Contrast(ColorF.Black) > theme.Text.Contrast(ColorF.White);
            using (Column().FillWidth().Gap(4))
            {
                Text("Accent");
                Text("Marks what is on, and what is now").Small().Muted();
            }

            using (RadioGroup(label: "Accent").Gap(8))
            {
                using (Row().Gap(4).WrapItems())
                {
                    for (int i = 0; i < Look.AccentNames.Length; i++)
                    {
                        bool picked = i == Settings.Accent;
                        using (Column(id: i + 1, label: Look.AccentNames[i]).Width(72).PadY(10).Gap(8).ItemsCenter().Key(theme, picked)
                            .OnClick(AccentCommand(i)).Role(Role.RadioButton, picked).RingsFocus())
                        {
                            Box().Size(24, 24).Radius(Skin.Control).Fill(Meridian.Ui.Look.Swatch(i, dark, shell.WindowsAccent)).Decorative();
                            Text(Look.AccentNames[i]).Caption();
                        }
                    }
                }
            }
        }
    }

    private void Choice(int id, string name, string about, bool on)
    {
        Theme theme = Colors;
        using (Row(id: id).FillWidth().Gap(16).ItemsCenter())
        {
            using (Column().Grow().MinWidth(0).Gap(2))
            {
                Text(name);
                Text(about).Small().Muted().Wrap();
            }

            // A sliding switch belongs to this century: before it, a box was ticked.
            if (!Skin.IsPeriod)
            {
                Switch(on, FlipCommand(id)).Label(name).Description(about);
            }
            else
            {
                Container box = Column(id: 1, label: name).Size(24, 24).Center().OnClick(FlipCommand(id)).Role(Role.Checkbox, on).RingsFocus();
                box.Description(about);
                using (box)
                {
                    Container square = Column().Size(16, 16).Center().Fill(theme.Field).Decorative();
                    using (Skin.IsChiselled ? square.Edge(Skin, Relief.Sunken) : square.Border(1, theme.Text))
                    {
                        if (on)
                        {
                            Icon(Marks.Check).Size(14).TextColor(theme.Text);
                        }
                    }
                }
            }
        }
    }

    [Command]
    private void Flip(int which)
    {
        switch (which)
        {
            case 1:
                Settings.BarOnEveryScreen = !Settings.BarOnEveryScreen;
                shell.BarOnEveryScreenChanged();
                return;
            case 2:
                Settings.ShowLoad = !Settings.ShowLoad;
                break;
            case 3:
                Settings.ShowTray = !Settings.ShowTray;
                break;
            case 4:
                Settings.ShowSeconds = !Settings.ShowSeconds;
                break;
            case 5:
                Settings.WinKeyOpensLauncher = !Settings.WinKeyOpensLauncher;
                break;
            case 6:
                Settings.WinTabOpensOverview = !Settings.WinTabOpensOverview;
                break;
            case 7:
                shell.SetStartsWithWindows(!shell.StartsWithWindows);
                return;
            case 8:
                Settings.NameWindows = !(Settings.NameWindows ?? Skin.NamesWindows);
                break;
            case 9:
                shell.SetDrawsDesktop(!Settings.DrawsDesktop);
                return;
            case 10:
                shell.SetDeskIcons(Settings.DeskIconSize, !Settings.ShowDeskIcons);
                return;
            case 11:
                bool inColours = !shell.WallpaperInColours;
                shell.SetWallpaper(own => own.InColours = inColours);
                return;
        }

        shell.Save();
        shell.Refresh();
    }

    [Command]
    private void Look0(int mode)
    {
        Settings.Look = (LookMode)mode;
        shell.Save();
        shell.ApplyLook();
    }

    private Command LookCommand(int mode) => Look0Command(mode);

    [Command]
    private void Accent(int accent)
    {
        Settings.Accent = accent;
        shell.Save();
        shell.ApplyLook();
    }

    [Command]
    private void Quit0() => shell.Quit();

    private Command QuitCommand => Quit0Command;

    [Command]
    private void Leave() => Window.Close();
}
