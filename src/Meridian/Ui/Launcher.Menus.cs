using CushtyUI.Imaging;

namespace Meridian.Ui;

/// <summary>What the menus of the styles other than Meridian's share: their lines, their keys, their search.</summary>
public sealed partial class LauncherApp
{
    private const int FirstNodeId = 2000, CatchId = 89;
    private readonly TextState _caught = new();
    private readonly List<MenuNode> _nav = [];
    private readonly Dictionary<int, PointerState> _pointers = [];
    private int _at = -1, _nodeMenu = -1;
    private bool _finding;

    public override float Width => Style switch
    {
        StartStyle.Classic95 or StartStyle.Classic98 => 260,
        StartStyle.TwoColumnXp or StartStyle.TwoColumn7 => 440,
        StartStyle.Tiles10 => 720,
        _ => 700,
    };

    public override float Height => Style switch
    {
        // As high as its lines: a narrow column has no spare room.
        StartStyle.Classic95 or StartStyle.Classic98 => ClassicHeight,
        StartStyle.TwoColumnXp => 520,
        StartStyle.TwoColumn7 => 540,
        StartStyle.Tiles10 => 560,
        _ => 600,
    };

    protected override bool IsCaptioned => Style == StartStyle.Meridian;

    private int MenuLeft() => Spot.Bounds.Left + (int)(Shell.Margin * Spot.Scale);

    private int MenuTop() => Shell.BarTop(Spot) - (int)MathF.Ceiling((Shell.Margin + Height + Room(Skin)) * Spot.Scale);

    /// <summary>Whether the keys walk the lines of the menu; while something is typed they walk what is found.</summary>
    private bool IsWalking => !IsSearching && !_powerOpen && Style != StartStyle.Meridian && Style != StartStyle.Tiles10;

    private void MenuBody(Theme theme)
    {
        _nav.Clear();
        if (!double.IsPositiveInfinity(PendingAt))
        {
            At(PendingAt, SettleMenuCommand);
        }

        // A text field keeps Left and Right even while empty, so until something is typed the keys are here, and they
        // open and close the submenus.
        using Container keys = Column(id: CatchId, label: "Start menu").FillWidth().Grow().MinHeight(0).Focusable().FocusRing(false)
            // The narrow column keeps them a little inside the frame, where a ring would have room.
            .Margin(IsClassic ? 2 : 0)
            .OnText(_caught, CaughtCommand)
            .OnKey(Keys.Enter, KeyCommand(Keys.Enter)).OnKey(Keys.Enter, KeyModifiers.Ctrl, CtrlEnterCommand)
            .OnKey(Keys.P, KeyModifiers.Ctrl, CtrlPinCommand).OnKey(Keys.Escape, KeyCommand(Keys.Escape))
            .OnKey(Keys.Down, KeyCommand(Keys.Down)).OnKey(Keys.Up, KeyCommand(Keys.Up))
            .OnKey(Keys.Right, KeyCommand(Keys.Right)).OnKey(Keys.Left, KeyCommand(Keys.Left));
        switch (Style)
        {
            case StartStyle.Classic95 or StartStyle.Classic98:
                Classic(theme);
                break;
            case StartStyle.TwoColumnXp:
                TwoColumnXp(theme);
                break;
            case StartStyle.TwoColumn7:
                TwoColumn7(theme);
                break;
            default:
                Tiles(theme);
                break;
        }

        if (_nodeMenu >= 0 && _nodeMenu < _nav.Count && _nav[_nodeMenu].App is { } app)
        {
            using (ContextMenu().OnDismiss(DropNodeMenuCommand))
            {
                MenuItem("Open", PickCommand(_nodeMenu));
                MenuItem("Open as administrator", ElevateNodeCommand(_nodeMenu), new KeyChord(Keys.Enter, KeyModifiers.Ctrl));
                MenuItem(Shell.IsPinned(app.Id) ? "Unpin from the bar" : "Pin to the bar", PinNodeCommand(_nodeMenu), new KeyChord(Keys.P, KeyModifiers.Ctrl));
                if (Style == StartStyle.Tiles10 && Shell.IsPinned(app.Id))
                {
                    MenuItem(Shell.Settings.WideTiles?.Contains(app.Id) == true ? "Make the tile small" : "Make the tile wide", SizeTileCommand(_nodeMenu));
                }

                if (_nav[_nodeMenu].IsFrequent)
                {
                    MenuItem("Remove from this list", ForgetCommand(_nodeMenu));
                }
            }
        }
    }

