using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The shell's settings, in a window of its own. Each takes effect at once.</summary>
public sealed partial class SettingsApp(Shell shell) : App
{
    /// <summary>The window, for the shell to place, raise and close.</summary>
    public AppWindow Own => Window;

    private Settings Settings => shell.Settings;

    protected override void Started(UiContext ui) => shell.Opened(this);

    public override void OnClosed(UiContext ui) => shell.Closed(this);

    protected override void Render()
    {
        Theme theme = Colors;
        Root.Fill(theme.Background);
        Shortcut(Keys.Escape, LeaveCommand);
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

        using (Column().FillWidth().Grow().MinHeight(0).ScrollY().Scrollbars().PadX(28).PadY(24).Gap(28))
        {
            Appearance(theme);
            using (Section("Bar"))
            {
                Choice(1, "Bar on every screen", "Otherwise only on the main one", Settings.BarOnEveryScreen);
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

                    Button("Quit Meridian", QuitCommand);
                }
            }
        }
    }

    private Container Section(string name)
    {
        Container section = Column(id: name[0], label: name).FillWidth().Gap(14);
        Text(name).Heading().HeadingLevel(2);
        return section;
    }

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
                        using (Column(id: i + 1, label: Look.AccentNames[i]).Width(72).PadY(10).Gap(8).ItemsCenter().Radius(Meridian.Ui.Look.Control)
                            .Fill(picked ? theme.Selection : ColorF.Transparent).HoverFill(theme.Hover).PressedFill(theme.Pressed)
                            .OnClick(AccentCommand(i)).Role(Role.RadioButton, picked).RingsFocus())
                        {
                            Box().Size(24, 24).Radius(Meridian.Ui.Look.Control).Fill(Meridian.Ui.Look.Swatch(i, dark, shell.WindowsAccent)).Decorative();
                            Text(Look.AccentNames[i]).Caption();
                        }
                    }
                }
            }
        }
    }

    private void Choice(int id, string name, string about, bool on)
    {
        using (Row(id: id).FillWidth().Gap(16).ItemsCenter())
        {
            using (Column().Grow().MinWidth(0).Gap(2))
            {
                Text(name);
                Text(about).Small().Muted().Wrap();
            }

            Switch(on, FlipCommand(id)).Label(name).Description(about);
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
