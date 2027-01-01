using System.Numerics;
using CushtyUI.Hosting;
using Meridian.Native;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The desktop of one screen: the theme's wallpaper and the icons over it, with the mouse and the keys working
/// on them as they do in Windows.</summary>
public sealed partial class DeskApp(Shell shell, MonitorSpot spot) : WidgetsApp
{
    /// <summary>How high a line of an icon's name is, before the text size of Windows.</summary>
    public const float LineHigh = 17;

    private const int FieldId = 1;
    private const float Slack = 5;
    private readonly PointerDrag _drag = new();
    private readonly TextState _typed = new();
    private long _at, _from;
    private bool _keys, _moves, _lassoes;
    private long[] _had = [];
    private string _find = "";
    private long _findUntil;

    public AppWindow Own => Window;

    public MonitorSpot Spot { get; } = spot;

    public static WindowOptions Options(MonitorSpot spot) => new()
    {
        Title = "Meridian desktop", Frame = WindowFrame.None, Owned = false, TopMost = false, Resizable = false,
        X = spot.Bounds.Left, Y = spot.Bounds.Top,
        Width = (int)MathF.Round(spot.Bounds.Width / spot.Scale), Height = (int)MathF.Round(spot.Bounds.Height / spot.Scale),
    };

    protected override void Started(UiContext ui)
    {
        shell.Opened(this);
        if (!ui.IsHeadless)
        {
            nint hwnd = Window.Native.Window;
            Surface.Adopt(hwnd, true, Surface.Corner.Square, atBottom: true);
            // To the pixel, where the scale would round it, and under everything that is open.
            Win.SetWindowPos(hwnd, 1, Spot.Bounds.Left, Spot.Bounds.Top, Spot.Bounds.Width, Spot.Bounds.Height, Win.SwpNoActivate);
        }

        Focus(FieldId);
    }

    public override void OnClosed(UiContext ui) => shell.Closed(this);

    // Alt+F4 on the desktop is a wish to leave Windows, not to close the desktop. Windows itself may always close it.
    public override bool OnCloseRequested(UiContext ui, CloseReason reason)
    {
        if (reason != CloseReason.User)
        {
            return true;
        }

        shell.Toggle(PanelKind.Quick, Spot);
        return false;
    }

    protected override void Render()
    {
        Theme theme = Colors;
        Backdrop? backdrop = shell.BackdropOf(Spot);
        Root.Fill(shell.Ground);
        if (backdrop?.Pixels != null)
        {
            GpuSurface(static () => new BackdropView(), backdrop).Absolute(0, 0).Size(Context.Width, Context.Height).HitTest(false).Decorative();
        }
        else if (Skin.Ground == null && Skin.Backdrop is { } plain)
        {
            Root.Gradient(plain);
        }

        shell.DeskDrawnAt(TextScale);
        DeskGrid grid = shell.GridOf(Spot);
        using (Column(id: FieldId, label: "Desktop").Absolute(0, 0).Size(Context.Width, Context.Height).Focusable().FocusRing(false).Role(Role.ListBox)
            .OnDrag(_drag, PressedCommand).OnContextMenu(AskedCommand).OnFileDrop(DroppedCommand).OnText(_typed, TypedCommand)
            .OnKey(Keys.Left, StepCommand(new Point2(-1, 0))).OnKey(Keys.Right, StepCommand(new Point2(1, 0)))
            .OnKey(Keys.Up, StepCommand(new Point2(0, -1))).OnKey(Keys.Down, StepCommand(new Point2(0, 1)))
            .OnKey(Keys.Left, KeyModifiers.Shift, StretchCommand(new Point2(-1, 0))).OnKey(Keys.Right, KeyModifiers.Shift, StretchCommand(new Point2(1, 0)))
            .OnKey(Keys.Up, KeyModifiers.Shift, StretchCommand(new Point2(0, -1))).OnKey(Keys.Down, KeyModifiers.Shift, StretchCommand(new Point2(0, 1)))
            .OnKey(Keys.Enter, OpenCommand).OnKey(Keys.F2, RenameCommand).OnKey(Keys.Delete, DeleteCommand).OnKey(Keys.Escape, LetGoCommand)
            .OnKey(Keys.A, KeyModifiers.Ctrl, AllCommand).OnKey(Keys.C, KeyModifiers.Ctrl, HoldCommand(false)).OnKey(Keys.X, KeyModifiers.Ctrl, HoldCommand(true))
            .OnKey(Keys.V, KeyModifiers.Ctrl, PasteCommand).OnKey(Keys.F5, AgainCommand))
        {
            if (shell.Settings.ShowDeskIcons && shell.DeskProblem is { } problem)
            {
                Trouble(theme, problem);
            }
            else if (shell.Settings.ShowDeskIcons)
            {
                Icons(theme, grid);
                Lasso(theme);
            }
        }

        Widgets(theme);
    }

