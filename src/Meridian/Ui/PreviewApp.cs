using Meridian.Native;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>Over the bar while the pointer rests on it: an app's windows, live, or only a name. It never takes the
/// keyboard, and goes when the pointer leaves both it and what it is about.</summary>
public sealed partial class PreviewApp(Shell shell, long about, string name, DockItem? item, MonitorSpot spot, float centre, float half) : App
{
    /// <summary>The window, for the shell to place, raise and close.</summary>
    public AppWindow Own => Window;

    private const float CardWide = 232, Picture = 145, Caption = 32, Pad0 = 8;
    private readonly Thumbs _thumbs = new();
    private double _outSince = -1, _watchAt;

    public long About { get; } = about;

    private static int Fits(MonitorSpot spot) => Math.Max(1, (int)(((spot.Bounds.Width / spot.Scale) - 16 - Pad0) / (CardWide + Pad0)));

    public static (float Width, float Height) SizeOf(string name, DockItem? item, MonitorSpot spot)
    {
        if (item is not { Windows.Count: > 0 })
        {
            return (Math.Min(360, 28 + (name.Length * 7.4f)), 32);
        }

        int shown = Math.Min(item.Windows.Count, Fits(spot));
        return ((shown * (CardWide + Pad0)) + Pad0, Picture + Caption + (Pad0 * 2));
    }

    protected override void Started(UiContext ui)
    {
        shell.Opened(this);
        if (!ui.IsHeadless)
        {
            Surface.Adopt(Window.Native.Window, false, item is { Windows.Count: > 0 } ? Surface.Corner.Round : Surface.Corner.Small);
        }

        _watchAt = Now + 0.15;
    }

    public override void OnClosed(UiContext ui)
    {
        _thumbs.Dispose();
        shell.Closed(this);
    }

    /// <summary>Looks where the pointer is, a few times a second: over this, over what it is about, or gone.</summary>
    [Command]
    private void Watch()
    {
        Win.GetCursorPos(out POINT at);
        Win.GetWindowRect(Window.Native.Window, out RECT own);
        float scale = spot.Scale;
        bool over = at.X >= own.Left && at.X < own.Right && at.Y >= own.Top && at.Y < own.Bottom + (int)(Shell.Margin * scale);
        float along = (at.X - spot.Bounds.Left) / scale;
        bool onBar = at.Y >= own.Bottom && at.Y <= spot.Bounds.Bottom && Math.Abs(along - centre) <= half + 2;
        if (over || onBar)
        {
            _outSince = -1;
        }
        else if (_outSince < 0)
        {
            _outSince = Now;
        }
        else if (Now - _outSince > 0.12)
        {
            shell.ClosePreview();
            return;
        }

        _watchAt = Now + 0.1;
    }

    protected override void Render()
    {
        Theme theme = Colors;
        if (!Context.IsHeadless)
        {
            At(_watchAt, WatchCommand);
        }

        Root.Fill(theme.Surface).Border(1, theme.Border).Radius(Look.Card);
        if (item is not { Windows.Count: > 0 })
        {
            using (Row().FillWidth().FillHeight().Center())
            {
                Text(name).Small().Ellipsis().MaxWidth(340);
            }

            return;
        }

        nint own = Context.IsHeadless ? 0 : Window.Native.Window;
        _thumbs.Begin();
        using (Row(label: item.Name).Pad(Pad0).Gap(Pad0))
        {
            for (int i = 0; i < Math.Min(item.Windows.Count, Fits(spot)); i++)
            {
                Card(theme, i, item.Windows[i], own);
            }
        }

        _thumbs.End();
    }

    private void Card(Theme theme, int i, TaskWindow window, nint own)
    {
        using (Column(id: i + 1, label: window.Title).Size(CardWide, Picture + Caption).Radius(Look.Control)
            .HoverFill(theme.Hover).PressedFill(theme.Pressed).OnClick(ShowCommand(i)).OnMiddleClick(CloseCommand(i)).Role(Role.Button))
        {
            using (Row().FillWidth().Height(Caption).PadStart(8).Gap(4).ItemsCenter())
            {
                Text(window.Title).Small().Ellipsis().Grow().MinWidth(0);
                using (Column().Size(28).Center().Radius(Look.Control).HoverFill(theme.Hover).PressedFill(theme.Pressed)
                    .OnClick(CloseCommand(i)).Role(Role.Button).Label("Close this window"))
                {
                    Icon(Marks.Close).Size(16).TextColor(theme.MutedText).Decorative();
                }
            }

            using (Column().FillWidth().Grow().Center().Decorative())
            {
                if (item!.Icon is { } icon)
                {
                    Image(icon).Size(40);
                }
            }
        }

        if (own == 0 || window.IsMinimized)
        {
            return;
        }

        (float w, float h) = Thumbs.SizeOf(own, window.Handle);
        float room = CardWide - 8, fit = Math.Min(room / w, (Picture - 4) / h);
        float x = Pad0 + (i * (CardWide + Pad0)) + 4 + ((room - (w * fit)) / 2);
        float y = Pad0 + Caption + ((Picture - 4 - (h * fit)) / 2);
        _thumbs.Show(own, window.Handle, x, y, w * fit, h * fit, Context.Scale);
    }

    [Command]
    private void Show(int at)
    {
        if (at < item!.Windows.Count)
        {
            TaskWindow window = item.Windows[at];
            shell.ClosePreview();
            shell.Activate(window);
        }
    }

    [Command]
    private void Close(int at)
    {
        if (at < item!.Windows.Count)
        {
            shell.Close(item.Windows[at]);
            shell.ClosePreview();
        }
    }
}
