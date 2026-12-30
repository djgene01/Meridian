using Meridian.Services;

namespace Meridian.Ui;

/// <summary>What can be done with an app on the bar, and its windows by name.</summary>
public sealed partial class MenuApp(Shell shell, DockItem item) : PanelApp(shell, PanelKind.Menu)
{
    public override PanelSide Side => PanelSide.Centre;

    public override float Width => 264;

    /// <summary>Under a title strip with the app's name, its only window would say the same again.</summary>
    private int Listed => Shell.Skin.Caption != null && item.Windows.Count == 1 && item.Windows[0].Title == item.Name ? 0 : Math.Min(item.Windows.Count, 12);

    public override float Height => (Listed > 0 ? 26 : 17) + (Listed * 32) + (item.App != null ? 96 : 0) + (item.Windows.Count > 0 ? 102 : 0);

    protected override bool FitsContent => true;

    protected override string CaptionName => item.Name;

    protected override void Body()
    {
        Theme theme = Colors;
        using (Column(label: item.Name).FillWidth().Pad(6))
        {
            int listed = Listed;
            for (int i = 0; i < listed; i++)
            {
                TaskWindow window = item.Windows[i];
                using (Row(id: 100 + i).FillWidth().ItemsCenter())
                {
                    using (Row(label: window.Title).Grow().MinWidth(0).Height(32).PadX(10).ItemsCenter().Key(theme)
                        .OnClick(ShowCommand(i)).Role(Role.MenuItem).RingsFocus())
                    {
                        Text(window.Title).Small().TextColor(window.IsMinimized ? theme.MutedText : theme.Text).Ellipsis().MinWidth(0);
                    }

                    MarkButton(Marks.Close, "Close this window", CloseOneCommand(i));
                }
            }

            if (listed > 0)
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
                Places(theme);
                Act(theme, 6, Marks.Close, item.Windows.Count > 1 ? "Close all windows" : "Close window", CloseAllCommand);
            }
        }
    }

    /// <summary>Where the window can go, each place drawn as it lies on the screen.</summary>
    private void Places(Theme theme)
    {
        const float Wide = 26, High = 18;
        const int Across = 6;
        using (Column(label: "Move the window to").FillWidth().PadX(4).PadY(4).Gap(2))
        {
            for (int row = 0; row < Zones.All.Length / Across; row++)
            {
                using (Row(id: row + 1).FillWidth())
                {
                    for (int i = row * Across; i < (row + 1) * Across; i++)
                    {
                        Zone zone = Zones.All[i];
                        using (Column(id: i + 1, label: zone.Name).Share().Height(30).Center().Key(theme)
                            .OnClick(PlaceCommand(i)).Role(Role.MenuItem).Tooltip(zone.Name).RingsFocus())
                        using (Column().Size(Wide, High).Border(1, theme.MutedText).Decorative())
                        {
                            Box().Absolute(MathF.Round(zone.Left * Wide), MathF.Round(zone.Top * High))
                                .Size(MathF.Round((zone.Right - zone.Left) * Wide), MathF.Round((zone.Bottom - zone.Top) * High)).Fill(theme.MutedText);
                        }
                    }
                }
            }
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
    private void Place(int part)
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
