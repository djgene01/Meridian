using CushtyUI.Hosting;
using Meridian.Native;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The bar along a screen: where to go at its start, what is open in its middle, how the computer is at its
/// end. Its upper edge is the day: a line from midnight to midnight with a mark at now.</summary>
public sealed partial class BarApp(Shell shell, MonitorSpot spot) : SkinnedApp
{
    /// <summary>The window, for the shell to place, raise and close.</summary>
    public AppWindow Own => Window;

    // All ids here are longs: the toolkit tells 6 from 6L, and the hover looks them up as longs.
    private const long LoadId = 1, TrayId = 2, StatusId = 3, ClockId = 4, DockId = 5, LauncherId = 6, OverviewId = 7, PlayId = 8, DesktopId = 9, TimerId = 10, DrawerId = 11, CollapseId = 12, MusicId = 13;
    private const float CollapseWide = 24;
    private readonly PointerState _pointer = new();
    private readonly WheelState _wheel = new();
    private readonly Dictionary<long, string> _names = [];
    private long _hovered;
    private double _previewAt = -1;

    public MonitorSpot Spot { get; set; } = spot;

    private bool IsMain => Spot.IsPrimary;

    protected override void Started(UiContext ui)
    {
        shell.Opened(this);
        if (!ui.IsHeadless)
        {
            Surface.Adopt(Window.Native.Window, false, Shell.Skin.Corner);
        }

        if (IsMain)
        {
            shell.AnchorStarted(ui);
        }
    }

    public override void OnClosed(UiContext ui) => shell.Closed(this);

    [Command]
    public void TakeHanded() => shell.TakeHanded();

    protected override void Render()
    {
        Theme theme = Colors;
        DateTime now = DateTime.Now;
        RenderAt(Now + (shell.Settings.ShowSeconds || shell.Countdowns.Count > 0
            ? 1.002 - (now.Millisecond / 1000.0)
            : 60.01 - now.Second - (now.Millisecond / 1000.0)));
        if (_previewAt >= 0)
        {
            At(_previewAt, PreviewCommand);
        }

        Skin skin = Skin;
        Root.Fill(theme.Surface).Gradient(skin.BarFill);
        if (skin.Part("bar") is { } painted)
        {
            Painted(painted, Context.Width, Context.Height, id: 960);
        }
        else if (skin.HasDayLine)
        {
            DayLine(theme, now);
        }
        else
        {
            Box().Absolute(0, 0).Size(Context.Width, skin.Frame).Fill(skin.IsChiselled ? skin.Light : theme.Border).HitTest(false).Decorative();
        }

        _names.Clear();
        Measure(skin);
        // Where all of it does not fit beside a centred dock, the ends keep their size and the dock scrolls in what is left.
        // A button that is flush in the corner leaves no room before it.
        StartButton button = Start(skin, theme);
        // A bar never takes the keyboard, so a panel over it can't tell that the bar was clicked: the bar says so. A
        // button takes its own click, and this is left with those on the empty parts.
        using (Grid().FillWidth().FillHeight().OnPointerMove(_pointer, HoverCommand)
            .OnClick(ClickEmptyCommand).OnContextMenu(ClickEmptyCommand).OnMiddleClick(ClickEmptyCommand).Focusable(false).Role(Role.Group).Label("Bar")
            .Columns(_isTight || skin.AppsAtStart ? [Track.Auto, Track.Fr(1), Track.Auto] : [Track.Fr(1), Track.Auto, Track.Fr(1)]).Pad(new Edges(button.Shape == StartShape.OuterRound && (button.Picture == null || StartButton.Load(button.Picture, button.Frames) == null) ? 0 : 4, 0, 4, 0)).Gap(skin.AppsAtStart ? 6 : 12).ItemsCenter())
        {
            Places(theme);
            Apps(theme);
            State(theme, now);
        }
    }

    private bool _isTight;

    private const long TrayEndId = 4_999;

    // How wide the button of an app with a window is where windows are named; 0 where they aren't.
    private float _nameWide;

