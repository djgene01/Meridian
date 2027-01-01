using Meridian.Native;

namespace Meridian.Ui;

/// <summary>One submenu of the start menu. It only shows: what is open and lit is the menu's to know.</summary>
public sealed partial class FlyoutApp(LauncherApp menu, int level, string name) : SkinnedApp
{
    private const int FirstId = 3000;
    private readonly Dictionary<int, PointerState> _pointers = [];
    private int _shown = -1;
    private bool _shut;

    public nint Handle { get; private set; }

    protected override void Started(UiContext ui)
    {
        // For the theme.
        menu.Surfaces.Opened(this);
        if (_shut)
        {
            Window.Close();
            return;
        }

        if (!ui.IsHeadless)
        {
            Handle = Window.Native.Window;
            Surface.Adopt(Handle, false, Skin.Corner);
            // The keys stay with the menu.
            Services.WindowList.ForceForeground(menu.Own.Native.Window);
        }
    }

    public override void OnWindowChanged(UiContext ui, WindowChanges changes)
    {
        if (!ui.IsHeadless && !_shut && (changes & WindowChanges.Active) != 0 && !Window.IsActive)
        {
            menu.SubmenuLeft();
        }
    }

    public void Shut()
    {
        _shut = true;
        if (Handle != 0 || Context?.IsHeadless == true)
        {
            Window.Close();
        }
    }

    public override void OnClosed(UiContext ui) => menu.Surfaces.Closed(this);

    protected override void Render()
    {
        Theme theme = Colors;
        Frame(theme);
        Shortcut(Keys.Escape, BackCommand);
        Shortcut(Keys.Left, BackCommand);
        Shortcut(Keys.Up, MoveCommand(-1));
        Shortcut(Keys.Down, MoveCommand(1));
        Shortcut(Keys.Right, IntoCommand);
        Shortcut(Keys.Enter, EnterCommand);
        if (!double.IsPositiveInfinity(menu.PendingAt))
        {
            At(menu.PendingAt, SettleCommand);
        }

        List<MenuNode> items = menu.FlyItems(level);
        using (Column(id: 1, role: Role.Menu, label: name).FillWidth().Grow().MinHeight(0).Pad(6).ScrollY())
        {
            for (int i = 0; i < items.Count; i++)
            {
                MenuNode node = items[i];
                if (node.IsLine)
                {
                    Box(id: FirstId + i).FillWidth().Height(1).Margin(new Edges(4, 4, 4, 4)).Fill(theme.Border).KeepSize().Decorative();
                    continue;
                }

                bool lit = menu.FlyAt(level) == i || menu.FlyOpensFrom(level, i);
                Inks inks = Skin.RowInksOr(theme, lit);
                if (!_pointers.TryGetValue(i, out PointerState? pointer))
                {
                    _pointers[i] = pointer = new PointerState();
                }

                using (Row(id: FirstId + i, label: node.Name).FillWidth().Height(32).KeepSize().PadX(8).Gap(8).ItemsCenter()
                    .ListRow(theme, lit).OnClick(PickCommand(i)).OnPointerMove(pointer, OverCommand(i)).Role(Role.MenuItem).KeepsFocus())
                {
                    using (Column().Size(20).Center().Decorative())
                    {
                        if (node.App is { } app)
                        {
                            AppIcon(app.Icon, 20, lit);
                        }
                        else if (menu.Coloured(node) is { } picture)
                        {
                            Icon(picture).Size(18).Decorative();
                        }
                        else if (node.Mark is { } mark)
                        {
                            Icon(mark).Size(16).TextColor(inks.Muted);
                        }
                    }

                    Text(node.Name).Small().TextColor(node.Open == null && node.Sub == null ? inks.Muted : inks.Text).Grow().MinWidth(0).Ellipsis();
                    if (node.Sub != null)
                    {
                        Text("›").TextColor(inks.Muted).Decorative();
                    }
                }
            }
        }

        Rim();
        int at = menu.FlyAt(level);
        if (at >= 0 && at != _shown)
        {
            ScrollIntoView(FirstId + at);
        }

        _shown = at;
    }

    public RectF RowOf(int index) => BoundsOf(FirstId + index);

    [Command]
    private void Pick(int index) => menu.PickInFly(level, index, RowOf(index));

    [Command]
    private void Over(int index)
    {
        if (_pointers[index].Inside)
        {
            menu.Point(level, index, RowOf(index), _pointers[index].WindowPoint, Now);
        }
    }

    [Command]
    private void Settle() => menu.Settle();

    // A click may have put the keys here: they mean what they mean in the menu.
    [Command]
    private void Back() => menu.Nav(Keys.Left);

    [Command]
    private void Move(int by) => menu.Nav(by < 0 ? Keys.Up : Keys.Down);

    [Command]
    private void Into() => menu.Nav(Keys.Right);

    [Command]
    private void Enter() => menu.Nav(Keys.Enter);
}
