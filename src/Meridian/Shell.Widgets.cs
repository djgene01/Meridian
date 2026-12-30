using Meridian.Native;
using Meridian.Services;
using Meridian.Ui;

namespace Meridian;

/// <summary>What the person or an agent of theirs added: themes and widgets, one file each in Meridian's folder. A file that
/// changes shows at once.</summary>
public sealed partial class Shell
{
    private const int Step = 8, Apart = 16;
    private readonly Dictionary<string, string> _widgetTexts = [];
    private readonly HashSet<Widget> _unsaved = [];
    private OwnWatch? _ownWatch;
    private AgentPipe? _pipe;
    private Timer? _tick;
    private int _nextWidget;

    /// <summary>A run off screen leaves the person's own things alone, unless a folder is named for it.</summary>
    private static bool ReadsOwn => !IsDry || Environment.GetEnvironmentVariable("MERIDIAN_FOLDER") is { Length: > 0 };

    public List<Widget> Widgets { get; private set; } = [];

    /// <summary>The widget that is held, and where its corner is on the screens.</summary>
    public (Widget Widget, int X, int Y)? WidgetDrag { get; private set; }

    private void OpenOwn()
    {
        if (!ReadsOwn)
        {
            return;
        }

        Pool("Own themes and widgets", ReadOwn);
        _ownWatch = new OwnWatch(() => Pool("Own themes and widgets", ReadOwn));
        _pipe = new AgentPipe(this);
        _tick = new Timer(_ =>
        {
            if (Widgets.Count > 0 && !_stopping)
            {
                OnUi(TendWidgets, desks: false);
            }
        }, null, 1000, 1000);
    }

    private void CloseOwn()
    {
        _tick?.Dispose();
        _pipe?.Dispose();
        _ownWatch?.Dispose();
        foreach (Widget widget in _unsaved)
        {
            Widget.SaveValues(widget.Id, widget.ValuesText());
        }

        _unsaved.Clear();
    }

    private void ReadOwn()
    {
        List<Skin> skins = OwnThemes.Read();
        List<(string Text, Widget Widget)> widgets = Widget.Read();
        OnUi(() =>
        {
            TakeThemes(skins);
            TakeWidgets(widgets);
        });
    }

    private void TakeThemes(List<Skin> read)
    {
        if (read.Select(static skin => skin.Stamp).SequenceEqual(Skins.All.Skip(Skins.BuiltIn.Count).Select(static skin => skin.Stamp)))
        {
            return;
        }

        string was = Skin.Stamp;
        Skins.TakeOwn(read);
        if (Skins.Of(Settings.Theme).Stamp != was)
        {
            ApplyLook();
        }
    }