    /// <summary>Shares out the bar: names give way first, then the ends, and last the dock scrolls.</summary>
    private void Measure(Skin skin)
    {
        const float Widest = 168, Narrowest = 84;
        int open = 0, idle = 0;
        foreach (DockItem item in shell.Dock)
        {
            if (IsHere(item))
            {
                (open, idle) = item.Windows.Count > 0 ? (open + 1, idle) : (open, idle + 1);
            }
        }

        // The right end is mostly text, so it needs more where Windows asks text to be larger.
        float grown = 1 + (0.4f * Math.Max(0, Context.TextScale - 1));
        float end = (shell.Countdowns.Count > 0 ? 80 : 0) + (IsMain
            ? ((420 + (shell.Playing != null ? 100 : 34)) * grown) + (shell.Settings.ShowTray ? shell.TrayIcons.Count * 28 : 0)
            : 320 * grown);
        float ends = 2 * Math.Max(end, _startWide + 80);
        if (skin.AppsAtStart)
        {
            int desktops = shell.DesktopRow.Names.Count;
            ends = end + (!IsMain ? 0 : shell.Playing != null ? 234 : 34) + 74 + Math.Max(36, _startWide) + (desktops > 1 ? desktops * 28 : 0);
        }

        float room = Context.Width - ends - (idle * (Step + 2)) - (PinsControlWide is > 0 and float control ? control + 2 : 0);
        _nameWide = 0;
        if (open > 0 && (shell.Settings.NameWindows ?? skin.NamesWindows))
        {
            float each = Math.Min((room / open) - 2, Widest);
            // Larger text needs a wider button to show more than a letter or two.
            _nameWide = each < Narrowest * Math.Max(1, Context.TextScale) ? 0 : each;
        }

        _isTight = _nameWide == 0 && open * (Step + 2) > room;
    }

    // Narrower steps once there are many, so the ends keep their room.
    private float Step => shell.Dock.Count(shell.OnBar) > 22 ? 34 : 40;

    private bool HasPins => shell.Dock.Any(item => item.IsPinned);

    // The room of what stands before the apps: the drawer's button, or the way to put the pins in it.
    private float PinsControlWide => shell.Settings.PinsInDrawer ? Step : HasPins ? CollapseWide : 0;

    private void DayLine(Theme theme, DateTime now)
    {
        float width = Context.Width;
        float at = (float)(now.TimeOfDay.TotalDays * width);
        Box().Absolute(0, 0).Size(width, 1).Fill(theme.Border).HitTest(false).Decorative();
        Box().Absolute(0, 0).Size(at, 1).Fill(theme.MutedText.WithAlpha(0.7f)).HitTest(false).Decorative();
        Box().Absolute(Math.Clamp(at - 7, 0, width - 14), 0).Size(14, 2).Fill(theme.Accent).HitTest(false).Decorative();
    }

    // ---- Where to go -----------------------------------------------------------------------------------------------

    private void Places(Theme theme)
    {
        using (Row().FillWidth().Gap(4).ItemsCenter().MinWidth(0))
        {
            bool open = shell.IsOpen(PanelKind.Launcher, Spot);
            _names[LauncherId] = "Apps and search (Windows key)";
            _names[OverviewId] = "All windows (Win+Tab)";
            Skin skin = Skin;
            StartKey(theme, skin, Start(skin, theme), open);

            DesktopList desktops = shell.DesktopRow;
            if (desktops.Names.Count > 1)
            {
                using (Row(label: "Desktops").Gap(2).ItemsCenter().KeepSize())
                {
                    for (int i = 0; i < desktops.Names.Count; i++)
                    {
                        bool here = i == desktops.Current;
                        _names[100L + i] = desktops.Names[i];
                        using (Column(id: 100L + i, label: desktops.Names[i]).Size(26, 32).Center().Gap(3).Key(theme)
                            .OnClick(GoToDesktopCommand(i)).Role(Role.Button).Selected(here).RingsFocus())
                        {
                            Text($"{i + 1}").Font(skin.Figures).Small().TextColor(here ? theme.Text : theme.MutedText);
                            Box().Size(12, 2).Fill(here ? theme.Accent : ColorF.Transparent).Decorative();
                        }
                    }
                }
            }

            using (Row(id: OverviewId, label: "All windows").Height(32).PadX(8).ItemsCenter().Key(theme)
                .OnClick(OpenOverviewCommand).Role(Role.Button).RingsFocus().KeepSize())
            {
                Icon(Marks.Overview).Size(18).TextColor(theme.MutedText).Decorative();
            }

            if (!_isTight && !skin.AppsAtStart && _nameWide == 0 && Fronted() is { } front)
            {
                Text(front.Title).Small().Muted().Ellipsis().MinWidth(0).Margin(new Edges(6, 0, 0, 0));
            }
        }
    }