    private void Trouble(Theme theme, string problem)
    {
        using (Column().FillWidth().Grow().Center())
        using (Column(id: 2).MaxWidth(420).Pad(20).Gap(8).Fill(theme.Surface).Border(1, theme.Border))
        {
            Text("The files on your desktop can't be read");
            Text(problem).Small().Muted().Wrap();
            Push("Try again", AgainCommand);
        }
    }

    // ---- Icons -----------------------------------------------------------------------------------------------------

    private void Icons(Theme theme, DeskGrid grid)
    {
        (int X, int Y)? drag = shell.DeskDrag;
        DeskItem? over = drag != null ? shell.DeskOver : null;
        foreach ((DeskItem item, int column, int row) in shell.DeskOf(Spot))
        {
            (float x, float y) = grid.At(column, row);
            Item(theme, grid, item, x, y, shell.DeskPicked.Contains(item.Id) || item == over, drag != null && shell.DeskPicked.Contains(item.Id) ? 0.35f : 1, false);
        }

        if (drag is not { } by)
        {
            return;
        }

        // What is held is drawn on whichever screen it is over.
        foreach (DeskItem item in shell.Picked)
        {
            if (shell.CornerOf(item) is { } corner)
            {
                float x = (corner.X + by.X - Spot.Bounds.Left) / Spot.Scale, y = (corner.Y + by.Y - Spot.Bounds.Top) / Spot.Scale;
                if (x > -grid.Wide && y > -grid.High && x < Context.Width && y < Context.Height)
                {
                    Item(theme, grid, item, x, y, true, 0.85f, true);
                }
            }
        }
    }

    private void Item(Theme theme, DeskGrid grid, DeskItem item, float x, float y, bool lit, float opacity, bool isHeld)
    {
        Skin skin = Skin;
        float size = shell.Settings.DeskIconSize, text = TextScale;
        bool isAt = _keys && item.Id == _at && Window.IsActive && !isHeld;
        ColorF ground = shell.Ground, ink = skin.GroundText ?? theme.Text;
        // The words have a ground of their own, so they can be read over any picture.
        ColorF plate = lit && skin.IsPeriod ? skin.RowFill ?? theme.Selection : skin.Pictures == PictureStyle.AsTheyAre && !skin.IsChiselled ? ground with { A = 0.62f } : ground;
        if (lit && skin.IsPeriod)
        {
            plate = ColorF.Over(ground, plate);
            ink = skin.RowInksOr(theme, true).Text;
        }

        Container cell = Column(id: isHeld ? -item.Id : item.Id, label: item.Name).Absolute(x, y).Size(grid.Wide, grid.High).PadTop(6).Gap(4).ItemsCenter()
            .Opacity(opacity).Role(Role.Option).Selected(lit).Radius(skin.Control);
        if (isHeld)
        {
            cell.HitTest(false).Decorative();
        }
        else if (!skin.IsPeriod)
        {
            // Meridian's own lights the whole place; the period themes, as theirs did, the picture and its name.
            cell.Fill(lit ? ink with { A = 0.16f } : ColorF.Transparent).HoverFill(ink with { A = lit ? 0.16f : 0.08f });
        }

        using (cell)
        {
            // A chosen picture is tinted where the theme has pictures as they are; the older ones turn only the name round.
            bool tinted = lit && skin.IsPeriod && skin.Pictures == PictureStyle.AsTheyAre && !skin.IsChiselled;
            using (Column().Size(size).KeepSize().Fill(tinted ? plate with { A = 0.5f } : ColorF.Transparent).Radius(skin.Control).Decorative())
            {
                if (item.Icon != null)
                {
                    AppIcon(item.Icon, size);
                }
                else
                {
                    Icon(item.Kind switch { DeskKind.Folder => Marks.Folder, DeskKind.Bin => Marks.Bin, _ => Marks.Document }).Size(size).TextColor(ink);
                }
            }

            (string first, string second) = InLines(item.Name, grid.Wide - 10, skin.Advance * 0.9f * text);
            using (Column().ItemsCenter().MaxWidth(grid.Wide - 2).Border(1, isAt ? ink : ColorF.Transparent).Decorative())
            {
                Line(first, plate, ink, text, lit);
                if (second.Length > 0)
                {
                    Line(second, plate, ink, text, lit);
                }
            }
        }
    }

