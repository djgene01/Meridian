using CushtyUI.Hosting;
using Meridian.Native;
using Meridian.Services;
using Meridian.Ui;

namespace Meridian;

public enum PanelKind
{
    None,
    Launcher,
    Quick,
    Day,
    Load,
    Tray,
    Menu,
    Overview,
    Pins,
    Music,
    Run,
}

public sealed partial class Shell
{
    /// <summary>The theme in use, which also says how high the bar is and what is left free round it.</summary>
    public static Skin Skin { get; private set; } = Skins.Meridian;

    /// <summary>From the bar's top edge to the panel over it, and round the sides.</summary>
    public static float Margin => Skin.Margin;

    private readonly List<App> _surfaces = [];
    private readonly List<BarApp> _bars = [];
    private BarApp? _anchor;
    private UiContext? _ui;

    /// <summary>The text size Windows asks for, as a multiple.</summary>
    public float TextScale => _ui?.TextScale ?? 1;
    private PanelApp? _panel;
    private PreviewApp? _preview;
    private SettingsApp? _settings;
    private NoticeApp? _notice;

    public Theme Theme { get; private set; } = Look.Make(Skins.Meridian, LookMode.Dark, 0, null).Panels;

    private Theme BarTheme { get; set; } = Look.Make(Skins.Meridian, LookMode.Dark, 0, null).Bar;

    public PanelKind OpenKind => _panel?.Kind ?? PanelKind.None;

    public MonitorSpot? OpenOn => _panel?.Spot;

    public bool PreviewIsOpen => _preview != null;

    /// <summary>The bar on the main screen, which lives as long as the shell does.</summary>
    public BarApp MakeAnchor(MonitorSpot spot) => _anchor = new BarApp(this, spot);

    public static WindowOptions BarOptions(MonitorSpot spot) => new()
    {
        Title = "Meridian",
        Frame = WindowFrame.None,
        Owned = false,
        TopMost = true,
        Resizable = false,
        X = spot.Bounds.Left + (int)(Margin * spot.Scale),
        Y = BarTop(spot),
        Width = (int)(spot.Bounds.Width / spot.Scale) - (int)(Margin * 2),
        Height = (int)Skin.BarHeight,
    };

    public static int BarTop(MonitorSpot spot) => spot.Bounds.Bottom - (int)((Skin.BarHeight + Skin.Under) * spot.Scale);

    public void AnchorStarted(UiContext ui)
    {
        _ui = ui;
        ApplyLook();
        Start();
        OpenDesks();
        OpenOtherBars();
    }

    public void Opened(App surface)
    {
        _surfaces.Add(surface);
        surface.Theme = surface is BarApp ? BarTheme : Theme;
        if (surface is BarApp bar)
        {
            _bars.Add(bar);
        }
        else if (surface is DeskApp desk)
        {
            _desks.Add(desk);
            _deskCount = _desks.Count;
        }
    }

    public void Closed(App surface)
    {
        _surfaces.Remove(surface);
        if (surface is BarApp bar)
        {
            _bars.Remove(bar);
        }
        else if (surface is DeskApp desk)
        {
            _desks.Remove(desk);
            _deskCount = _desks.Count;
        }

        if (surface == _panel)
        {
            if (_panel.Kind == PanelKind.Load)
            {
                DropSummary();
            }

            _panel = null;
        }

        if (surface == _preview)
        {
            _preview = null;
        }

        if (surface == _settings)
        {
            _settings = null;
        }

        if (surface == _notice)
        {
            _notice = null;
        }

        Refresh();
    }

    public void Refresh(bool desks = true)
    {
        foreach (App surface in _surfaces)
        {
            if (desks || surface is not DeskApp)
            {
                surface.Invalidate();
            }
        }
    }

    public void ApplyLook()
    {
        Skin was = Skin;
        Skin = Skins.Of(Settings.Theme);
        (Theme, BarTheme) = Look.Make(Skin, Settings.Look, Settings.Accent, _ui?.SystemAccent);
        foreach (App surface in _surfaces)
        {
            surface.Theme = surface is BarApp ? BarTheme : Theme;
        }

        ArrangeDesk();
        ReadBackdrops();
        Refresh();
        if (was != Skin && !IsDry && _anchor?.Own.IsOpen == true)
        {
            // The bar's place, height and corners are the theme's too.
            // They move rather than open again: a window that opens takes the keyboard from the settings.
            ClosePanel();
            foreach (BarApp bar in _bars)
            {
                Surface.Shape(bar.Own.Native.Window, Skin.Corner);
                Place(bar);
            }
        }
    }