    private TaskWindow? Fronted()
    {
        foreach (TaskWindow window in shell.Windows)
        {
            if (window.Handle == shell.Front && (IsMain || window.Monitor == Spot.Handle))
            {
                return window;
            }
        }

        return null;
    }

    [Command]
    private void ClickEmpty() => shell.ClosePanel();

    [Command]
    private void OpenLauncher() => shell.Toggle(PanelKind.Launcher, Spot);

    [Command]
    private void OpenOverview() => shell.Toggle(PanelKind.Overview, Spot);

    [Command]
    private void GoToDesktop(int desktop) => shell.GoToDesktop(desktop);

    // ---- What is open ----------------------------------------------------------------------------------------------

    private bool IsHere(DockItem item)
    {
        if (!shell.OnBar(item))
        {
            return false;
        }

        if (IsMain || item.IsPinned)
        {
            return true;
        }

        foreach (TaskWindow window in item.Windows)
        {
            if (window.Monitor == Spot.Handle)
            {
                return true;
            }
        }

        return false;
    }

    private void Apps(Theme theme)
    {
        float step = Step;
        Skin skin = Skin;
        bool scrolls = _isTight || Skin.AppsAtStart;
        Container all = Row().Gap(2).ItemsCenter();
        using (scrolls ? all.FillWidth().MinWidth(0) : all.KeepSize())
        {
            // Outside what takes the drop, so the places a pin is dragged to are counted among apps alone.
            PinsControl(theme);
            Container dock = Row(id: DockId, label: "Apps").Gap(2).ItemsCenter().OnDrop(DropPinCommand);
            using (scrolls ? dock.Grow().MinWidth(0).ScrollX() : dock.KeepSize())
            {
                foreach (DockItem item in shell.Dock)
                {
                    if (!IsHere(item))
                    {
                        continue;
                    }

                    _names[item.Id] = item.Name;
                    bool front = false;
                    foreach (TaskWindow window in item.Windows)
                    {
                        front |= window.Handle == shell.Front;
                    }

                    bool open = item.Windows.Count > 0, isNamed = open && _nameWide > 0;
                    bool wants = false;
                    foreach (TaskWindow window in item.Windows)
                    {
                        wants |= shell.Wants(window.Handle);
                    }

                    float high = Math.Min(36, Context.Height - 6);
                    Container button = isNamed
                        ? Row(id: item.Id, label: item.Name).Size(_nameWide, high).PadX(8).Gap(7).ItemsCenter()
                        : Column(id: item.Id, label: item.Name).Size(step, high).Center().Gap(3);
                    button.KeepSize().Key(theme, front, raised: open);
                    if (open && !front && skin.TaskFill is { } task)
                    {
                        button.Fill(task);
                    }
                    else if (isNamed && !skin.IsChiselled)
                    {
                        // Where nothing stands out, a line says where one window ends and the next begins.
                        button.Border(1, front ? ColorF.Transparent : theme.Border);
                    }

                    Inks inks = skin.HeldInksOr(theme, front);
                    PartLook? look = !open ? null : (wants && !front ? skin.Part("taskAttention") : null) ?? skin.Part(front ? "taskActive" : "task");
                    if (look != null)
                    {
                        button.Fill(ColorF.Transparent).HoverFill(ColorF.Transparent).PressedFill(ColorF.Transparent).Border(0, ColorF.Transparent);
                    }
                    else if (wants && !front)
                    {
                        // A window asking to be looked at, where the theme paints nothing of its own for it.
                        button.Fill(theme.Warning.WithAlpha(0.35f)).Border(1, theme.Warning);
                    }

                    using (button
                        .OnClick(PressCommand(item.Id)).OnMiddleClick(StartAnotherCommand(item.Id)).OnContextMenu(OpenMenuCommand(item.Id))
                        .Draggable(item.IsPinned ? item.Id : null, DragAxis.Horizontal)
                        .Role(Role.Button).Selected(front).RingsFocus())
                    {
                        if (look != null)
                        {
                            float wide = isNamed ? _nameWide : step, pad = isNamed ? 8 : 0;
                            Painted(look, wide, high, pad, 0, 961);
                            if (!front && !wants && skin.Part("taskHover") is { } over)
                            {
                                Painted(over, wide, high, pad, 0, 962).ShowOnHover();
                            }
                        }

                        AppIcon(item.Icon, isNamed ? 20 : 24, front);
                        if (isNamed && look != null)
                        {
                            using (Column().Grow().MinWidth(0))
                            {
                                Words(NameOf(item), look, inks.Text, null, false);
                            }
                        }
                        else if (isNamed)
                        {
                            Text(NameOf(item)).Small().Bold(front && skin.IsChiselled).TextColor(inks.Text).Ellipsis().Grow().MinWidth(0);
                        }
                        else if (open || _nameWide == 0)
                        {
                            // Beside named windows there are no lines under icons, so those of apps not running sit in the middle.
                            Running(inks, item.Windows.Count, front);
                        }
                    }
                }
            }
        }
    }

