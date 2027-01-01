using System.Numerics;
using CushtyUI.Hosting;
using Meridian.Native;

namespace Meridian.Ui;

/// <summary>Submenus. Each is a small window of its own that never takes the keyboard: the menu keeps it, and the keys
/// move in whichever submenu is deepest.</summary>
public sealed partial class LauncherApp
{
    private const int FlyWide = 250, FlyRow = 32, FlyPad = 6, FlyLine = 9;
    private sealed class Fly(FlyoutApp own, List<MenuNode> items, int parent)
    {
        public FlyoutApp Own { get; } = own;

        public List<MenuNode> Items { get; } = items;

        /// <summary>The row of the level before that opened it.</summary>
        public int Parent { get; } = parent;

        public int At { get; set; } = -1;

        public int X { get; init; }

        public int Y { get; init; }

        public int Wide { get; init; }

        public int High { get; init; }

        public bool Leftwards { get; init; }
    }

    private readonly List<Fly> _flies = [];
    private readonly HoverWait _wait = new();
    private RectF _waitRow;

    public Shell Surfaces => Shell;

    public List<MenuNode> FlyItems(int level) => level < _flies.Count ? _flies[level].Items : [];

    public int FlyAt(int level) => level < _flies.Count ? _flies[level].At : -1;

    public bool FlyOpensFrom(int level, int index) => level + 1 < _flies.Count && _flies[level + 1].Parent == index;

    /// <summary>Opens the submenu of a row. Level -1 is the menu itself; the row is where that window shows it.</summary>
    private void OpenSub(int level, int index, RectF row, bool byKey)
    {
        MenuNode node = level < 0 ? _nav[index] : _flies[level].Items[index];
        if (node.Sub == null)
        {
            return;
        }

        if (level + 1 < _flies.Count && _flies[level + 1].Parent == index)
        {
            if (byKey)
            {
                _flies[level + 1].At = First(_flies[level + 1].Items);
                Repaint();
            }

            return;
        }

        CloseFlies(level + 1);
        List<MenuNode> items = node.Sub();
        float scale = Spot.Scale;
        (int x, int y, int wide) = level < 0
            ? (MenuLeft(), MenuTop(), (int)((Width + 2) * scale))
            : (_flies[level].X, _flies[level].Y, _flies[level].Wide);
        float high = (items.Count(i => !i.IsLine) * FlyRow) + (items.Count(i => i.IsLine) * FlyLine) + (FlyPad * 2);
        high = Math.Min(high, ((Shell.BarTop(Spot) - Spot.Bounds.Top) / scale) - 8);
        int flyWide = (int)(FlyWide * scale), flyHigh = (int)(high * scale);
        // A narrow rail down the side of the menu has its submenu beside its own button, over the menu.
        if (level < 0 && IsRail(index))
        {
            (x, wide) = (x + (int)(row.X * scale), (int)(row.Width * scale));
        }

        (int left, int top, bool leftwards) = FlyRules.Place(x, y, wide, (int)((row.Y - FlyPad) * scale), flyWide, flyHigh, (int)(3 * scale),
            Spot.Bounds.Left, Spot.Bounds.Top, Spot.Bounds.Right, Shell.BarTop(Spot), level >= 0 && _flies[level].Leftwards);
        var app = new FlyoutApp(this, _flies.Count, node.Name);
        var fly = new Fly(app, items, index) { X = left, Y = top, Wide = flyWide, High = flyHigh, Leftwards = leftwards, At = byKey ? First(items) : -1 };
        _flies.Add(fly);
        Shell.OpenExtra(app, new WindowOptions
        {
            Title = node.Name, Frame = WindowFrame.None, Owned = false, TopMost = true, Resizable = false,
            X = left, Y = top, Width = FlyWide, Height = (int)high,
        });
        Repaint();
    }

    /// <summary>Closes the submenus from a level on, the deepest first.</summary>
    private void CloseFlies(int from)
    {
        _wait.Clear();
        while (_flies.Count > Math.Max(0, from))
        {
            Fly fly = _flies[^1];
            _flies.RemoveAt(_flies.Count - 1);
            fly.Own.Shut();
        }
    }