    public void SetTheme(string id)
    {
        Settings.Theme = id;
        Save();
        ApplyLook();
    }

    public ColorF? WindowsAccent => _ui?.SystemAccent;

    private void OpenOtherBars()
    {
        // A run off screen has one bar, unless every screen is asked for.
        if (!Settings.BarOnEveryScreen || (IsDry && Environment.GetEnvironmentVariable("MERIDIAN_SCREENS") == null))
        {
            return;
        }

        // A screen with no strip kept free has nowhere for a bar that isn't over somebody's window.
        // A test tells the bars apart by their titles.
        int bar = 1;
        foreach (MonitorSpot spot in Monitors.All().Where(m => !m.IsPrimary && (m.BottomStrip > 0 || IsDry)))
        {
            WindowOptions options = BarOptions(spot);
            _ui!.OpenWindow(new BarApp(this, spot), IsDry ? options with { Title = $"Meridian {++bar}" } : options);
        }
    }

    /// <summary>Puts the bars where the screens are now: one came, went, or changed its size or scale.</summary>
    public void ScreensChanged()
    {
        if (IsDry || _anchor == null)
        {
            return;
        }

        ClosePanel();
        RememberFront();
        foreach (BarApp bar in _bars.Where(b => b != _anchor).ToArray())
        {
            bar.Own.Close();
        }

        CloseDesks();
        _anchor.Spot = Monitors.All()[0];
        Place(_anchor);
        OpenDesks();
        OpenOtherBars();
    }

    private static void Place(BarApp bar)
    {
        MonitorSpot spot = bar.Spot;
        Win.SetWindowPos(
            bar.Own.Native.Window, Win.TopMost,
            spot.Bounds.Left + (int)(Margin * spot.Scale), BarTop(spot),
            spot.Bounds.Width - (int)(Margin * 2 * spot.Scale), (int)(Skin.BarHeight * spot.Scale), Win.SwpNoActivate);
    }

    /// <summary>Hides the bar of a screen that an app fills, and shows the others.</summary>
    private void StepAside()
    {
        if (IsDry)
        {
            return;
        }

        // Windows hands the keyboard to a bar when the last other window of the shell closes; a bar has no use for it.
        nint front = Win.GetForegroundWindow();
        if (_bars.Exists(bar => bar.Own.Native.Window == front))
        {
            GiveBack();
        }

        foreach (BarApp bar in _bars)
        {
            bool shows = bar.Spot.Handle != _fullScreen;
            nint hwnd = bar.Own.Native.Window;
            if (Win.IsWindowVisible(hwnd) != shows)
            {
                Win.ShowWindowAsync(hwnd, shows ? 8 : 0);
            }

            // The first window of the process can start without it, and Windows takes it away now and then.
            if (shows && (Win.GetWindowLong(hwnd, Win.GwlExStyle) & Win.ExTopMost) == 0)
            {
                Win.SetWindowPos(hwnd, Win.TopMost, 0, 0, 0, 0, Win.SwpNoSize | Win.SwpNoMove | Win.SwpNoActivate);
            }
        }
    }

    // ---- Panels ---------------------------------------------------------------------------------------------------

    /// <summary>When the start menu was last asked for, off screen only: the time to its first picture is read from it.</summary>
    public long MenuAsked { get; private set; }

    /// <summary>Notes how long the menu took to be painted the first time, for a test that chose its folder.</summary>
    public void NoteMenuShown(object style)
    {
        if (MenuAsked != 0)
        {
            NoteDry($"shown {style} {System.Diagnostics.Stopwatch.GetElapsedTime(MenuAsked).TotalMilliseconds:0} ms", "times.txt");
            MenuAsked = 0;
        }
    }

    public bool IsOpen(PanelKind kind, MonitorSpot spot) => _panel?.Kind == kind && _panel.Spot.Handle == spot.Handle;

