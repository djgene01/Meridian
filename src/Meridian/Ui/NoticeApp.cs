using Meridian.Native;

namespace Meridian.Ui;

/// <summary>What the shell has to say, over the end of the bar for a while. It stays in the calendar's panel after.</summary>
public sealed partial class NoticeApp(Shell shell, Notice notice) : App
{
    /// <summary>The window, for the shell to place, raise and close.</summary>
    public AppWindow Own => Window;

    public const float Wide = 340, High = 92;
    private Notice _notice = notice;
    private double _until;

    protected override void Started(UiContext ui)
    {
        shell.Opened(this);
        if (!ui.IsHeadless)
        {
            Surface.Adopt(Window.Native.Window, false, Surface.Corner.Round);
        }

        Wait();
    }

    public override void OnClosed(UiContext ui) => shell.Closed(this);

    public void Show(Notice notice)
    {
        _notice = notice;
        Wait();
        Invalidate();
    }

    private void Wait() => _until = Now + 7;

    [Command]
    private void Leave()
    {
        if (PointerIsIn(1))
        {
            Wait();
        }
        else if (Now >= _until - 0.05)
        {
            Window.Close();
        }
    }

    [Command]
    private void Dismiss() => Window.Close();

    protected override void Render()
    {
        Theme theme = Colors;
        At(_until, LeaveCommand);
        Root.Fill(theme.Surface).Border(1, theme.Border).Radius(Look.Card);
        using (Row(id: 1, role: Role.Alert, label: _notice.Title).FillWidth().FillHeight().Pad(new Edges(16, 12, 8, 12)).Gap(8))
        {
            using (Column().Grow().MinWidth(0).Gap(2))
            {
                Text(_notice.Title).Ellipsis();
                Text(_notice.Text).Small().Muted().Wrap();
            }

            using (Column().Size(28).Center().Radius(Look.Control).HoverFill(theme.Hover).PressedFill(theme.Pressed)
                .OnClick(DismissCommand).Role(Role.Button).Label("Dismiss"))
            {
                Icon(Marks.Close).Size(16).TextColor(theme.MutedText).Decorative();
            }
        }
    }
}
