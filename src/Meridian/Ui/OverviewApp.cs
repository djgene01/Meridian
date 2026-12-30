using CushtyUI.Hosting;
using Meridian.Native;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>Every window at once, live, each as large as the screen allows, with the desktops above them.</summary>
public sealed partial class OverviewApp(Shell shell) : PanelApp(shell, PanelKind.Overview)
{
    private const float Top = 84, Side0 = 48, Gap0 = 20, Strip = 36, Pad0 = 8;
    private readonly Thumbs _thumbs = new();
    private readonly List<(TaskWindow Window, float Aspect, float X, float Y, float W, float H)> _cards = [];
    private readonly Dictionary<nint, float> _aspects = [];
    private int _active;

    public override float Width => 0;

    public override float Height => 0;

    protected override bool IsFramed => false;

    public static WindowOptions Options(MonitorSpot spot) => new()
    {
        Title = "All windows",
        Frame = WindowFrame.None,
        Owned = false,
        TopMost = true,
        Resizable = false,
        X = spot.Bounds.Left,
        Y = spot.Bounds.Top,
        Width = (int)(spot.Bounds.Width / spot.Scale),
        // The bar stays in sight, and in use.
        Height = (int)((spot.Bounds.Height / spot.Scale) - Shell.Skin.BarHeight - Shell.Skin.Under - (Shell.Margin / 2)),
    };

    public override void OnClosed(UiContext ui)
    {
        _thumbs.Dispose();
        base.OnClosed(ui);
    }

    /// <summary>Rows of windows, as many as make the pictures largest.</summary>
    private void Arrange()
    {
        _cards.Clear();
        nint own = Context.IsHeadless ? 0 : Window.Native.Window;
        foreach (TaskWindow window in Shell.Windows)
        {
            if (!_aspects.TryGetValue(window.Handle, out float aspect))
            {
                (float w, float h) = Thumbs.SizeOf(own, window.Handle);
                _aspects[window.Handle] = aspect = Math.Clamp(w / h, 0.5f, 3f);
            }

            _cards.Add((window, aspect, 0, 0, 0, 0));
        }

        int count = _cards.Count;
        if (count == 0)
        {
            return;
        }

        float wide = Context.Width - (Side0 * 2), high = Context.Height - Top - 32;
        float best = 0;
        int rows = 1;
        for (int n = 1; n <= count; n++)
        {
            float each = Math.Min(((high - (Gap0 * (n - 1))) / n) - Strip - (Pad0 * 2), high * 0.62f);
            for (int r = 0; r < n; r++)
            {
                (int from, int to) = RowOf(r, n, count);
                float aspects = 0;
                for (int i = from; i < to; i++)
                {
                    aspects += _cards[i].Aspect;
                }

                int held = to - from;
                each = Math.Min(each, (wide - (Gap0 * (held - 1)) - (Pad0 * 2 * held)) / aspects);
            }

            if (each > best)
            {
                (best, rows) = (each, n);
            }
        }

        float cardHigh = best + Strip + (Pad0 * 2);
        float y = Top + ((high - (rows * cardHigh) - (Gap0 * (rows - 1))) / 2);
        for (int r = 0; r < rows; r++)
        {
            (int from, int to) = RowOf(r, rows, count);
            float across = Gap0 * (to - from - 1);
            for (int i = from; i < to; i++)
            {
                across += (_cards[i].Aspect * best) + (Pad0 * 2);
            }

            float x = (Context.Width - across) / 2;
            for (int i = from; i < to; i++)
            {
                float w = (_cards[i].Aspect * best) + (Pad0 * 2);
                _cards[i] = _cards[i] with { X = MathF.Round(x), Y = MathF.Round(y), W = MathF.Round(w), H = MathF.Round(cardHigh) };
                x += w + Gap0;
            }

            y += cardHigh + Gap0;
        }
    }

    private static (int From, int To) RowOf(int row, int rows, int count) => (row * count / rows, (row + 1) * count / rows);