    public void Toggle(PanelKind kind, MonitorSpot spot, float centre = 0)
    {
        if (IsOpen(kind, spot))
        {
            ClosePanel();
            return;
        }

        if (IsDry && kind == PanelKind.Launcher)
        {
            MenuAsked = System.Diagnostics.Stopwatch.GetTimestamp();
        }

        PanelApp panel = kind switch
        {
            PanelKind.Launcher => new LauncherApp(this),
            PanelKind.Run => new RunApp(this),
            PanelKind.Quick => new QuickApp(this),
            PanelKind.Day => new DayApp(this),
            PanelKind.Load => new LoadApp(this),
            PanelKind.Overview => new OverviewApp(this),
            PanelKind.Pins => new PinsApp(this) { Centre = centre },
            PanelKind.Music => new MusicApp(this) { Centre = centre },
            _ => new TrayApp(this),
        };
        Open(panel, spot, centre);
    }

    /// <summary>The Load panel, opened at its summary.</summary>
    public void ShowSummary(MonitorSpot spot) => Open(new LoadApp(this) { ShowsSummary = true }, spot, 0);

    public void OpenMenu(DockItem item, MonitorSpot spot, float centre) => Open(new MenuApp(this, item), spot, centre);

    private void Open(PanelApp panel, MonitorSpot spot, float centre)
    {
        RememberFront();
        ClosePanel(givesBack: false);
        ClosePreview();
        if (_ui == null)
        {
            return;
        }

        panel.Spot = spot;
        _panel = panel;
        if (panel.Kind == PanelKind.Quick)
        {
            ReadQuick();
        }
        else if (panel.Kind == PanelKind.Launcher)
        {
            Pool("Recent files", ReadRecent);
        }
        else if (panel.Kind == PanelKind.Load)
        {
            Pool("Processes", ReadProcesses);
        }
        else if (panel.Kind == PanelKind.Music)
        {
            ScanMusic();
        }

        _ui.OpenWindow(panel, panel.Kind == PanelKind.Overview
            ? OverviewApp.Options(spot)
            : panel.OpensAt is { } at
            ? AtPoint(spot, at, panel.Width, panel.Height + panel.Room(Skin), panel.Name)
            : OverBar(spot, panel.Side, centre, panel.Width, panel.Height + panel.Room(Skin), panel.Name));
        Refresh();
    }

    /// <summary>A window over the bar: at its start, at its end, or over a point of it, and always within the screen.</summary>
    public static WindowOptions OverBar(MonitorSpot spot, PanelSide side, float centre, float width, float height, string title)
    {
        float screen = spot.Bounds.Width / spot.Scale;
        float left = side switch
        {
            PanelSide.Start => Margin,
            PanelSide.End => screen - Margin - width,
            _ => Math.Clamp(centre - (width / 2), Margin, screen - Margin - width),
        };
        return new WindowOptions
        {
            Title = title,
            Frame = WindowFrame.None,
            Owned = false,
            TopMost = true,
            Resizable = false,
            X = spot.Bounds.Left + (int)(left * spot.Scale),
            // Rounded up, as the window's own height is: rounded down it lay a pixel over the bar at 125%.
            Y = BarTop(spot) - (int)MathF.Ceiling((Margin + height) * spot.Scale),
            Width = (int)width,
            Height = (int)height,
        };
    }

    private static WindowOptions AtPoint(MonitorSpot spot, POINT at, float width, float height, string title) =>
        OverBar(spot, PanelSide.Start, 0, width, height, title) with
        {
            X = Math.Min(at.X, spot.Bounds.Right - (int)((width + 4) * spot.Scale)),
            Y = Math.Max(spot.Bounds.Top, Math.Min(at.Y, BarTop(spot) - (int)((Margin + height) * spot.Scale))),
        };

    /// <summary>A window that belongs to the panel that is open, a submenu of it.</summary>
    public void OpenExtra(App app, WindowOptions options) => _ui?.OpenWindow(app, options);

    public void ClosePanel() => ClosePanel(givesBack: true);

    private void ClosePanel(bool givesBack)
    {
        PanelApp? panel = _panel;
        _panel = null;
        if (panel?.Kind == PanelKind.Load)
        {
            DropSummary();
        }

        // Before it closes, while this process is still the one that may say who comes next.
        nint front = givesBack && !IsDry && panel?.Own.IsOpen == true ? Win.GetForegroundWindow() : 0;
        if (front != 0 && (front == panel!.Own.Native.Window || (panel is LauncherApp menu && menu.HoldsKeys(front))))
        {
            GiveBack();
        }

        panel?.Leave();
    }

    // The window that had the keyboard before a panel took it.
    private nint _before;

