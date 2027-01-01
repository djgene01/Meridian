using Meridian.Services;

namespace Meridian.Ui;

/// <summary>A narrow rail, every app by letter, and the pinned ones as tiles.</summary>
public sealed partial class LauncherApp
{
    private const float TileSmall = 88, TileWide = 182;

    private void Tiles(Theme theme)
    {
        using (Row().FillWidth().Grow().MinHeight(0))
        {
            using (Column(label: "Rail").Width(48).KeepSize().FillHeight().JustifyEnd().Gap(4).PadY(8).Fill(theme.RaisedSurface))
            {
                Rail(theme, new MenuNode(Account) { Sub = AccountMenu }, null);
                Rail(theme, Folder("Documents", Marks.Document, Environment.SpecialFolder.MyDocuments), Marks.Document);
                Rail(theme, Folder("Pictures", Marks.Picture, Environment.SpecialFolder.MyPictures), Marks.Picture);
                Rail(theme, new MenuNode("Settings") { Sub = SettingsMenu }, Marks.Sliders);
                Rail(theme, new MenuNode("Power") { Sub = PowerMenu }, Marks.Power);
            }

            using (Column().Width(280).KeepSize().FillHeight())
            {
                SearchBox(theme, always: true);
                if (_powerOpen)
                {
                    PowerView(theme);
                }
                else
                {
                    Found(theme);
                }
            }

            using (Column(label: "Pinned").Grow().MinWidth(0).FillHeight().Pad(10).ScrollY().Border(new Edges(1, 0, 0, 0), theme.Border))
            {
                List<MenuNode> pinned = Pinned();
                if (pinned.Count == 0)
                {
                    Text("Apps you pin to the bar are shown here as tiles.").Small().Muted().Wrap();
                }

                using (Row().FillWidth().Gap(6).WrapItems())
                {
                    foreach (MenuNode node in pinned)
                    {
                        Tile(theme, node);
                    }
                }
            }
        }
    }

    // The rail's lines are the first the menu describes.
    private const int RailLines = 5;

    private bool IsRail(int index) => Style == StartStyle.Tiles10 && index < RailLines;

    private void Rail(Theme theme, MenuNode node, VectorPath? mark)
    {
        int index = _nav.Count;
        _nav.Add(node);
        if (!_pointers.TryGetValue(index, out PointerState? pointer))
        {
            _pointers[index] = pointer = new PointerState();
        }

        using (Column(id: FirstNodeId + index, label: node.Name).Size(48, 40).Center().KeepSize().Key(theme, FlyOpensFrom(-1, index))
            .OnClick(PickCommand(index)).OnPointerMove(pointer, OverNodeCommand(index)).Role(Role.Button).KeepsFocus().RingsFocus().Tooltip(node.Name))
        {
            if (mark is { } drawn)
            {
                Icon(drawn).Size(18).TextColor(theme.Text).Decorative();
            }
            else
            {
                Face(theme, 28);
            }
        }
    }

    private void Tile(Theme theme, MenuNode node)
    {
        int index = _nav.Count;
        _nav.Add(node);
        AppEntry app = node.App!;
        bool wide = Shell.Settings.WideTiles?.Contains(app.Id) == true;
        using (Column(id: FirstNodeId + index, label: node.Name).Size(wide ? TileWide : TileSmall, TileSmall).KeepSize().Center().Gap(6).Pad(4)
            .Fill(theme.RaisedSurface).HoverFill(theme.Selection).PressedFill(theme.Pressed).Radius(Skin.Control)
            .OnClick(PickCommand(index)).OnContextMenu(NodeMenuCommand(index)).Role(Role.Button).KeepsFocus().RingsFocus())
        {
            AppIcon(app.Icon, 36);
            Text(node.Name).Caption().MaxWidth((wide ? TileWide : TileSmall) - 8).Ellipsis();
        }
    }

    private List<MenuNode> AccountMenu() => [Command("Lock"), Command("Sign out")];

    [Command]
    private void SizeTile(int index)
    {
        _nodeMenu = -1;
        if (index < _nav.Count && _nav[index].App is { } app)
        {
            List<string> wide = Shell.Settings.WideTiles ??= [];
            if (!wide.Remove(app.Id))
            {
                wide.Add(app.Id);
            }

            Shell.Save();
        }
    }
}