    private void PinsControl(Theme theme)
    {
        if (shell.Settings.PinsInDrawer)
        {
            bool open = shell.IsOpen(PanelKind.Pins, Spot);
            _names[DrawerId] = "Pinned apps";
            using (Column(id: DrawerId, label: "Pinned apps").Size(Step, 36).Center().KeepSize().Key(theme, open)
                .OnClick(OpenDrawerCommand).Role(Role.Button).RingsFocus())
            {
                Icon(Marks.Drawer).Size(20).TextColor(Skin.HeldInksOr(theme, open).Text).Decorative();
            }
        }
        else if (HasPins)
        {
            _names[CollapseId] = "Collapse pinned apps";
            using (Column(id: CollapseId, label: "Collapse pinned apps").Size(CollapseWide, 32).Center().KeepSize().Key(theme)
                .OnClick(CollapsePinsCommand).Role(Role.Button).RingsFocus())
            {
                Icon(Marks.Tuck).Size(14).TextColor(theme.MutedText).Decorative();
            }
        }
    }

    [Command]
    private void OpenDrawer() => shell.Toggle(PanelKind.Pins, Spot, CentreOf(DrawerId));

    [Command]
    private void CollapsePins()
    {
        _hovered = 0;
        shell.ClosePreview();
        shell.SetPinsInDrawer(true);
    }

    private static string NameOf(DockItem item) => item.Windows.Count == 1 ? item.Windows[0].Title : $"{item.Windows.Count} {item.Name}";

    // One dash a window, up to three; the window in front has the accent.
    private void Running(Inks inks, int windows, bool front)
    {
        using (Row().Height(2).Gap(2).Decorative())
        {
            for (int i = 0; i < Math.Min(windows, 3); i++)
            {
                Box(id: i + 1).Size(windows == 1 ? 14 : 6, 2).Fill(front ? inks.Accent : inks.Muted);
            }
        }
    }

    private DockItem? ItemOf(long id)
    {
        foreach (DockItem item in shell.Dock)
        {
            if (item.Id == id)
            {
                return item;
            }
        }

        return null;
    }