    /// <summary>The field that keeps the keys. Where the menu of its time had none, it takes no room until something is
    /// typed or Find is chosen.</summary>
    private void SearchBox(Theme theme, bool always)
    {
        bool shown = always || IsSearching || _finding;
        using (Row(id: 90).FillWidth().Height(shown ? 36 : 0).KeepSize().PadX(shown ? 6 : 0).PadY(shown ? 3 : 0).Opacity(shown ? 1 : 0))
        {
            using (Row().Grow().MinWidth(0).PadX(8).Gap(6).ItemsCenter().Fill(theme.Field).Radius(Skin.Control)
                .Edge(Skin, Relief.Sunken).Border(Skin.IsChiselled ? 0 : 1, Skin.IsChiselled ? ColorF.Transparent : theme.FieldBorder))
            {
                Icon(Marks.Search).Size(14).TextColor(theme.MutedText).Decorative();
                TextElement(theme);
            }
        }
    }

    private void TextElement(Theme theme)
    {
        TextField(_query, "Search", id: FieldId, label: "Search")
            .Grow().MinWidth(0).Fill(ColorF.Transparent).Border(0, ColorF.Transparent).Pad(0).FocusRing(false).OnChange(TypedCommand)
            .OnKey(Keys.Enter, KeyCommand(Keys.Enter)).OnKey(Keys.Enter, KeyModifiers.Ctrl, CtrlEnterCommand)
            .OnKey(Keys.P, KeyModifiers.Ctrl, CtrlPinCommand).OnKey(Keys.Escape, KeyCommand(Keys.Escape))
            .OnKey(Keys.Down, KeyCommand(Keys.Down)).OnKey(Keys.Up, KeyCommand(Keys.Up))
            .OnKey(Keys.PageDown, StepCommand(8)).OnKey(Keys.PageUp, StepCommand(-8));
    }

    /// <summary>Where the keys rest while nothing is typed. The tiles have no submenus to walk, so theirs is the field.</summary>
    private void FocusKeys() => Focus(Style is StartStyle.Meridian or StartStyle.Tiles10 ? FieldId : CatchId);

    [Command]
    private void Caught()
    {
        _query.Insert(_caught.Text);
        Typed();
        Focus(FieldId);
    }

    /// <summary>What is found, in place of the menu's own lines.</summary>
    private void Found(Theme theme)
    {
        using (Column().FillWidth().Grow().MinHeight(0))
        {
            List(theme);
        }
    }

    private void Line(Theme theme, int id)
    {
        Skin skin = Skin;
        ColorF color = skin.Part("separator")?.First ?? theme.Border;
        if (skin.Separators == "line")
        {
            Box(id: id).FillWidth().Height(1).Margin(new Edges(6, 4, 6, 4)).KeepSize().Fill(color).Decorative();
            return;
        }

        bool etched = skin.Separators == "etched";
        using (Row(id: id).FillWidth().Height(etched ? 2 : 1).Margin(new Edges(6, 4, 6, 4)).KeepSize().Decorative())
        {
            if (etched)
            {
                using (Column(id: 1).Grow().FillHeight())
                {
                    Box().FillWidth().Height(1).Fill(skin.IsChiselled ? skin.Shade : color);
                    Box().FillWidth().Height(1).Fill(skin.IsChiselled ? skin.Light : ColorF.White);
                }
            }
            else
            {
                Box(id: 2).Grow().FillHeight().Gradient(GradientFill.Linear(color.WithAlpha(0), color, 90));
                Box(id: 3).Grow().FillHeight().Gradient(GradientFill.Linear(color, color.WithAlpha(0), 90));
            }
        }
    }