    private void Line(string words, ColorF plate, ColorF ink, float text, bool lit)
    {
        bool shadowed = Skin.ShadowLabels;
        using (Row().Height(LineHigh * text).PadX(4).ItemsCenter().Fill(shadowed && !lit ? ColorF.Transparent : plate).KeepSize())
        {
            // On its plate a chosen name needs no shadow, and a dark one there couldn't be read.
            if (!shadowed || lit)
            {
                Text(words).Small().TextColor(ink).Ellipsis();
                return;
            }

            // One dark copy a pixel low and right, dimmed as the start button's is. A blurred plate behind each line
            // smudged, and left stripes between two lines.
            using (Column().MinWidth(0))
            {
                Text(words, id: 1).Small().TextColor(ColorF.Black).Ellipsis().Absolute(1, 1).FillWidth().Disabled().Decorative();
                Text(words, id: 2).Small().TextColor(ColorF.White).Ellipsis();
            }
        }
    }

    /// <summary>A name in at most two lines, broken between words where there are any; a longer one ends in dots.</summary>
    internal static (string First, string Second) InLines(string name, float wide, float advance)
    {
        int room = Math.Max(4, (int)(wide / advance));
        if (name.Length <= room)
        {
            return (name, "");
        }

        int cut = name.LastIndexOfAny([' ', '-', '_'], room - 1);
        if (cut < room / 3)
        {
            // Before the ending of a file, where the words have no better place.
            cut = name.LastIndexOf('.', room - 1);
        }

        if (cut < room / 3)
        {
            cut = InWord(name, room);
        }
        else if (name[cut] == '.')
        {
            cut--;
        }

        string second = name[(cut + 1)..].TrimStart();
        return (name[..(cut + 1)].TrimEnd(), second.Length <= room ? second : string.Concat(second.AsSpan(0, room - 1).TrimEnd(), "…"));
    }

    // One long word: before a capital inside it, as in PixelStudio, if both parts fit; or else where the room ends, but
    // not so that a letter or two are left over.
    private static int InWord(string name, int room)
    {
        for (int at = room - 1; at >= 2 && name.Length - at - 1 <= room; at--)
        {
            if (char.IsLower(name[at]) && char.IsUpper(name[at + 1]))
            {
                return at;
            }
        }

        return Math.Min(room - 1, Math.Max(2, name.Length - 4));
    }

    private void Lasso(Theme theme)
    {
        if (!_lassoes)
        {
            return;
        }

        RectF box = Box_();
        bool isPlain = Skin.Pictures != PictureStyle.AsTheyAre || Skin.IsChiselled;
        ColorF line = isPlain ? Skin.GroundText ?? theme.Text : theme.Accent;
        Box(id: 3).Absolute(box.X, box.Y).Size(box.Width, box.Height).Border(1, line).Fill(isPlain ? ColorF.Transparent : line with { A = 0.14f }).HitTest(false).Decorative();
    }