    protected override void Body()
    {
        Theme theme = Colors;
        Root.Fill(theme.Background).Gradient(Skin.Backdrop);
        Arrange();
        _active = Math.Clamp(_active, 0, Math.Max(0, _cards.Count - 1));
        Shortcut(Keys.Right, StepCommand(1));
        Shortcut(Keys.Left, StepCommand(-1));
        Shortcut(Keys.Down, RowStepCommand(1));
        Shortcut(Keys.Up, RowStepCommand(-1));
        Shortcut(Keys.Enter, OpenActiveCommand);
        Shortcut(Keys.Delete, CloseActiveCommand);
        Head(theme);
        if (_cards.Count == 0)
        {
            using (Column().Absolute(0, Top).Size(Context.Width, Context.Height - Top).Center())
            {
                using (Sheet(theme, Column()).Pad(20).Gap(12).ItemsCenter())
                {
                    Text("No windows are open on this desktop.").Lead();
                    Push("Open an app", LauncherCommand);
                }
            }
        }

        nint own = Context.IsHeadless ? 0 : Window.Native.Window;
        _thumbs.Begin();
        for (int i = 0; i < _cards.Count; i++)
        {
            Card(theme, i, own);
        }

        _thumbs.End();
    }

    private void Card(Theme theme, int i, nint own)
    {
        (TaskWindow window, _, float x, float y, float w, float h) = _cards[i];
        bool lit = i == _active;
        Skin skin = Skin;
        // As it was: the window with the keys has its title on the theme's colour, the others don't.
        bool isStriped = lit && skin.CaptionIsCentred;
        GradientFill? title = lit && !isStriped ? skin.Caption : null;
        ColorF ink = title != null ? skin.CaptionText : theme.Text;
        Container card = Column(id: 1000 + window.Handle, label: window.Title).Absolute(x, y).Size(w, h).Pad(Pad0).Radius(skin.Card)
            .Fill(theme.Surface).HoverFill(theme.RaisedSurface).PressedFill(theme.RaisedSurface);
        using ((skin.IsChiselled ? card.Edge(skin, Relief.Raised) : card.Border(lit ? 2 : 1, lit ? theme.Accent : theme.Border))
            .OnClick(OpenCommand(i)).OnMiddleClick(CloseCommand(i)).Role(Role.Button).Selected(lit).RingsFocus())
        {
            using (Row().FillWidth().Height(Strip - 8).Gap(8).PadStart(4).ItemsCenter().Margin(new Edges(0, 0, 0, 8)).Gradient(title))
            {
                if (isStriped)
                {
                    Box().Absolute(0, 7).Size(w - (Pad0 * 2) - 4, 14).Gradient(skin.Caption).HitTest(false).Decorative();
                }

                // The name stands on plain ground, with the stripes running on after it.
                using (Row().Grow().MinWidth(0).ItemsCenter())
                {
                    Container name = Row().MinWidth(0).Gap(8).ItemsCenter();
                    using (isStriped ? name.PadX(6).Fill(theme.Surface) : name)
                    {
                        AppIcon(IconOf(window), 18, title != null);
                        Text(window.Title).Small().TextColor(ink).Ellipsis().MinWidth(0);
                    }
                }

                using (Row().Fill(isStriped ? theme.Surface : ColorF.Transparent))
                {
                    MarkButton(Marks.Close, "Close this window", CloseCommand(i), size: 28, ink: ink);
                }
            }

            using (Column().FillWidth().Grow().Center().Fill(skin.IsChiselled ? theme.Track : theme.Background).Edge(skin, Relief.Sunken).Decorative())
            {
                AppIcon(IconOf(window), 48);
            }
        }

        if (own != 0 && !window.IsMinimized)
        {
            // A sunken well keeps its edges in sight.
            float well = skin.IsChiselled ? 1 : 0;
            _thumbs.Show(own, window.Handle, x + Pad0 + well, y + Pad0 + Strip + well,
                w - (Pad0 * 2) - (well * 2), h - (Pad0 * 2) - Strip - (well * 2), Context.Scale);
        }
    }

