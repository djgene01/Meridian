using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The pinned apps that have no window, when they are kept off the bar.</summary>
public sealed partial class PinsApp(Shell shell) : PanelApp(shell, PanelKind.Pins)
{
    private const int Across = 4;
    private const float CellWide = 88, CellHigh = 76;

    // The cells hold names, so they grow with the size Windows asks text to be.
    private float Grown => Math.Max(1, Shell.TextScale);

    /// <summary>Where the drawer's button is, so that an app's menu opens over the same place.</summary>
    public float Centre { get; init; }

    public override PanelSide Side => PanelSide.Centre;

    public override float Width => (Across * CellWide * Grown) + 18;

    public override float Height => Grown * (56 + (Waiting.Length == 0 ? 56 : Math.Min(6, (Waiting.Length + Across - 1) / Across) * CellHigh));

    protected override bool FitsContent => true;

    private DockItem[] Waiting => [.. Shell.Dock.Where(item => item.IsPinned && item.Windows.Count == 0)];

    protected override void Started(UiContext ui)
    {
        base.Started(ui);
        // The arrows work at once.
        if (Waiting is [var first, ..])
        {
            Focus(first.Id);
        }
    }

    protected override void Body()
    {
        Theme theme = Colors;
        DockItem[] items = Waiting;
        using (Column(label: "Pinned apps").FillWidth().Pad(8).Gap(8))
        {
            // Over the apps, so that many of them don't scroll it out of sight.
            using (Row().FillWidth().Gap(8).ItemsCenter())
            {
                Text("Pinned apps").Small().Muted().Ellipsis().PadX(4).Grow().MinWidth(0);
                Push("Keep on the bar", KeepCommand);
            }

            if (items.Length == 0)
            {
                Text(Shell.Dock.Any(item => item.IsPinned)
                    ? "All your pinned apps are open. To pin another, right-click it."
                    : "Nothing is pinned. Right-click an app to pin it.").Small().Muted().Pad(4).Wrap();
                return;
            }

            // One Tab stop. The library leaves moving within a grid of cells to whoever draws it.
            using (Column(label: "Apps").FillWidth().RovingFocus(Roving.Grid)
                .OnKey(Keys.Left, StepCommand(-1)).OnKey(Keys.Right, StepCommand(1))
                .OnKey(Keys.Up, StepCommand(-Across)).OnKey(Keys.Down, StepCommand(Across)))
            {
                for (int row = 0; row < items.Length; row += Across)
                {
                    using (Row(id: 2000 + row).FillWidth())
                    {
                        foreach (DockItem item in items.AsSpan(row, Math.Min(Across, items.Length - row)))
                        {
                            Cell(theme, item);
                        }
                    }
                }
            }
        }
    }

    private void Cell(Theme theme, DockItem item)
    {
        using (Column(id: item.Id, label: item.Name).Size(MathF.Round(CellWide * Grown), MathF.Round(CellHigh * Grown)).PadX(4).Gap(6).Center().Key(theme)
            .OnClick(PressCommand(item.Id)).OnMiddleClick(StartCommand(item.Id)).OnContextMenu(MenuCommand(item.Id))
            .Role(Role.Button).Tooltip(item.Name).RingsFocus())
        {
            AppIcon(item.Icon, 32);
            using (Row().FillWidth().JustifyCenter().MinWidth(0))
            {
                Text(item.Name).Caption().Ellipsis().MinWidth(0);
            }
        }
    }

    private DockItem? Of(long id) => Shell.Dock.FirstOrDefault(item => item.Id == id);

    [Command]
    private void Step(int by)
    {
        DockItem[] items = Waiting;
        int at = Array.FindIndex(items, item => FocusIsIn(item.Id));
        if (at < 0)
        {
            return;
        }

        int to = at + by;
        // Down from above a gap in a short last row goes to its last app.
        if (by == Across && to >= items.Length && at / Across < (items.Length - 1) / Across)
        {
            to = items.Length - 1;
        }

        if (to >= 0 && to < items.Length)
        {
            Focus(items[to].Id);
        }
    }

    [Command]
    private void Press(long id)
    {
        if (Of(id) is { } item)
        {
            Shell.Press(item);
        }
    }

    [Command]
    private void Start(long id)
    {
        if (Of(id)?.App is { } app)
        {
            Shell.Launch(app);
        }
    }

    [Command]
    private void Menu(long id)
    {
        if (Of(id) is { } item)
        {
            Shell.OpenMenu(item, Spot, Centre);
        }
    }

    [Command]
    private void Keep() => Shell.SetPinsInDrawer(false);
}