    /// <summary>One line of the menu. It is numbered in the order it is described, which is the order the keys walk.</summary>
    private void Node(Theme theme, MenuNode node, float high, Inks? rest = null, float icon = 24, string? detail = null, bool bare = false)
    {
        if (node.IsLine)
        {
            Line(theme, 1900 + _nav.Count);
            return;
        }

        int index = _nav.Count;
        _nav.Add(node);
        bool lit = index == _at && !IsSearching || FlyOpensFrom(-1, index);
        Inks inks = lit ? Skin.RowInksOr(theme, true) : rest ?? Skin.RowInksOr(theme, false);
        if (!_pointers.TryGetValue(index, out PointerState? pointer))
        {
            _pointers[index] = pointer = new PointerState();
        }

        using (Row(id: FirstNodeId + index, label: node.Name).FillWidth().Height(high).KeepSize().PadX(8).Gap(10).ItemsCenter()
            .ListRow(theme, lit).OnClick(PickCommand(index)).OnContextMenu(NodeMenuCommand(index))
            .OnPointerMove(pointer, OverNodeCommand(index)).Role(Role.MenuItem).KeepsFocus())
        {
            // A line inside an opened folder is set in, mark and all.
            if (node.Depth > 0)
            {
                Box().Width((node.Depth * 16) - 10).KeepSize();
            }

            if (node.Centred)
            {
                Box().Grow();
            }
            else
            {
                NodeMark(node, inks, icon, lit);
            }

            using (node.Centred ? Column().MinWidth(0) : Column().Grow().MinWidth(0))
            {
                // Bare: the arrow alone is the button, and the name is for a screen reader.
                if (!bare)
                {
                    Element name = Text(node.Name).Bold(node.Strong || node.Centred).TextColor(inks.Text).Ellipsis();
                    if (Skin.MenuFont is { } face)
                    {
                        name.Font(face);
                    }
                }

                if (detail != null)
                {
                    Text(detail).Caption().TextColor(inks.Muted).Ellipsis();
                }
            }

            if (node.Centred)
            {
                NodeMark(node, inks, icon, lit);
                Box().Grow();
            }
            else if (node.Sub != null)
            {
                Text("›").TextColor(inks.Muted).Decorative();
            }
        }
    }

    private void NodeMark(MenuNode node, Inks inks, float icon, bool lit)
    {
        if (node.App is { } app)
        {
            AppIcon(app.Icon, icon, lit);
        }
        else if (Coloured(node) is { } picture)
        {
            Icon(picture).Size(icon).Decorative();
        }
        else if (node.Mark is { } mark)
        {
            Container badge = Column().Size(icon).Center().Decorative();
            using (node.Badge is { } round ? badge.Fill(round).Radius(icon / 2) : badge)
            {
                Icon(mark).Size(icon - 4).TextColor(node.Badge != null ? ColorF.White : inks.Muted);
            }
        }
    }

    /// <summary>The line's picture in colours, in the menus whose time had them; a theme that redraws apps' icons in its
    /// own few colours keeps the plain mark.</summary>
    internal VectorPath? Coloured(MenuNode node) =>
        (IsClassic || Style == StartStyle.TwoColumnXp) && Skin.Pictures == PictureStyle.AsTheyAre && node.Badge == null && !node.Centred ? MenuIcons.For(node) : null;

    /// <summary>Sleep and the ways to leave, in place of the menu until one is chosen or it is left.</summary>
    private void PowerView(Theme theme)
    {
        using (Column(label: "Ways to leave").FillWidth().Grow().MinHeight(0).Pad(8).Gap(8).ScrollY())
        {
            PowerRow();
            Push("Back", BackToMenuCommand).Id(91);
        }
    }

    // ---- Keys and pointer ------------------------------------------------------------------------------------------

