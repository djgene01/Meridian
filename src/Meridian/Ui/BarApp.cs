using CushtyUI.Hosting;
using CushtyUI.Imaging;
using Meridian.Native;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The bar along a screen: where to go at its start, what is open in its middle, how the computer is at its
/// end. Its upper edge is the day: a line from midnight to midnight with a mark at now.</summary>
public sealed partial class BarApp(Shell shell, MonitorSpot spot) : App
{
    /// <summary>The window, for the shell to place, raise and close.</summary>
    public AppWindow Own => Window;

    // All ids here are longs: the toolkit tells 6 from 6L, and the hover looks them up as longs.
    private const long LoadId = 1, TrayId = 2, StatusId = 3, ClockId = 4, DockId = 5, LauncherId = 6, OverviewId = 7, PlayId = 8;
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
            Surface.Adopt(Window.Native.Window, false, Surface.Corner.Round);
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
        RenderAt(Now + (shell.Settings.ShowSeconds
            ? 1.002 - (now.Millisecond / 1000.0)
            : 60.01 - now.Second - (now.Millisecond / 1000.0)));
        if (_previewAt >= 0)
        {
            At(_previewAt, PreviewCommand);
        }

        Root.Fill(theme.Surface);
        DayLine(theme, now);
        _names.Clear();
        _isTight = IsTight();
        // Where all of it does not fit beside a centred dock, the ends keep their size and the dock scrolls in what is left.
        using (Grid().FillWidth().FillHeight().OnPointerMove(_pointer, HoverCommand)
            .Columns(_isTight ? [Track.Auto, Track.Fr(1), Track.Auto] : [Track.Fr(1), Track.Auto, Track.Fr(1)]).PadX(4).Gap(12).ItemsCenter())
        {
            Places(theme);
            Apps(theme);
            State(theme, now);
        }
    }

    private bool _isTight;

    private bool IsTight()
    {
        int apps = 0;
        foreach (DockItem item in shell.Dock)
        {
            apps += IsHere(item) ? 1 : 0;
        }

        float end = IsMain ? 420 + (shell.Settings.ShowTray ? shell.TrayIcons.Count * 28 : 0) : 320;
        return (apps * (Step + 2)) + (2 * end) > Context.Width;
    }

    // Narrower steps once there are many, so the ends keep their room.
    private float Step => shell.Dock.Count > 22 ? 34 : 40;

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
            using (Row(id: LauncherId, label: "Apps and search").Height(32).PadX(8).Gap(8).ItemsCenter().Radius(Look.Control)
                .Fill(open ? theme.Selection : ColorF.Transparent).HoverFill(theme.Hover).PressedFill(theme.Pressed)
                .OnClick(OpenLauncherCommand).Role(Role.Button).RingsFocus().KeepSize())
            {
                Icon(Marks.Meridian).Size(20).TextColor(theme.Text).Decorative();
            }

            DesktopList desktops = shell.DesktopRow;
            if (desktops.Names.Count > 1)
            {
                using (Row(label: "Desktops").Gap(2).ItemsCenter().KeepSize())
                {
                    for (int i = 0; i < desktops.Names.Count; i++)
                    {
                        bool here = i == desktops.Current;
                        _names[100L + i] = desktops.Names[i];
                        using (Column(id: 100L + i, label: desktops.Names[i]).Size(26, 32).Center().Gap(3).Radius(Look.Control)
                            .HoverFill(theme.Hover).PressedFill(theme.Pressed)
                            .OnClick(GoToDesktopCommand(i)).Role(Role.Button).Selected(here).RingsFocus())
                        {
                            Text($"{i + 1}").Font(Look.Figures).Small().TextColor(here ? theme.Text : theme.MutedText);
                            Box().Size(12, 2).Fill(here ? theme.Accent : ColorF.Transparent).Decorative();
                        }
                    }
                }
            }

            using (Row(id: OverviewId, label: "All windows").Height(32).PadX(8).ItemsCenter().Radius(Look.Control)
                .HoverFill(theme.Hover).PressedFill(theme.Pressed)
                .OnClick(OpenOverviewCommand).Role(Role.Button).RingsFocus().KeepSize())
            {
                Icon(Marks.Overview).Size(18).TextColor(theme.MutedText).Decorative();
            }

            if (!_isTight && Fronted() is { } front)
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
    private void OpenLauncher() => shell.Toggle(PanelKind.Launcher, Spot);

    [Command]
    private void OpenOverview() => shell.Toggle(PanelKind.Overview, Spot);

    [Command]
    private void GoToDesktop(int desktop) => shell.GoToDesktop(desktop);

    // ---- What is open ----------------------------------------------------------------------------------------------

    private bool IsHere(DockItem item)
    {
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
        Container dock = Row(id: DockId, label: "Apps").Gap(2).ItemsCenter().OnDrop(DropPinCommand);
        using (_isTight ? dock.FillWidth().MinWidth(0).ScrollX() : dock.KeepSize())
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

                using (Column(id: item.Id, label: item.Name).Size(step, 36).KeepSize().Center().Gap(3).Radius(Look.Control)
                    .Fill(front ? theme.Selection : ColorF.Transparent).HoverFill(theme.Hover).PressedFill(theme.Pressed)
                    .OnClick(PressCommand(item.Id)).OnMiddleClick(StartAnotherCommand(item.Id)).OnContextMenu(OpenMenuCommand(item.Id))
                    .Draggable(item.IsPinned ? item.Id : null, DragAxis.Horizontal)
                    .Role(Role.Button).Selected(front).RingsFocus())
                {
                    if (item.Icon is { } icon)
                    {
                        Image(icon).Size(24).Fit(ImageFit.Contain).Decorative();
                    }
                    else
                    {
                        Icon(Marks.Window).Size(22).TextColor(theme.MutedText).Decorative();
                    }

                    Running(theme, item.Windows.Count, front);
                }
            }
        }
    }

    // One dash a window, up to three; the window in front has the accent.
    private void Running(Theme theme, int windows, bool front)
    {
        using (Row().Height(2).Gap(2).Decorative())
        {
            for (int i = 0; i < Math.Min(windows, 3); i++)
            {
                Box(id: i + 1).Size(windows == 1 ? 14 : 6, 2).Fill(front ? theme.Accent : theme.MutedText);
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
        using (Row().FillWidth().Gap(2).ItemsCenter().JustifyEnd().MinWidth(0))
        {
            Spacer();
            if (IsMain && !_isTight && shell.Playing is { } playing)
            {
                _names[PlayId] = playing.IsPlaying ? "Pause" : "Play";
                using (Row(id: PlayId, label: playing.IsPlaying ? "Pause" : "Play").Height(32).MaxWidth(200).PadX(8).Gap(8).ItemsCenter().Radius(Look.Control)
                    .HoverFill(theme.Hover).PressedFill(theme.Pressed).MinWidth(0)
                    .OnClick(PlayCommand).Role(Role.Button).RingsFocus())
                {
                    Icon(playing.IsPlaying ? Marks.Pause : Marks.Play).Size(14).TextColor(theme.Text).Decorative();
                    Text(playing.Title).Small().Muted().Ellipsis().MinWidth(0);
                }
            }

            if (IsMain && !_isTight && shell.Settings.ShowLoad && shell.Load is { } load)
            {
                using (Button(theme, LoadId, PanelKind.Load, "Load on the computer", OpenLoadCommand))
                {
                    Plot(shell.CpuPast, 1.25f, 0.12f).Size(44, 18).TextColor(theme.MutedText).Decorative();
                    Text($"{load.Cpu * 100:0}%").Font(Look.Figures).Small().MinWidth(30).TextAlign(TextAlign.End);
                }
            }

            if (IsMain && shell.TrayIcons.Count > 0)
            {
                if (shell.Settings.ShowTray)
                {
                    foreach (TrayIcon icon in shell.TrayIcons)
                    {
                        _names[5000 + icon.Key] = icon.Tip.Length > 0 ? icon.Tip : "Unnamed";
                        using (Column(id: 5000 + icon.Key, label: icon.Tip).Size(26, 32).Center().Radius(Look.Control)
                            .HoverFill(theme.Hover).PressedFill(theme.Pressed)
                            .OnClick(ClickTrayCommand(icon.Key)).OnContextMenu(MenuTrayCommand(icon.Key)).Role(Role.Button).RingsFocus())
                        {
                            Image(icon.Icon!).Size(16).Fit(ImageFit.Contain).Decorative();
                        }
                    }
                }
                else
                {
                    using (Button(theme, TrayId, PanelKind.Tray, "Icons of running apps", OpenTrayCommand))
                    {
                        Icon(Marks.Up).Size(16).TextColor(theme.MutedText).Decorative();
                    }
                }
            }

            using (Button(theme, StatusId, PanelKind.Quick, "Quick settings", OpenQuickCommand).OnWheel(_wheel, TurnVolumeCommand))
            {
                NetworkState network = shell.Network;
                Icon(!network.IsConnected ? Marks.Offline : network.IsWireless ? Marks.Wifi[Math.Clamp(network.Bars - 1, 0, 3)] : Marks.Cable)
                    .Size(18).TextColor(theme.Text).Decorative();
                AudioState sound = shell.Sound;
                Icon(!sound.HasDevice || sound.Muted || sound.Level < 0.005f ? Marks.Silent : sound.Level < 0.5f ? Marks.Quiet : Marks.Loud)
                    .Size(18).TextColor(theme.Text).Decorative();
                if (shell.Battery.HasBattery)
                {
                    BatteryState battery = shell.Battery;
                    BatteryMark(theme, battery);
                    Text($"{battery.Level * 100:0}%").Font(Look.Figures).Small()
                        .TextColor(battery.Level < 0.15f && !battery.IsCharging ? theme.Error : theme.Text);
                }
            }

            using (Button(theme, ClockId, PanelKind.Day, "Calendar and notices", OpenDayCommand))
            {
                Text($"{now:ddd d MMM}").Small().Muted();
                if (shell.Settings.ShowSeconds)
                {
                    Text($"{now:T}").Font(Look.Figures).FontSize(16);
                }
                else
                {
                    Text($"{now:t}").Font(Look.Figures).FontSize(16);
                }
            }
        }
    }

    private void BatteryMark(Theme theme, BatteryState battery)
    {
        ColorF ink = battery.Level < 0.15f && !battery.IsCharging ? theme.Error : theme.Text;
        using (Column().Size(22, 11).Border(1.4f, ink).Radius(2).Pad(2.5f).ItemsStart().Decorative())
        {
            Box().Size(Math.Max(1.5f, 17 * battery.Level), 6).Fill(battery.IsCharging ? theme.Accent : ink);
        }
    }

    private Container Button(Theme theme, long id, PanelKind kind, string name, Command open)
    {
        _names[id] = name;
        return Row(id: id, label: name).Height(32).PadX(8).Gap(8).ItemsCenter().Radius(Look.Control).KeepSize()
            .Fill(shell.IsOpen(kind, Spot) ? theme.Selection : ColorF.Transparent).HoverFill(theme.Hover).PressedFill(theme.Pressed)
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
