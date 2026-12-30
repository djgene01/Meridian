using Meridian.Services;

namespace Meridian.Ui;

/// <summary>What can be done with an app on the bar, and its windows by name.</summary>
public sealed partial class MenuApp(Shell shell, DockItem item) : PanelApp(shell, PanelKind.Menu)
{
    public override PanelSide Side => PanelSide.Centre;

    public override float Width => 264;

    public override float Height => 60 + (item.Windows.Count * 32) + 160;

    protected override bool FitsContent => true;

    protected override void Body()
    {
        Theme theme = Colors;
        using (Column(label: item.Name).FillWidth().Pad(6))
        {
            for (int i = 0; i < Math.Min(item.Windows.Count, 12); i++)
            {
                TaskWindow window = item.Windows[i];
                using (Row(id: 100 + i).FillWidth().ItemsCenter())
                {
                    using (Row(label: window.Title).Grow().MinWidth(0).Height(32).PadX(10).ItemsCenter().Radius(Look.Control)
                        .HoverFill(theme.Hover).PressedFill(theme.Pressed).OnClick(ShowCommand(i)).Role(Role.MenuItem).RingsFocus())
                    {
                        Text(window.Title).Small().TextColor(window.IsMinimized ? theme.MutedText : theme.Text).Ellipsis().MinWidth(0);
                    }

                    MarkButton(Marks.Close, "Close this window", CloseOneCommand(i));
                }
            }

            if (item.Windows.Count > 0)
            {
                Box().FillWidth().Height(1).Margin(new Edges(4, 6, 4, 6)).Fill(theme.Border).Decorative();
            }

            if (item.App != null)
            {
                Act(theme, 1, Marks.Plus, item.Windows.Count > 0 ? "New window" : "Open", NewCommand);
                Act(theme, 2, Marks.Shield, "Open as administrator", ElevatedCommand);
                Act(theme, 3, Marks.Pin, item.IsPinned ? "Unpin from the bar" : "Pin to the bar", PinCommand);
            }

            if (item.Windows.Count > 0)
            {
                Act(theme, 4, Marks.LeftHalf, "Fill the left half", HalfCommand(1));
                Act(theme, 5, Marks.RightHalf, "Fill the right half", HalfCommand(2));
                Act(theme, 6, Marks.Close, item.Windows.Count > 1 ? "Close all windows" : "Close window", CloseAllCommand);
            }
        }
    }

    private void Act(Theme theme, int id, VectorPath mark, string name, Command act)
    {
        using (Row(id: id, label: name).FillWidth().Height(32).PadX(10).Gap(10).ItemsCenter().Radius(Look.Control)
            .HoverFill(theme.Hover).PressedFill(theme.Pressed).OnClick(act).Role(Role.MenuItem).RingsFocus())
        {
            Icon(mark).Size(16).TextColor(theme.MutedText).Decorative();
            Text(name).Small();
        }
    }

    [Command]
    private void Show(int at)
    {
        Shell.ClosePanel();
        Shell.Activate(item.Windows[at]);
    }

    [Command]
    private void CloseOne(int at)
    {
        Shell.Close(item.Windows[at]);
        Shell.ClosePanel();
    }

    [Command]
    private void New() => Shell.Launch(item.App!);

    [Command]
    private void Elevated() => Shell.Launch(item.App!, true);

    [Command]
    private void Pin()
    {
        Shell.SetPinned(item.App!.Id, !item.IsPinned);
        Shell.ClosePanel();
    }

    [Command]
    private void Half(int part)
    {
        Shell.ClosePanel();
        Shell.Arrange(item.Windows[0], part);
    }

    [Command]
    private void CloseAll()
    {
        Shell.ClosePanel();
        foreach (TaskWindow window in item.Windows)
        {
            Shell.Close(window);
        }
    }
}