    private void TakeWidgets(List<(string Text, Widget Widget)> read)
    {
        List<Widget> now = [];
        bool changed = read.Count != Widgets.Count;
        foreach ((string text, Widget widget) in read)
        {
            Widget? last = Widgets.Find(one => one.Id == widget.Id);
            if (last != null && _widgetTexts.GetValueOrDefault(widget.Id) == text)
            {
                now.Add(last);
                continue;
            }

            widget.Number = last?.Number ?? ++_nextWidget;
            if (last != null)
            {
                // What the person filled in a moment ago may not be in its file yet.
                widget.Keep(last);
                _unsaved.Remove(last);
            }

            _widgetTexts[widget.Id] = text;
            now.Add(widget);
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        if (WidgetDrag is { } held && !now.Contains(held.Widget))
        {
            WidgetDrag = null;
        }

        Widgets = now;
        ArrangeDesk();
        TendWidgets();
    }

    /// <summary>What a widget can read of this computer.</summary>
    public object? SystemReadings => Readings(Load, Battery, Sound.Level, Playing?.Title, Playing?.Artist);

    public static Dictionary<string, object?> Readings(Vitals.Sample? load, BatteryState battery, float volume, string? title, string? artist) => new()
    {
        ["cpu"] = load?.Cpu is { } cpu ? Math.Round((double)cpu, 3) : null,
        ["memory"] = load is { MemoryTotal: > 0 } ? Math.Round((double)load.MemoryUsed / load.MemoryTotal, 3) : null,
        ["memory_used_gb"] = load != null ? Math.Round((double)load.MemoryUsed / Gigabyte, 1) : null,
        ["memory_total_gb"] = load != null ? Math.Round((double)load.MemoryTotal / Gigabyte, 1) : null,
        ["download_mbps"] = load != null ? Math.Round(load.Down * 8d / 1e6, 2) : null,
        ["upload_mbps"] = load != null ? Math.Round(load.Up * 8d / 1e6, 2) : null,
        ["battery"] = battery.HasBattery ? Math.Round((double)battery.Level, 2) : null,
        ["charging"] = battery.HasBattery ? battery.IsCharging : null,
        ["volume"] = Math.Round((double)volume, 2),
        ["playing_title"] = title,
        ["playing_artist"] = artist,
    };

    // ---- Data ------------------------------------------------------------------------------------------------------

    private void TendWidgets()
    {
        if (_desks.Count == 0)
        {
            // Nobody sees them, so nothing is asked for.
            return;
        }

        DateTime now = DateTime.UtcNow;
        foreach (Widget widget in Widgets)
        {
            bool changed = false;
            foreach (WidgetSource source in widget.Sources)
            {
                changed |= source.Tend(widget, now, act => OnUi(act));
            }

            // A clock without seconds is drawn again once a minute, not once a second: a desktop is large.
            if (widget.IsLive && widget.Digest() is var shows && shows != widget.LastShown)
            {
                widget.LastShown = shows;
                changed = true;
            }

            if (changed)
            {
                _desks.Find(desk => desk.Spot.Device == widget.Spot?.Device)?.Invalidate();
            }
        }

        if (_unsaved.Count > 0)
        {
            (string Id, string Text)[] kept = [.. _unsaved.Select(static widget => (widget.Id, widget.ValuesText()))];
            _unsaved.Clear();
            Pool("Widget values", () =>
            {
                foreach ((string id, string text) in kept)
                {
                    Widget.SaveValues(id, text);
                }
            });
        }
    }

    public void WidgetChanged(Widget widget)
    {
        TendWidgets();
        _unsaved.Add(widget);
        Refresh();
    }

    public void RefreshWidget(Widget widget)
    {
        foreach (WidgetSource source in widget.Sources)
        {
            source.Again();
        }

        TendWidgets();
        Refresh();
    }

    // ---- Places ----------------------------------------------------------------------------------------------------

    /// <summary>How large a widget is: it grows with the text size of Windows, up to the room on its screen.</summary>
    public (float Wide, float High) SizeOf(Widget widget)
    {
        float grown = Math.Max(1, TextScale), wide = widget.Wide * grown, high = widget.High * grown;
        if (widget.Spot is not { } spot)
        {
            return (wide, high);
        }

        (float roomWide, float roomHigh) = RoomOf(spot);
        return (Math.Min(wide, roomWide - (Apart * 2)), Math.Min(high, roomHigh - (Apart * 2)));
    }

    private static (float Wide, float High) RoomOf(MonitorSpot spot)
    {
        // Above the bar, as the icons are.
        float wide = spot.Bounds.Width / spot.Scale, high = spot.Bounds.Height / spot.Scale;
        return (wide, high - (Skin.BarHeight + (Skin.Margin * 2)));
    }

    /// <summary>Gives every widget its place: its own where that is there, or else the first free one from the right.</summary>
    private void SettleWidgets()
    {
        MonitorSpot[] spots = _deskSpots;
        if (spots.Length == 0)
        {
            return;
        }

        bool saves = false;
        List<Widget> settled = [];
        foreach (Widget widget in Widgets.OrderBy(widget => Settings.WidgetPlaces.ContainsKey(widget.Id) ? 0 : 1))
        {
            WidgetPlace? kept = Settings.WidgetPlaces.GetValueOrDefault(widget.Id);
            if (kept != null && Array.Find(spots, spot => spot.Device == kept.Screen) is { } own)
            {
                Put(widget, own, kept.X, kept.Y);
                // Larger text makes widgets larger, and then places that were side by side can lie over each other.
                if (TextScale > 1 && settled.Exists(other => other.Spot?.Device == own.Device && Meets(other, widget.X, widget.Y, SizeOf(widget).Wide, SizeOf(widget).High)))
                {
                    FindRoom(widget, own, settled);
                }
            }
            else
            {
                FindRoom(widget, spots[0], settled);
                saves |= Settings.WidgetPlaces.TryAdd(widget.Id, new WidgetPlace(spots[0].Device, widget.X, widget.Y));
            }

            settled.Add(widget);
        }

        if (saves)
        {
            Save();
        }
    }

    private void Put(Widget widget, MonitorSpot spot, float x, float y)
    {
        widget.Spot = spot;
        (float wide, float high) = SizeOf(widget);
        (float roomWide, float roomHigh) = RoomOf(spot);
        widget.X = (int)Math.Clamp(x, 0, Math.Max(0, roomWide - wide));
        widget.Y = (int)Math.Clamp(y, 0, Math.Max(0, roomHigh - high));
    }

    private void FindRoom(Widget widget, MonitorSpot spot, List<Widget> settled)
    {
        widget.Spot = spot;
        (float wide, float high) = SizeOf(widget);
        (float roomWide, float roomHigh) = RoomOf(spot);
        for (float x = roomWide - wide - Apart; x >= 0; x -= 40)
        {
            for (float y = Apart; y + high <= roomHigh; y += Step)
            {
                if (!settled.Exists(other => other.Spot?.Device == spot.Device && Meets(other, x - Apart, y - Apart, wide + (Apart * 2), high + (Apart * 2))))
                {
                    Put(widget, spot, x, y);
                    return;
                }
            }
        }

        Put(widget, spot, roomWide - wide - Apart, Apart);
    }

    private bool Meets(Widget widget, float x, float y, float wide, float high)
    {
        (float ownWide, float ownHigh) = SizeOf(widget);
        return x < widget.X + ownWide && widget.X < x + wide && y < widget.Y + ownHigh && widget.Y < y + high;
    }

    /// <summary>The cells under widgets, which icons keep out of.</summary>
    private HashSet<DeskPlace> Covered()
    {
        HashSet<DeskPlace> under = [];
        foreach (Widget widget in Widgets)
        {
            if (widget.Spot is not { } spot)
            {
                continue;
            }

            DeskGrid grid = GridOf(spot);
            for (int column = 0; column < grid.Columns; column++)
            {
                for (int row = 0; row < grid.Rows; row++)
                {
                    (float x, float y) = grid.At(column, row);
                    if (Meets(widget, x + 6, y + 6, grid.Wide - 12, grid.High - 12))
                    {
                        under.Add(new DeskPlace(spot.Device, column, row));
                    }
                }
            }
        }

        return under;
    }

    public void DragWidget(Widget widget, int byX, int byY)
    {
        if (widget.Spot is { } spot)
        {
            WidgetDrag = (widget, spot.Bounds.Left + (int)(widget.X * spot.Scale) + byX, spot.Bounds.Top + (int)(widget.Y * spot.Scale) + byY);
            foreach (DeskApp desk in _desks)
            {
                desk.Invalidate();
            }
        }
    }

    /// <summary>Lets it go on the screen the pointer is on; null puts it back.</summary>
    public void DropWidget((int X, int Y)? pointer)
    {
        if (WidgetDrag is not { } held)
        {
            return;
        }

        WidgetDrag = null;
        if (pointer is { } at && (Array.Find(_deskSpots, spot => at.X >= spot.Bounds.Left && at.X < spot.Bounds.Right && at.Y >= spot.Bounds.Top && at.Y < spot.Bounds.Bottom)
            ?? held.Widget.Spot) is { } onto)
        {
            float x = (held.X - onto.Bounds.Left) / onto.Scale, y = (held.Y - onto.Bounds.Top) / onto.Scale;
            Stand(held.Widget, onto, MathF.Round(x / Step) * Step, MathF.Round(y / Step) * Step);
        }

        Refresh();
    }

    public void NudgeWidget(Widget widget, int byX, int byY)
    {
        if (widget.Spot is { } spot)
        {
            Stand(widget, spot, widget.X + byX, widget.Y + byY);
        }
    }

    public void SendWidget(Widget widget, int screen)
    {
        if (screen < _deskSpots.Length)
        {
            FindRoom(widget, _deskSpots[screen], [.. Widgets.Where(other => other != widget)]);
            Stand(widget, _deskSpots[screen], widget.X, widget.Y);
        }
    }

    private void Stand(Widget widget, MonitorSpot spot, float x, float y)
    {
        Put(widget, spot, x, y);
        Settings.WidgetPlaces[widget.Id] = new WidgetPlace(spot.Device, widget.X, widget.Y);
        Save();
        ArrangeDesk();
    }

    public void OpenWidgetMenu(WidgetMenuApp menu, MonitorSpot spot) => Open(menu, spot, 0);

    // ---- Removing --------------------------------------------------------------------------------------------------

    public void RemoveWidget(string id)
    {
        if (Widgets.Find(widget => widget.Id == id) is not { } gone || !PutAway(Widget.FileOf(id)))
        {
            return;
        }

        Widgets = [.. Widgets.Where(widget => widget != gone)];
        _unsaved.Remove(gone);
        _widgetTexts.Remove(id);
        Settings.WidgetPlaces.Remove(id);
        Save();
        ArrangeDesk();
        Notify($"{gone.Name} is removed", "Its file is kept in the folder \"removed\" beside the other widgets.");
    }

    /// <summary>Changes to a theme that may have been written a moment ago.</summary>
    public void UseTheme(string id) => Pool("Own themes and widgets", () =>
    {
        List<Skin> skins = OwnThemes.Read();
        OnUi(() =>
        {
            TakeThemes(skins);
            if (Skins.Of(id).Id == id)
            {
                SetTheme(id);
            }
        });
    });

    public void RemoveTheme(string id)
    {
        if (OwnThemes.IsBuiltIn(id) || !PutAway(OwnThemes.FileOf(id)))
        {
            return;
        }

        if (Settings.Theme == id)
        {
            SetTheme(Skins.Meridian.Id);
        }

        Pool("Own themes and widgets", ReadOwn);
    }

    private bool PutAway(string file)
    {
        try
        {
            OwnThemes.PutAside(file);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Write("Remove", error);
            Notify("It couldn't be removed", error.Message);
            return false;
        }
    }

    /// <summary>The settings, at the part for widgets and agents.</summary>
    public void OpenAgents()
    {
        OpenSettings();
        _settings?.ShowAt("agents");
    }
}