    public void Nav(int key)
    {
        int level = _flies.Count - 1;
        if (key == Keys.Escape)
        {
            // One level at a time.
            if (level >= 0)
            {
                CloseFlies(level);
            }
            else if (_powerOpen && Style != StartStyle.Meridian)
            {
                _powerOpen = false;
                Stay();
            }
            else if (_allOpen)
            {
                CloseAll();
            }
            else
            {
                Shell.ClosePanel();
                return;
            }

            Repaint();
            return;
        }

        if (!IsWalking && level < 0)
        {
            if (key == Keys.Down || key == Keys.Up)
            {
                Step(key == Keys.Down ? 1 : -1);
            }
            else if (key == Keys.Enter)
            {
                OpenActive();
            }

            Repaint();
            return;
        }

        List<MenuNode> items = level < 0 ? _nav : _flies[level].Items;
        int at = level < 0 ? _at : _flies[level].At;
        if (items.Count == 0)
        {
            return;
        }

        if (key == Keys.Down || key == Keys.Up)
        {
            at = Next(items, at, key == Keys.Down ? 1 : -1);
            if (level < 0)
            {
                _at = at;
                ScrollIntoView(FirstNodeId + at);
            }
            else
            {
                _flies[level].At = at;
            }
        }
        else if (key == Keys.Left)
        {
            if (level >= 0)
            {
                CloseFlies(level);
            }
            else if (_allOpen)
            {
                CloseAll();
            }
        }
        else if (at >= 0 && at < items.Count && (key == Keys.Right || key == Keys.Enter))
        {
            MenuNode node = items[at];
            if (node.Sub != null)
            {
                RectF row = level < 0 ? BoundsOf(FirstNodeId + at) : _flies[level].Own.RowOf(at);
                OpenSub(level, at, row, byKey: true);
            }
            else if (key == Keys.Enter)
            {
                Run(node);
            }
        }

        Repaint();
    }

    [Command]
    private void Key(int key) => Nav(key);

    [Command]
    private void CtrlEnter()
    {
        if (!IsWalking)
        {
            ElevateActive();
        }
        else if (Lit() is { App: { } app })
        {
            CloseFlies(0);
            Shell.Launch(app, true);
        }
    }

    [Command]
    private void CtrlPin()
    {
        if (!IsWalking)
        {
            PinActive();
        }
        else if (Lit() is { App: { } app })
        {
            Shell.SetPinned(app.Id, !Shell.IsPinned(app.Id));
            CloseFlies(0);
        }
    }

    private MenuNode? Lit()
    {
        if (_flies.Count > 0)
        {
            Fly fly = _flies[^1];
            return fly.At >= 0 ? fly.Items[fly.At] : null;
        }

        return _at >= 0 && _at < _nav.Count ? _nav[_at] : null;
    }

    [Command]
    private void Pick(int index)
    {
        _nodeMenu = -1;
        if (index >= _nav.Count)
        {
            return;
        }

        _at = index;
        MenuNode node = _nav[index];
        if (node.Sub != null)
        {
            OpenSub(-1, index, BoundsOf(FirstNodeId + index), byKey: false);
        }
        else
        {
            Run(node);
        }
    }

    [Command]
    private void OverNode(int index)
    {
        if (_pointers[index].Inside)
        {
            Point(-1, index, BoundsOf(FirstNodeId + index), _pointers[index].WindowPoint, Now);
        }
    }

    [Command]
    private void SettleMenu() => Settle();

    [Command]
    private void NodeMenu(int index)
    {
        CloseFlies(0);
        (_nodeMenu, _at) = (index, index);
    }

    [Command]
    private void DropNodeMenu() => _nodeMenu = -1;

    [Command]
    private void ElevateNode(int index)
    {
        _nodeMenu = -1;
        if (index < _nav.Count && _nav[index].App is { } app)
        {
            Shell.Launch(app, true);
        }
    }

    [Command]
    private void PinNode(int index)
    {
        _nodeMenu = -1;
        if (index < _nav.Count && _nav[index].App is { } app)
        {
            Shell.SetPinned(app.Id, !Shell.IsPinned(app.Id));
        }
    }

    [Command]
    private void Forget(int index)
    {
        _nodeMenu = -1;
        if (index < _nav.Count && _nav[index].App is { } app)
        {
            Shell.Uses.Forget(app.Id);
        }
    }

    [Command]
    private void BackToMenu()
    {
        _powerOpen = false;
        Stay();
        FocusKeys();
    }
}