    // The settings are a window like any other here; bars and panels are not.
    private void RememberFront()
    {
        nint front = Win.GetForegroundWindow();
        if (!IsOwn(front) || IsDesk(front) || (_settings?.Own.IsOpen == true && _settings.Own.Native.Window == front))
        {
            _before = front;
        }
    }

    private static bool IsOwn(nint hwnd)
    {
        Win.GetWindowThreadProcessId(hwnd, out uint process);
        return process == Environment.ProcessId;
    }

    /// <summary>Gives the keyboard back to the app that had it, or the one now on top, or the desktop.</summary>
    private void GiveBack()
    {
        nint to = _before;
        if (to == 0 || !Win.IsWindow(to) || !Win.IsWindowVisible(to) || Win.IsIconic(to) || Win.CloakOf(to) != 0)
        {
            to = Windows.FirstOrDefault(w => !w.IsMinimized && !IsOwn(w.Handle))?.Handle ?? 0;
            to = to != 0 ? to : DeskWindow() is not 0 and nint desk ? desk : Win.GetShellWindow();
        }

        _before = 0;
        WindowList.ForceForeground(to);
    }

    /// <summary>The screen the pointer is on, where a key opens things.</summary>
    private static MonitorSpot Here()
    {
        Win.GetCursorPos(out POINT at);
        return Monitors.Read(Win.MonitorFromPoint(at, 2)) ?? Monitors.All()[0];
    }

    private MonitorSpot BarHere()
    {
        MonitorSpot here = Here();
        return _bars.Find(b => b.Spot.Handle == here.Handle)?.Spot ?? _anchor!.Spot;
    }

    public void ToggleLauncherHere() => Toggle(PanelKind.Launcher, BarHere());

    public void ToggleOverviewHere() => Toggle(PanelKind.Overview, Here());

    // ---- Previews, notices, settings ------------------------------------------------------------------------------

    /// <summary>Shows what the pointer rests on: an app's windows, or the name of something else on the bar.</summary>
    public void ShowPreview(long about, string name, DockItem? item, MonitorSpot spot, float centre, float half)
    {
        if (_preview?.About == about || _ui == null || _panel != null)
        {
            return;
        }

        ClosePreview();
        _preview = new PreviewApp(this, about, name, item, spot, centre, half);
        (float width, float height) = PreviewApp.SizeOf(name, item, spot);
        _ui.OpenWindow(_preview, OverBar(spot, PanelSide.Centre, centre, width, height, "Preview"));
    }

    public void ClosePreview()
    {
        PreviewApp? preview = _preview;
        _preview = null;
        if (preview?.Own.IsOpen == true)
        {
            preview.Own.Close();
        }
    }

    private void ShowNotice(Notice notice)
    {
        if (_ui == null || _anchor == null)
        {
            return;
        }

        if (_notice != null)
        {
            _notice.Show(notice);
            return;
        }

        _notice = new NoticeApp(this, notice);
        _ui.OpenWindow(_notice, OverBar(_anchor.Spot, PanelSide.End, 0, NoticeApp.Wide, NoticeApp.High + SkinnedApp.FrameRoom(Skin), "Notice"));
    }

    /// <summary>The settings, at the wallpapers.</summary>
    public void OpenWallpapers()
    {
        OpenSettings();
        _settings?.ShowAt("wallpaper");
    }

    public void OpenSettings()
    {
        // First the window, then the panel goes: the keyboard passes from one to the other.
        if (_settings != null)
        {
            _settings.Own.Raise();
            ClosePanel(givesBack: false);
            return;
        }

        // In the middle of the screen in use, and never larger than what the bar leaves of it.
        MonitorSpot spot = Here();
        const int Wide = 580;
        int room = (int)((BarTop(spot) - spot.Bounds.Top) / spot.Scale);
        int high = Math.Clamp(room - 48, 420, 700);
        _settings = new SettingsApp(this);
        _ui?.OpenWindow(_settings, new WindowOptions
        {
            Title = "Meridian settings", Owned = false, Frame = WindowFrame.Custom,
            X = spot.Bounds.Left + (int)((spot.Bounds.Width - (Wide * spot.Scale)) / 2),
            Y = spot.Bounds.Top + (int)((room - high) * spot.Scale / 2),
            Width = Wide, Height = high, MinWidth = 540, MinHeight = 420,
        });
        ClosePanel(givesBack: false);
    }

    public void BarOnEveryScreenChanged()
    {
        Save();
        ScreensChanged();
    }

    public void Quit()
    {
        Stop();
        _ui?.Quit();
    }
}