    private CushtyUI.Imaging.ImageSource? IconOf(TaskWindow window)
    {
        foreach (DockItem item in Shell.Dock)
        {
            foreach (TaskWindow held in item.Windows)
            {
                if (held.Handle == window.Handle)
                {
                    return item.Icon;
                }
            }
        }

        return null;
    }

    /// <summary>Words need a plain ground where the theme has a pattern or a picture behind the windows.</summary>
    private Container Sheet(Theme theme, Container on)
    {
        Skin skin = Skin;
        return skin.Backdrop == null ? on : skin.IsChiselled
            ? on.Fill(theme.Surface).Edge(skin, Relief.Raised)
            : on.Fill(theme.Surface).Border(skin.Frame, skin.FrameColor ?? theme.Border).Radius(skin.Card);
    }

    private void Head(Theme theme)
    {
        DesktopList desktops = Shell.DesktopRow;
        using (Row(label: "Desktops").Absolute(0, 20).Size(Context.Width, 48).JustifyCenter().ItemsCenter())
        using (Sheet(theme, Row()).Pad(4).ItemsCenter().Gap(4))
        {
            for (int i = 0; i < desktops.Names.Count; i++)
            {
                bool here = i == desktops.Current;
                using (Column(id: i + 1, label: desktops.Names[i]).Height(40).PadX(14).Center().Gap(4).Key(theme)
                    .OnClick(DesktopCommand(i)).Role(Role.Button).Selected(here).RingsFocus())
                {
                    Text(desktops.Names[i]).TextColor(here ? theme.Text : theme.MutedText);
                    Box().FillWidth().Height(2).Fill(here ? theme.Accent : ColorF.Transparent).Decorative();
                }

                if (here && desktops.Names.Count > 1)
                {
                    MarkButton(Marks.Close, $"Close {desktops.Names[i]}, and move its windows to the next", CloseDesktopCommand, size: 28, ink: theme.MutedText);
                }
            }

            MarkButton(Marks.Plus, "New desktop", AddCommand);
        }
    }

    [Command]
    private void Step(int by) => _active = Math.Clamp(_active + by, 0, Math.Max(0, _cards.Count - 1));

    /// <summary>To the window nearest above or below.</summary>
    [Command]
    private void RowStep(int by)
    {
        if (_cards.Count == 0)
        {
            return;
        }

        var from = _cards[_active];
        int found = -1;
        float nearest = float.MaxValue;
        for (int i = 0; i < _cards.Count; i++)
        {
            var card = _cards[i];
            if ((card.Y - from.Y) * by <= 1)
            {
                continue;
            }

            float far = (Math.Abs(card.Y - from.Y) * 4) + Math.Abs(card.X + (card.W / 2) - from.X - (from.W / 2));
            if (far < nearest)
            {
                (nearest, found) = (far, i);
            }
        }

        if (found >= 0)
        {
            _active = found;
        }
    }

    [Command]
    private void OpenActive() => Open(_active);

    [Command]
    private void CloseActive() => Close(_active);

    [Command]
    private void Open(int at)
    {
        if (at < _cards.Count)
        {
            TaskWindow window = _cards[at].Window;
            Shell.ClosePanel();
            Shell.Activate(window);
        }
    }

    [Command]
    private void Close(int at)
    {
        if (at < _cards.Count)
        {
            Shell.Close(_cards[at].Window);
        }
    }

    [Command]
    private void Desktop(int to)
    {
        Shell.ClosePanel();
        Shell.GoToDesktop(to);
    }

    [Command]
    private void Add()
    {
        Shell.ClosePanel();
        Shell.AddDesktop();
    }

    [Command]
    private void CloseDesktop()
    {
        Shell.ClosePanel();
        Shell.CloseDesktop();
    }

    [Command]
    private void Launcher() => Shell.Toggle(PanelKind.Launcher, Spot);
}