    private RectF Box_()
    {
        Vector2 a = _drag.StartPoint, b = _drag.Point;
        return new RectF(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y), MathF.Abs(a.X - b.X), MathF.Abs(a.Y - b.Y));
    }

    // ---- The mouse -------------------------------------------------------------------------------------------------

    /// <summary>The icon at a point. The room round an icon in its cell belongs to the desktop, so a rectangle can start
    /// there.</summary>
    private DeskItem? ItemAt(Vector2 at)
    {
        if (!shell.Settings.ShowDeskIcons)
        {
            return null;
        }

        DeskGrid grid = shell.GridOf(Spot);
        foreach ((DeskItem item, int column, int row) in shell.DeskOf(Spot))
        {
            if (Touches(grid, column, row, new RectF(at.X, at.Y, 0, 0)))
            {
                return item;
            }
        }

        return null;
    }

    private bool Touches(DeskGrid grid, int column, int row, RectF box)
    {
        (float x, float y) = grid.At(column, row);
        float high = Math.Min(grid.High, shell.Settings.DeskIconSize + 12 + (LineHigh * 2 * TextScale));
        return box.X <= x + grid.Wide - 6 && box.X + box.Width >= x + 6 && box.Y <= y + high && box.Y + box.Height >= y + 2;
    }

    [Command]
    private void Pressed()
    {
        switch (_drag.Phase)
        {
            case DragPhase.Down:
                Down();
                break;
            case DragPhase.Move:
                Moved();
                break;
            default:
                Released();
                break;
        }
    }

    private void Down()
    {
        _keys = _moves = _lassoes = false;
        shell.ClosePanel();
        Focus(FieldId);
        DeskItem? item = ItemAt(_drag.StartPoint);
        bool adds = _drag.Modifiers.HasFlag(KeyModifiers.Ctrl);
        _from = item?.Id ?? 0;
        _had = adds ? [.. shell.DeskPicked] : [];
        if (item == null)
        {
            if (!adds)
            {
                shell.Pick([]);
            }

            return;
        }

        if (_drag.Clicks == 2 && !adds)
        {
            shell.Pick([item.Id]);
            shell.OpenPicked();
            return;
        }

        if (_drag.Modifiers.HasFlag(KeyModifiers.Shift) && _at != 0)
        {
            Reach(_at, item.Id);
            return;
        }

        _at = item.Id;
        if (adds)
        {
            shell.Pick(shell.DeskPicked.Contains(item.Id) ? shell.DeskPicked.Where(id => id != item.Id) : shell.DeskPicked.Append(item.Id));
        }
        else if (!shell.DeskPicked.Contains(item.Id))
        {
            shell.Pick([item.Id]);
        }
    }

    private void Moved()
    {
        if (!_moves && !_lassoes)
        {
            if (_drag.Travel.Length() < Slack)
            {
                return;
            }

            _moves = _from != 0 && shell.DeskPicked.Contains(_from);
            _lassoes = _from == 0 && shell.Settings.ShowDeskIcons;
        }

        if (_moves)
        {
            (int x, int y) = Pointer();
            shell.DragDesk(((int)(_drag.Travel.X * Spot.Scale), (int)(_drag.Travel.Y * Spot.Scale)), x, y);
        }
        else if (_lassoes)
        {
            RectF box = Box_();
            DeskGrid grid = shell.GridOf(Spot);
            shell.Pick(_had.Concat(shell.DeskOf(Spot).Where(at => Touches(grid, at.Column, at.Row, box)).Select(static at => at.Item.Id)));
        }
    }

    private void Released()
    {
        if (_moves)
        {
            (int x, int y) = Pointer();
            shell.DropDesk(_drag.Cancelled ? null : shell.DeskItems.Find(item => item.Id == _from), x, y);
        }
        else if (!_lassoes && _from != 0 && _drag.Clicks == 1 && _drag.Modifiers == KeyModifiers.None && !_drag.Cancelled)
        {
            // A press on one of several keeps them all, to drag them; let go in place, it is a choice of that one.
            shell.Pick([_from]);
        }

        _moves = _lassoes = false;
    }

    /// <summary>Where the pointer is, in the screens' pixels.</summary>
    private (int X, int Y) Pointer() =>
        (Spot.Bounds.Left + (int)(_drag.WindowPoint.X * Spot.Scale), Spot.Bounds.Top + (int)(_drag.WindowPoint.Y * Spot.Scale));

    [Command]
    private void Asked()
    {
        Vector2 at = ContextPoint;
        bool byKeys = _keys && (Context.IsHeadless || (Win.GetAsyncKeyState(2) & 0x8001) == 0);
        DeskItem? item = byKeys ? shell.Picked.FirstOrDefault() : ItemAt(at);
        if (byKeys)
        {
            at = item != null ? Middle(item) : new Vector2(DeskGrid.Edge, DeskGrid.Edge);
        }
        else
        {
            _keys = false;
        }

        if (item == null)
        {
            shell.Pick([]);
        }
        else if (!shell.DeskPicked.Contains(item.Id))
        {
            _at = item.Id;
            shell.Pick([item.Id]);
        }

        OpenMenu(at, false);
    }

    private Vector2 Middle(DeskItem item)
    {
        DeskGrid grid = shell.GridOf(Spot);
        (float x, float y) = shell.PlaceOf(item) is { } place ? grid.At(place.Column, place.Row) : (0, 0);
        return new Vector2(x + (grid.Wide / 2), y + (shell.Settings.DeskIconSize / 2f) + 6);
    }

    private void OpenMenu(Vector2 at, bool renames)
    {
        (int column, int row) = shell.GridOf(Spot).Cell(at.X, at.Y);
        shell.OpenDeskMenu(new DeskMenuApp(shell, this, column, row, renames)
        {
            OpensAt = new POINT { X = Spot.Bounds.Left + (int)(at.X * Spot.Scale), Y = Spot.Bounds.Top + (int)(at.Y * Spot.Scale) },
        }, Spot);
    }

    [Command]
    private void Dropped()
    {
        (int column, int row) = shell.GridOf(Spot).Cell(Drag.TargetPoint.X, Drag.TargetPoint.Y);
        shell.DropOnDesk(Drag.Files, Spot, column, row, ItemAt(Drag.TargetPoint));
    }

    // ---- The keys --------------------------------------------------------------------------------------------------

    internal readonly record struct Point2(int X, int Y);

    [Command]
    private void Step(Point2 by)
    {
        if (Next(by) is { } next)
        {
            _at = next;
            shell.Pick([next]);
        }
    }

    [Command]
    private void Stretch(Point2 by)
    {
        if (Next(by) is { } next)
        {
            _at = next;
            shell.Pick(shell.DeskPicked.Append(next));
        }
    }

    /// <summary>The nearest icon that way, those in line with this one before the others.</summary>
    private long? Next(Point2 by)
    {
        _keys = true;
        (DeskItem Item, int Column, int Row)[] all = [.. shell.DeskOf(Spot)];
        if (all.Length == 0 || !shell.Settings.ShowDeskIcons)
        {
            return null;
        }

        int now = Array.FindIndex(all, at => at.Item.Id == _at);
        if (now < 0)
        {
            return all.MinBy(static at => (at.Column * 1000) + at.Row).Item.Id;
        }

        (_, int column, int row) = all[now];
        return all.Where(at => by.X != 0 ? (at.Column - column) * by.X > 0 : (at.Row - row) * by.Y > 0)
            .OrderBy(at => by.X != 0
                ? (Math.Abs(at.Row - row) * 4) + Math.Abs(at.Column - column)
                : (Math.Abs(at.Column - column) * 100) + Math.Abs(at.Row - row))
            .Select(static at => (long?)at.Item.Id).FirstOrDefault();
    }

    private void Reach(long from, long to)
    {
        (DeskItem Item, int Column, int Row)[] all = [.. shell.DeskOf(Spot)];
        int a = Array.FindIndex(all, at => at.Item.Id == from), b = Array.FindIndex(all, at => at.Item.Id == to);
        if (a < 0 || b < 0)
        {
            shell.Pick([to]);
            return;
        }

        (int left, int right) = (Math.Min(all[a].Column, all[b].Column), Math.Max(all[a].Column, all[b].Column));
        (int top, int bottom) = (Math.Min(all[a].Row, all[b].Row), Math.Max(all[a].Row, all[b].Row));
        shell.Pick(all.Where(at => at.Column >= left && at.Column <= right && at.Row >= top && at.Row <= bottom).Select(static at => at.Item.Id));
    }

    /// <summary>Letters go to the icon whose name starts with them.</summary>
    [Command]
    private void Typed()
    {
        _find = Environment.TickCount64 > _findUntil ? _typed.Text.ToString() : _find + _typed.Text.ToString();
        _findUntil = Environment.TickCount64 + 1000;
        if (_find.Trim().Length > 0
            && shell.DeskOf(Spot).Select(static at => at.Item).FirstOrDefault(item => item.Name.StartsWith(_find, StringComparison.CurrentCultureIgnoreCase)) is { } found)
        {
            (_keys, _at) = (true, found.Id);
            shell.Pick([found.Id]);
        }
    }

    [Command]
    private void Open() => shell.OpenPicked();

    public void NamePicked() => Rename();

    [Command]
    private void Rename()
    {
        if (shell.Picked.ToArray() is [{ IsReal: true } item])
        {
            OpenMenu(Middle(item), true);
        }
    }

    [Command]
    private void Delete() => shell.RecyclePicked();

    [Command]
    private void LetGo() => shell.Pick([]);

    [Command]
    private void All()
    {
        if (shell.Settings.ShowDeskIcons)
        {
            shell.Pick(shell.DeskItems.Select(static item => item.Id));
        }
    }

    [Command]
    private void Hold(bool cuts) => shell.HoldPicked(Hwnd, cuts);

    [Command]
    private void Paste() => shell.PasteOnDesk(Hwnd);

    [Command]
    private void Again() => shell.ReadDeskAgain();

    public nint Hwnd => Context.IsHeadless ? 0 : Window.Native.Window;
}