    private float CentreOf(ElementId id)
    {
        RectF box = BoundsOf(id);
        return Shell.Margin + box.X + (box.Width / 2);
    }

    [Command]
    private void Press(long id)
    {
        _hovered = 0;
        shell.ClosePreview();
        if (ItemOf(id) is { } item)
        {
            shell.Press(item);
        }
    }

    [Command]
    private void StartAnother(long id)
    {
        if (ItemOf(id)?.App is { } app)
        {
            shell.Launch(app);
        }
    }

    [Command]
    private void OpenMenu(long id)
    {
        _hovered = 0;
        if (ItemOf(id) is { } item)
        {
            shell.OpenMenu(item, Spot, CentreOf(id));
        }
    }

    [Command]
    private void DropPin()
    {
        shell.MovePin(Drag.Payload, Drag.Slot);
    }

    [Command]
    private void Hover()
    {
        long over = 0;
        if (_pointer.Inside)
        {
            foreach (long id in _names.Keys)
            {
                RectF box = BoundsOf(id);
                if (_pointer.WindowPoint.X >= box.X && _pointer.WindowPoint.X < box.X + box.Width)
                {
                    over = id;
                    break;
                }
            }
        }

        if (over == _hovered)
        {
            return;
        }

        // Once one shows, the next follows the pointer at once.
        _hovered = over;
        _previewAt = over == 0 ? -1 : Now + (shell.PreviewIsOpen ? 0.02 : 0.45);
    }

    [Command]
    private void Preview()
    {
        _previewAt = -1;
        if (_hovered != 0 && _names.TryGetValue(_hovered, out string? name))
        {
            shell.ShowPreview(_hovered, name, ItemOf(_hovered), Spot, CentreOf(_hovered), BoundsOf(_hovered).Width / 2);
        }
    }

    // ---- How the computer is ---------------------------------------------------------------------------------------