    private void Repaint()
    {
        Invalidate();
        foreach (Fly fly in _flies)
        {
            fly.Own.Invalidate();
        }
    }

    /// <summary>The pointer is on a row. A submenu opens or closes only after it has stayed, so that a slanting way to
    /// the submenu over the rows below doesn't lose it.</summary>
    public void Point(int level, int index, RectF row, Vector2 at, double now)
    {
        List<MenuNode> items = level < 0 ? _nav : FlyItems(level);
        if (index >= items.Count)
        {
            return;
        }

        if (level < 0)
        {
            _at = index;
        }
        else
        {
            _flies[level].At = index;
            // Arrived in the submenu: what was to close it on the way no longer is.
            _wait.Clear();
        }

        bool open = level + 1 < _flies.Count && _flies[level + 1].Parent == index;
        if (_wait.Point(level, index, open, items[index].Sub != null, _flies.Count > level + 1, now))
        {
            _waitRow = row;
        }

        float scale = Spot.Scale;
        (int x, int y) = level < 0 ? (MenuLeft(), MenuTop()) : (_flies[level].X, _flies[level].Y);
        _wait.Moved(x + (at.X * scale), y + (at.Y * scale),
            _flies.Count > level + 1 ? (_flies[level + 1].X, _flies[level + 1].Y, _flies[level + 1].Wide, _flies[level + 1].High) : null, now);
        Repaint();
    }

    public double PendingAt => _wait.At;

    public void Settle()
    {
        if (_wait.Row is not { } waiting)
        {
            return;
        }

        _wait.Clear();
        List<MenuNode> items = waiting.Level < 0 ? _nav : FlyItems(waiting.Level);
        if (waiting.Index < items.Count && items[waiting.Index].Sub != null)
        {
            OpenSub(waiting.Level, waiting.Index, _waitRow, byKey: false);
        }
        else
        {
            CloseFlies(waiting.Level + 1);
            Repaint();
        }
    }

    public void PickInFly(int level, int index, RectF row)
    {
        if (level >= _flies.Count || index >= _flies[level].Items.Count)
        {
            return;
        }

        _flies[level].At = index;
        MenuNode node = _flies[level].Items[index];
        if (node.Sub != null)
        {
            OpenSub(level, index, row, byKey: false);
        }
        else
        {
            Run(node);
        }
    }

    private void Run(MenuNode node)
    {
        if (node.Open == null)
        {
            return;
        }

        CloseFlies(0);
        node.Open();
        Invalidate();
    }

    private static bool Takes(MenuNode node) => node.Open != null || node.Sub != null;

    private static int First(List<MenuNode> items) => items.FindIndex(Takes);

    private static int Next(List<MenuNode> items, int from, int by)
    {
        for (int step = 1; step <= items.Count; step++)
        {
            int at = from < 0 ? (by > 0 ? step - 1 : items.Count - step) : from + (by * step);
            at = ((at % items.Count) + items.Count) % items.Count;
            if (Takes(items[at]))
            {
                return at;
            }
        }

        return from;
    }

    public override void OnWindowChanged(UiContext ui, WindowChanges changes)
    {
        // A submenu may hold the keyboard for the instant it takes to open, even before it has said which window it is,
        // and holds it for as long as the person clicks in it.
        if (!ui.IsHeadless && !Window.IsActive && HoldsKeys(Win.GetForegroundWindow()))
        {
            return;
        }

        base.OnWindowChanged(ui, changes);
    }

    /// <summary>Whether a window is one of the submenus', which can have the keyboard after a click in it.</summary>
    public bool HoldsKeys(nint front) => _flies.Any(f => f.Own.Handle == 0 || f.Own.Handle == front);

    /// <summary>A submenu has lost the keyboard. To anything but the menu and its own, and the whole menu goes, as it
    /// would if the menu itself had lost it.</summary>
    public void SubmenuLeft()
    {
        nint front = Win.GetForegroundWindow();
        if (front != 0 && front != Window.Native.Window && !HoldsKeys(front))
        {
            Shell.ClosePanel();
        }
    }

    public override void Leave()
    {
        CloseFlies(0);
        base.Leave();
    }

    public override void OnClosed(UiContext ui)
    {
        CloseFlies(0);
        base.OnClosed(ui);
    }
}