    private void State(Theme theme, DateTime now)
    {
        Skin skin = Skin;
        Container end = Row(id: TrayEndId).Gap(2).ItemsCenter().JustifyEnd().MinWidth(0);
        PartLook? tray = skin.Part("tray");
        if (tray != null)
        {
            end.Height(Context.Height).PadX(6).OnResize(TraySizedCommand);
            if (tray.Left is { } divider)
            {
                end.BorderStart(1, divider);
            }
        }
        else if (!skin.AppsAtStart)
        {
            end.FillWidth();
        }
        else if (skin.IsChiselled)
        {
            end.Height(36).PadX(2).Edge(skin, Relief.Sunken);
        }
        else if (skin.StateFill != null)
        {
            end.Height(skin.BarHeight).PadX(4).Gradient(skin.StateFill).BorderStart(1, theme.Border);
        }

        using (end)
        {
            if (tray != null && _trayWide > 0)
            {
                Painted(tray with { Left = null }, _trayWide, Context.Height, 6, 0, 963);
            }

            if (!skin.AppsAtStart)
            {
                Spacer();
            }

            if (IsMain && !_isTight)
            {
                Music(theme);
            }

            if (IsMain && !_isTight && shell.Settings.ShowLoad && shell.Load is { } load)
            {
                using (Button(theme, LoadId, PanelKind.Load, "Load on the computer", OpenLoadCommand))
                {
                    Plot(shell.CpuPast, 1.25f, 0.12f).Size(44, 18).TextColor(InksOf(PanelKind.Load).Muted).Decorative();
                    Text($"{load.Cpu * 100:0}%").Font(skin.Figures).Small().TextColor(InksOf(PanelKind.Load).Text).MinWidth(30).TextAlign(TextAlign.End);
                }
            }

            if (IsMain && shell.TrayIcons.Count > 0)
            {
                if (shell.Settings.ShowTray)
                {
                    foreach (TrayIcon icon in shell.TrayIcons)
                    {
                        _names[5000 + icon.Key] = icon.Tip.Length > 0 ? icon.Tip : "Unnamed";
                        using (Column(id: 5000 + icon.Key, label: icon.Tip).Size(26, 32).Center().Key(theme)
                            .OnClick(ClickTrayCommand(icon.Key)).OnContextMenu(MenuTrayCommand(icon.Key)).Role(Role.Button).RingsFocus())
                        {
                            Image(Dressed(icon.Icon!, 16)).Size(16).Fit(ImageFit.Contain).Decorative();
                        }
                    }
                }
                else
                {
                    using (Button(theme, TrayId, PanelKind.Tray, "Icons of running apps", OpenTrayCommand))
                    {
                        Icon(Marks.Up).Size(16).TextColor(InksOf(PanelKind.Tray).Muted).Decorative();
                    }
                }
            }

            using (Button(theme, StatusId, PanelKind.Quick, "Quick settings", OpenQuickCommand).OnWheel(_wheel, TurnVolumeCommand))
            {
                ColorF ink = InksOf(PanelKind.Quick).Text;
                NetworkState network = shell.Network;
                Icon(!network.IsConnected ? Marks.Offline : network.IsWireless ? Marks.Wifi[Math.Clamp(network.Bars - 1, 0, 3)] : Marks.Cable)
                    .Size(18).TextColor(ink).Decorative();
                AudioState sound = shell.Sound;
                Icon(!sound.HasDevice || sound.Muted || sound.Level < 0.005f ? Marks.Silent : sound.Level < 0.5f ? Marks.Quiet : Marks.Loud)
                    .Size(18).TextColor(ink).Decorative();
                if (shell.Battery.HasBattery)
                {
                    BatteryState battery = shell.Battery;
                    ColorF level = battery.Level < 0.15f && !battery.IsCharging && !shell.IsOpen(PanelKind.Quick, Spot) ? theme.Error : ink;
                    BatteryMark(battery, level, battery.IsCharging ? InksOf(PanelKind.Quick).Accent : level);
                    Text($"{battery.Level * 100:0}%").Font(skin.Figures).Small().TextColor(level);
                }
            }

            if (shell.Countdowns.Count > 0)
            {
                Countdown next = shell.Countdowns[0];
                using (Button(theme, TimerId, PanelKind.Day, next.Name.Length > 0 ? $"Timer: {next.Name}" : "Timer", OpenDayCommand))
                {
                    Inks inks = InksOf(PanelKind.Day);
                    Icon(Marks.Timer).Size(16).TextColor(inks.Accent).Decorative();
                    Text(next.Shown).Font(skin.Figures).TextColor(inks.Text);
                }
            }

            using (Button(theme, ClockId, PanelKind.Day, "Calendar and notices", OpenDayCommand))
            {
                Inks inks = InksOf(PanelKind.Day);
                ColorF faint = tray?.Text ?? inks.Muted, ink = tray?.Text ?? inks.Text;
                float size = skin.Figures != null ? 16 : theme.FontSize;
                string time = shell.Settings.ShowSeconds ? $"{now:T}" : $"{now:t}";
                if (skin.ClockLines == 2 && Context.Height >= 36)
                {
                    using (Column().ItemsCenter())
                    {
                        Text(time).Font(skin.Figures).Caption().TextColor(ink);
                        Text($"{now:d}").Caption().TextColor(faint);
                    }
                }
                else
                {
                    Text($"{now:ddd d MMM}").Small().TextColor(faint);
                    Text(time).Font(skin.Figures).FontSize(size).TextColor(ink);
                }
            }

            _names[DesktopId] = "Show the desktop";
            using (Column(id: DesktopId, label: "Show the desktop").Size(24, 32).Center().Key(theme).KeepSize()
                .OnClick(ShowDesktopCommand).Role(Role.Button).RingsFocus())
            {
                Box().Size(1, 16).Fill(theme.MutedText).Decorative();
            }
        }
    }

    // Play or pause and the song's name while something is loaded; else the way to the music.
    private void Music(Theme theme)
    {
        if (shell.Playing is not { } playing)
        {
            using (Button(theme, MusicId, PanelKind.Music, "Music", OpenMusicCommand))
            {
                Icon(Marks.Note).Size(16).TextColor(InksOf(PanelKind.Music).Muted).Decorative();
            }

            return;
        }

        _names[PlayId] = playing.IsPlaying ? "Pause" : "Play";
        using (Column(id: PlayId, label: playing.IsPlaying ? "Pause" : "Play").Size(32).Center().Key(theme).KeepSize()
            .OnClick(PlayCommand).Role(Role.Button).RingsFocus())
        {
            Icon(playing.IsPlaying ? Marks.Pause : Marks.Play).Size(14).TextColor(theme.Text).Decorative();
        }

        bool open = shell.IsOpen(PanelKind.Music, Spot);
        _names[MusicId] = playing.Artist.Length > 0 ? $"Music: {playing.Title}, {playing.Artist}" : $"Music: {playing.Title}";
        using (Row(id: MusicId, label: "Music").Height(32).MaxWidth(200).PadX(8).ItemsCenter().Key(theme, open).MinWidth(56)
            .OnClick(OpenMusicCommand).Role(Role.Button).RingsFocus())
        {
            Text(playing.Title).Small().TextColor(InksOf(PanelKind.Music).Muted).Ellipsis().MinWidth(0);
        }
    }

    private float _trayWide;

    [Command]
    private void TraySized()
    {
        float wide = LaidOutBoundsOf(TrayEndId).Width;
        if (Math.Abs(wide - _trayWide) > 0.5f)
        {
            _trayWide = wide;
            Invalidate();
        }
    }

    [Command]
    private void OpenMusic() => shell.Toggle(PanelKind.Music, Spot, CentreOf(MusicId));

    private Inks InksOf(PanelKind kind) => Skin.HeldInksOr(Colors, shell.IsOpen(kind, Spot));

    private void BatteryMark(BatteryState battery, ColorF ink, ColorF fill)
    {
        using (Column().Size(22, 11).Border(1.4f, ink).Radius(2).Pad(2.5f).ItemsStart().Decorative())
        {
            Box().Size(Math.Max(1.5f, 17 * battery.Level), 6).Fill(fill);
        }
    }

    private Container Button(Theme theme, long id, PanelKind kind, string name, Command open)
    {
        _names[id] = name;
        return Row(id: id, label: name).Height(32).PadX(8).Gap(8).ItemsCenter().Key(theme, shell.IsOpen(kind, Spot)).KeepSize()
            .OnClick(open).Role(Role.Button).RingsFocus();
    }

    [Command]
    private void Play() => shell.Send(MediaAct.PlayPause);

    [Command]
    private void OpenLoad() => shell.Toggle(PanelKind.Load, Spot, CentreOf(LoadId));

    [Command]
    private void OpenTray() => shell.Toggle(PanelKind.Tray, Spot, CentreOf(TrayId));

    [Command]
    private void OpenQuick() => shell.Toggle(PanelKind.Quick, Spot);

    [Command]
    private void OpenDay() => shell.Toggle(PanelKind.Day, Spot);

    [Command]
    private void ShowDesktop() => shell.ShowDesktop();

    [Command]
    private void TurnVolume() => shell.SetLevel(Math.Clamp(shell.Sound.Level + (_wheel.Delta.Y > 0 ? -0.02f : 0.02f), 0, 1));

    private TrayIcon? TrayOf(long key)
    {
        foreach (TrayIcon icon in shell.TrayIcons)
        {
            if (icon.Key == key)
            {
                return icon;
            }
        }

        return null;
    }

    [Command]
    private void ClickTray(long key)
    {
        if (TrayOf(key) is { } icon)
        {
            shell.Click(icon, false, false);
        }
    }

    [Command]
    private void MenuTray(long key)
    {
        if (TrayOf(key) is { } icon)
        {
            shell.Click(icon, true, false);
        }
    }
}
