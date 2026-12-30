using CushtyUI.Imaging;
using Meridian.Native;
using Meridian.Services;
using Meridian.Ui;

namespace Meridian;

/// <summary>The cells the icons of a screen stand in, in logical pixels.</summary>
public readonly record struct DeskGrid(int Columns, int Rows, float Wide, float High)
{
    public const float Edge = 8;

    public (float X, float Y) At(int column, int row) => (Edge + (column * Wide), Edge + (row * High));

    public (int Column, int Row) Cell(float x, float y) =>
        (Math.Clamp((int)((x - Edge) / Wide), 0, Columns - 1), Math.Clamp((int)((y - Edge) / High), 0, Rows - 1));
}

/// <summary>The desktop: a window of Meridian's own on each screen, under every other window and over the desktop of
/// Windows. That one is left as it is, so it is there again when Meridian goes.</summary>
public sealed partial class Shell
{
    private readonly List<DeskApp> _desks = [];
    private readonly Dictionary<string, Backdrop> _backdrops = [];
    private readonly Dictionary<string, string> _backdropKeys = [];
    private readonly Dictionary<(string Look, int Drawing), ImageSource?> _thumbs = [];
    private Dictionary<long, DeskPlace> _placed = [];
    private DeskWatch? _deskWatch;
    private int _slide = DateTime.Now.DayOfYear, _deskTurn;
    private long _nextSlide = long.MaxValue, _tidyAt = long.MaxValue;
    private int _tidied;

    public List<DeskItem> DeskItems { get; private set; } = [];

    /// <summary>The icons that are selected, on whichever screen.</summary>
    public HashSet<long> DeskPicked { get; } = [];

    /// <summary>How far the selected icons have been dragged, in the screens' pixels; null when they aren't.</summary>
    public (int X, int Y)? DeskDrag { get; private set; }

    /// <summary>Why the desktop couldn't be read.</summary>
    public string? DeskProblem { get; private set; }

    // ---- Windows ---------------------------------------------------------------------------------------------------

    private void OpenDesks()
    {
        if (!Settings.DrawsDesktop)
        {
            return;
        }

        if (_deskWatch == null)
        {
            if (IsSample)
            {
                TakeSampleDesk();
            }
            else
            {
                Pool("Desktop", ReadDesk);
                _deskWatch = IsDry ? null : new DeskWatch(() => Pool("Desktop", ReadDesk));
            }
        }

        _deskSpots = [.. IsDry && Environment.GetEnvironmentVariable("MERIDIAN_SCREENS") == null ? Monitors.All().Take(1) : Monitors.All()];
        ArrangeDesk();
        foreach (MonitorSpot spot in _deskSpots)
        {
            _ui!.OpenWindow(new DeskApp(this, spot), DeskApp.Options(spot));
        }

        ReadBackdrops();
    }

    private void CloseDesks()
    {
        _deskSpots = [];
        foreach (DeskApp desk in _desks.ToArray())
        {
            desk.Own.Close();
        }
    }

    public void SetDrawsDesktop(bool draws)
    {
        Settings.DrawsDesktop = draws;
        Save();
        if (draws)
        {
            OpenDesks();
            // A window that opens takes the keyboard from the settings.
            _settings?.Own.Raise();
        }
        else
        {
            CloseDesks();
            _deskWatch?.Dispose();
            _deskWatch = null;
            _backdrops.Clear();
            lock (_backdropKeys)
            {
                _backdropKeys.Clear();
            }
        }

        Refresh();
    }

    /// <summary>The window of the desktop on the screen the pointer is on, for the keyboard to go to when nothing else is
    /// open.</summary>
    private nint DeskWindow()
    {
        nint here = Here().Handle;
        return (_desks.Find(desk => desk.Spot.Handle == here) ?? _desks.FirstOrDefault())?.Own.Native.Window ?? 0;
    }

    /// <summary>Whether the desktop is drawn here. Asked on the thread of the keyboard hook.</summary>
    public bool HasDesk => Volatile.Read(ref _deskCount) > 0;

    private int _deskCount;
    private nint[] _putAway = [];

    /// <summary>Puts every window away, and brings them back the next time.</summary>
    private void PutAway()
    {
        nint[] open = [.. Windows.Where(static window => !window.IsMinimized).Select(static window => window.Handle)];
        if (open.Length == 0)
        {
            // The one that was on top comes last, so it is again.
            foreach (nint hwnd in _putAway.Reverse().Where(static hwnd => Win.IsWindow(hwnd) && Win.IsIconic(hwnd)))
            {
                Win.ShowWindowAsync(hwnd, 9);
            }

            _putAway = [];
            return;
        }

        _putAway = open;
        foreach (nint hwnd in open)
        {
            Win.ShowWindowAsync(hwnd, 7);
        }

        WindowList.ForceForeground(DeskWindow());
    }

    private bool IsDesk(nint hwnd) => hwnd != 0 && _desks.Exists(desk => desk.Own.IsOpen && desk.Own.Native.Window == hwnd);

    public void OpenDeskMenu(DeskMenuApp menu, MonitorSpot spot) => Open(menu, spot, 0);

    // ---- What is on it ---------------------------------------------------------------------------------------------

    public void ReadDeskAgain()
    {
        if (!IsSample)
        {
            Pool("Desktop", ReadDesk);
        }
    }

    private void ReadDesk()
    {
        List<(string Path, string Name, DeskKind Kind, DateTime Changed)> found;
        try
        {
            found = Desk.Read();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            OnUi(() => DeskProblem = error.Message);
            return;
        }

        Dictionary<string, POINT>? taken = null;
        if (Settings.DeskPlaces == null && !IsDry)
        {
            try
            {
                taken = Explorer.IconPlaces();
            }
            catch (Exception error)
            {
                Log.Write("Icon places", error);
            }
        }

        OnUi(() =>
        {
            DeskProblem = null;
            Dictionary<string, DeskItem> had = DeskItems.ToDictionary(static item => item.Path, StringComparer.OrdinalIgnoreCase);
            DeskItems =
            [
                .. found.DistinctBy(static file => file.Path, StringComparer.OrdinalIgnoreCase).Select(file =>
                {
                    DeskItem? old = had.GetValueOrDefault(file.Path);
                    return old != null && old.Name == file.Name && old.Changed == file.Changed ? old : new DeskItem
                    {
                        Id = IdOf("desk:" + file.Path), Path = file.Path, Name = file.Name, Kind = file.Kind, Changed = file.Changed, Icon = old?.Icon,
                    };
                }),
            ];
            DeskPicked.IntersectWith(DeskItems.Select(static item => item.Id));
            if (Settings.DeskPlaces == null)
            {
                Settings.DeskPlaces = [];
                TakePlaces(taken ?? []);
                Save();
            }

            ArrangeDesk();
            NameNewFolder();
            Pool("Desktop icons", ReadDeskIcons);
        });
    }

    private void ReadDeskIcons()
    {
        long shown = Environment.TickCount64;
        foreach (DeskItem item in DeskItems)
        {
            // The bin's changes as it fills.
            if (item.Icon == null || item.Kind == DeskKind.Bin)
            {
                item.Icon = Desk.ReadIcon(item.Path, item.Kind) ?? item.Icon;
                if (Environment.TickCount64 - shown > 150)
                {
                    shown = Environment.TickCount64;
                    OnUi(static () => { });
                }
            }
        }

        OnUi(static () => { });
    }

    public DeskGrid GridOf(MonitorSpot spot)
    {
        float text = TextScale, icon = Settings.DeskIconSize;
        float wide = (spot.Bounds.Width / spot.Scale) - (DeskGrid.Edge * 2);
        float high = (spot.Bounds.Height / spot.Scale) - Skin.BarHeight - Skin.Under - (DeskGrid.Edge * 2);
        // Room under the icon for two lines of its name.
        int columns = Math.Max(1, (int)(wide / Math.Max(icon + 28, 84 * text))), rows = Math.Max(1, (int)(high / (icon + 14 + (DeskApp.LineHigh * 2 * text))));
        return new DeskGrid(columns, rows, MathF.Floor(wide / columns), MathF.Floor(high / rows));
    }

    public DeskPlace? PlaceOf(DeskItem item) => _placed.GetValueOrDefault(item.Id);

    public IEnumerable<(DeskItem Item, int Column, int Row)> DeskOf(MonitorSpot spot)
    {
        foreach (DeskItem item in DeskItems)
        {
            if (_placed.TryGetValue(item.Id, out DeskPlace? place) && place.Screen == spot.Device)
            {
                yield return (item, place.Column, place.Row);
            }
        }
    }

    // Those with a desktop drawn here, the main one first.
    private MonitorSpot[] _deskSpots = [];

    // The text size the icons were last given their cells for.
    private float _deskText = 1;

    /// <summary>Larger text makes larger cells, and so fewer: the icons in those that go need others.</summary>
    public void DeskDrawnAt(float text)
    {
        if (text != _deskText)
        {
            _deskText = text;
            OnUi(ArrangeDesk);
        }
    }

    /// <summary>Gives every icon a cell: its own where that is there and free, or else the first free one.</summary>
    private void ArrangeDesk()
    {
        if (_deskSpots.Length == 0)
        {
            return;
        }

        _deskText = TextScale;
        MonitorSpot[] spots = _deskSpots;
        DeskGrid[] grids = [.. spots.Select(GridOf)];
        Dictionary<long, DeskPlace> placed = [];
        SettleWidgets();
        HashSet<DeskPlace> used = Covered();
        Dictionary<string, DeskPlace> kept = Settings.DeskPlaces ?? [];
        List<DeskItem> homeless = [];
        foreach (DeskItem item in DeskItems)
        {
            int at = kept.TryGetValue(item.Path, out DeskPlace? place) ? Array.FindIndex(spots, spot => spot.Device == place.Screen) : -1;
            if (at >= 0 && place!.Column < grids[at].Columns && place.Row < grids[at].Rows && used.Add(place))
            {
                placed[item.Id] = place;
            }
            else
            {
                homeless.Add(item);
            }
        }

        bool saves = false;
        using IEnumerator<DeskPlace> free = Cells(spots, grids).Where(cell => !used.Contains(cell)).GetEnumerator();
        foreach (DeskItem item in homeless)
        {
            if (!free.MoveNext())
            {
                break;
            }

            placed[item.Id] = free.Current;
            // One that has a place on a screen that isn't there now goes back to it later.
            saves |= kept.TryAdd(item.Path, free.Current);
        }

        _placed = placed;
        if (saves)
        {
            Save();
        }

        Refresh();
    }

    private static IEnumerable<DeskPlace> Cells(MonitorSpot[] spots, DeskGrid[] grids)
    {
        for (int at = 0; at < spots.Length; at++)
        {
            for (int column = 0; column < grids[at].Columns; column++)
            {
                for (int row = 0; row < grids[at].Rows; row++)
                {
                    yield return new DeskPlace(spots[at].Device, column, row);
                }
            }
        }
    }

    /// <summary>Takes the icons' places over from Windows, each to the nearest cell that is free below it or beside it.</summary>
    private void TakePlaces(Dictionary<string, POINT> places)
    {
        MonitorSpot[] spots = _deskSpots;
        HashSet<DeskPlace> used = Covered();
        foreach (DeskItem item in DeskItems.Where(item => places.ContainsKey(item.Path)).OrderBy(item => places[item.Path].X).ThenBy(item => places[item.Path].Y))
        {
            POINT at = places[item.Path];
            MonitorSpot? spot = spots.FirstOrDefault(s => at.X >= s.Bounds.Left && at.X < s.Bounds.Right && at.Y >= s.Bounds.Top && at.Y < s.Bounds.Bottom);
            if (spot == null)
            {
                continue;
            }

            DeskGrid grid = GridOf(spot);
            // Windows gives the corner of the picture; its middle says which cell it is in.
            (int column, int row) = grid.Cell(((at.X - spot.Bounds.Left) / spot.Scale) + 24, ((at.Y - spot.Bounds.Top) / spot.Scale) + 24);
            for (int tries = grid.Columns * grid.Rows; tries > 0 && !used.Add(new DeskPlace(spot.Device, column, row)); tries--)
            {
                (column, row) = row + 1 < grid.Rows ? (column, row + 1) : ((column + 1) % grid.Columns, 0);
            }

            Settings.DeskPlaces![item.Path] = new DeskPlace(spot.Device, column, row);
        }
    }

    /// <summary>In columns from the start of the main screen: Windows' own places, folders, and then the rest.</summary>
    public void SortDesk(bool byKind)
    {
        IEnumerable<DeskItem> sorted = DeskItems.OrderBy(static item => item.Kind switch { DeskKind.Place => 0, DeskKind.Bin => 1, DeskKind.Folder => 2, _ => 3 });
        if (byKind)
        {
            sorted = ((IOrderedEnumerable<DeskItem>)sorted).ThenBy(static item => Path.GetExtension(item.Path), StringComparer.OrdinalIgnoreCase);
        }

        Settings.DeskPlaces = [];
        DeskItems = [.. ((IOrderedEnumerable<DeskItem>)sorted).ThenBy(static item => item.Name, StringComparer.CurrentCultureIgnoreCase)];
        ArrangeDesk();
        Save();
    }

    public void SetDeskIcons(int size, bool shows)
    {
        (Settings.DeskIconSize, Settings.ShowDeskIcons) = (size, shows);
        Save();
        ArrangeDesk();
    }

    // ---- What is done with it --------------------------------------------------------------------------------------

    public IEnumerable<DeskItem> Picked => DeskItems.Where(item => DeskPicked.Contains(item.Id));

    public void OpenDesk(DeskItem item, string? verb = null)
    {
        if (!IsDry)
        {
            AppIndex.Open(Desk.Opens(item), verb, null);
        }
    }

    public void OpenPicked()
    {
        foreach (DeskItem item in Picked.ToArray())
        {
            OpenDesk(item);
        }
    }

    public void ShowInFolder(DeskItem item)
    {
        if (!IsDry)
        {
            AppIndex.Open("explorer.exe", null, $"/select,\"{item.Path}\"");
        }
    }

    public void ShowProperties(DeskItem item)
    {
        if (!IsDry)
        {
            Explorer.ShowProperties(item.IsReal ? item.Path : Desk.Opens(item));
        }
    }

    /// <summary>To the Recycle Bin.</summary>
    public void RecyclePicked()
    {
        string[] paths = [.. Picked.Where(static item => item.IsReal).Select(static item => item.Path)];
        if (paths.Length > 0 && !IsDry)
        {
            Explorer.Recycle(paths);
        }
    }

    public void EmptyBin()
    {
        if (!IsDry)
        {
            Explorer.EmptyBin();
        }
    }

    public void HoldPicked(nint window, bool cuts)
    {
        string[] paths = [.. Picked.Where(static item => item.IsReal).Select(static item => item.Path)];
        if (paths.Length > 0 && !IsDry && !Explorer.Hold(window, paths, cuts))
        {
            Notify("Couldn't copy that", "Another app is using the clipboard. Try again.", false);
        }
    }

    public void PasteOnDesk(nint window)
    {
        if (IsDry || _ui?.ClipboardFiles() is not { Count: > 0 } files)
        {
            return;
        }

        bool cuts = Explorer.IsCut(window);
        Explorer.Bring([.. files], Desk.Own, cuts);
        if (cuts)
        {
            // Cut files can be pasted once.
            Explorer.EmptyHeld(window);
        }
    }

    public bool CanPaste => _ui?.ClipboardFiles().Count > 0;

    /// <summary>Files dropped from another program. They move within a drive and are copied from another, as in Explorer.</summary>
    public void DropOnDesk(IReadOnlyList<string> files, MonitorSpot spot, int column, int row, DeskItem? onto)
    {
        string folder = onto?.Kind == DeskKind.Folder ? onto.Path : Desk.Own;
        if (IsDry || files.Count == 0)
        {
            return;
        }

        if (onto?.Kind == DeskKind.Bin)
        {
            Explorer.Recycle(files);
            return;
        }

        if (folder == Desk.Own && Settings.DeskPlaces is { } places)
        {
            places[Path.Combine(folder, Path.GetFileName(files[0]))] = new DeskPlace(spot.Device, column, row);
            Save();
        }

        bool moves = string.Equals(Path.GetPathRoot(files[0]), Path.GetPathRoot(folder), StringComparison.OrdinalIgnoreCase);
        Explorer.Bring(files, folder, moves);
    }

    // The folder that was just made, which is given its name as soon as it is there.
    private (string Path, DeskApp Desk, long Until)? _unnamed;

    public void NewFolder(DeskApp desk, int column, int row)
    {
        string path = Path.Combine(Desk.Own, "New folder");
        for (int i = 2; Directory.Exists(path) || File.Exists(path); i++)
        {
            path = Path.Combine(Desk.Own, $"New folder ({i})");
        }

        _unnamed = (path, desk, Environment.TickCount64 + 4000);
        if (IsDry)
        {
            DeskItems = [.. DeskItems, new DeskItem { Id = IdOf("desk:" + path), Path = path, Name = Path.GetFileName(path), Kind = DeskKind.Folder }];
            ArrangeDesk();
            NameNewFolder();
            return;
        }

        try
        {
            if (Settings.DeskPlaces is { } places)
            {
                places[path] = new DeskPlace(desk.Spot.Device, column, row);
                Save();
            }

            Directory.CreateDirectory(path);
            ReadDeskAgain();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Notify("Couldn't make the folder", error.Message, false);
        }
    }

    /// <summary>Asks for the new folder's name, unless something else has been turned to in the meantime.</summary>
    private void NameNewFolder()
    {
        if (_unnamed is not { } made || DeskItems.Find(item => string.Equals(item.Path, made.Path, StringComparison.OrdinalIgnoreCase)) is not { } item)
        {
            return;
        }

        _unnamed = null;
        if (Environment.TickCount64 < made.Until && _panel == null && made.Desk.Own.IsOpen && (IsDry || IsDesk(Win.GetForegroundWindow())))
        {
            Pick([item.Id]);
            made.Desk.NamePicked();
        }
    }

    /// <summary>Gives an item another name; what is wrong with the name, or null.</summary>
    public string? RenameDesk(DeskItem item, string name)
    {
        name = name.Trim().TrimEnd('.');
        if (name.Length == 0)
        {
            return "Type a name";
        }

        if (name == item.Name)
        {
            return null;
        }

        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return "A name can't have \\ / : * ? \" < > |";
        }

        string path = Path.Combine(Path.GetDirectoryName(item.Path)!, name + item.HiddenEnd);
        if (!string.Equals(path, item.Path, StringComparison.OrdinalIgnoreCase) && (File.Exists(path) || Directory.Exists(path)))
        {
            return "Something here already has that name";
        }

        if (!IsDry)
        {
            if (Settings.DeskPlaces is { } places && places.TryGetValue(item.Path, out DeskPlace? place))
            {
                places[path] = place;
                Save();
            }

            Explorer.Name(item.Path, path);
        }

        return null;
    }

    public void Pick(IEnumerable<long> ids)
    {
        long[] picked = [.. ids];
        DeskPicked.Clear();
        DeskPicked.UnionWith(picked);
        Refresh();
    }

    /// <summary>Where an icon stands, in the screens' pixels.</summary>
    public (int X, int Y)? CornerOf(DeskItem item)
    {
        if (PlaceOf(item) is not { } place || Array.Find(_deskSpots, spot => spot.Device == place.Screen) is not { } spot)
        {
            return null;
        }

        (float x, float y) = GridOf(spot).At(place.Column, place.Row);
        return (spot.Bounds.Left + (int)(x * spot.Scale), spot.Bounds.Top + (int)(y * spot.Scale));
    }

    /// <summary>The folder or the bin the icons are held over.</summary>
    public DeskItem? DeskOver { get; private set; }

    /// <summary>Holds the selected icons away from their places by some pixels, the pointer being at a point of the
    /// screens.</summary>
    public void DragDesk((int X, int Y) by, int x, int y)
    {
        DeskDrag = by;
        DeskOver = CellAt(x, y) is { } at && Standing(at.Spot, at.Column, at.Row) is { Kind: DeskKind.Folder or DeskKind.Bin } over ? over : null;
        Refresh();
    }

    // Null over another program's window: the desktop there is covered.
    private (MonitorSpot Spot, DeskGrid Grid, int Column, int Row)? CellAt(int x, int y)
    {
        if (!IsDry && !IsDesk(Win.WindowFromPoint(new POINT { X = x, Y = y })))
        {
            return null;
        }

        MonitorSpot? spot = _deskSpots.FirstOrDefault(s => x >= s.Bounds.Left && x < s.Bounds.Right && y >= s.Bounds.Top && y < s.Bounds.Bottom);
        if (spot == null)
        {
            return null;
        }

        DeskGrid grid = GridOf(spot);
        (int column, int row) = grid.Cell((x - spot.Bounds.Left) / spot.Scale, (y - spot.Bounds.Top) / spot.Scale);
        return (spot, grid, column, row);
    }

    private DeskItem? Standing(MonitorSpot spot, int column, int row) =>
        DeskOf(spot).Where(at => at.Column == column && at.Row == row && !DeskPicked.Contains(at.Item.Id)).Select(static at => at.Item).FirstOrDefault();

    /// <summary>Lets go of the selected icons: into a folder, into the bin, or in another place.</summary>
    /// <param name="held">The one the pointer took; null when the drag was given up.</param>
    public void DropDesk(DeskItem? held, int x, int y)
    {
        (DeskDrag, DeskOver) = (null, null);
        Refresh();
        if (held == null || CellAt(x, y) is not { } cell)
        {
            return;
        }

        (MonitorSpot spot, DeskGrid grid, int column, int row) = cell;
        DeskItem? onto = Standing(spot, column, row);
        if (onto?.Kind == DeskKind.Bin)
        {
            RecyclePicked();
        }
        else if (onto?.Kind == DeskKind.Folder)
        {
            string[] paths = [.. Picked.Where(static item => item.IsReal).Select(static item => item.Path)];
            if (paths.Length > 0 && !IsDry)
            {
                Explorer.Bring(paths, onto.Path, moves: true);
            }
        }
        else if (PlaceOf(held) is { } from)
        {
            MovePicked(spot, grid, column - from.Column, row - from.Row, held, column, row);
        }
    }

    // They keep their places among each other, and one that would land on another icon goes to the next free cell.
    private void MovePicked(MonitorSpot spot, DeskGrid grid, int byColumns, int byRows, DeskItem held, int column, int row)
    {
        Dictionary<string, DeskPlace> places = Settings.DeskPlaces ??= [];
        HashSet<DeskPlace> used = [.. Covered(), .. DeskItems.Where(item => !DeskPicked.Contains(item.Id)).Select(PlaceOf).OfType<DeskPlace>()];
        foreach (DeskItem item in Picked.OrderBy(item => item == held ? 0 : 1))
        {
            DeskPlace from = PlaceOf(item) ?? new DeskPlace(spot.Device, column - byColumns, row - byRows);
            int toColumn = Math.Clamp(from.Column + byColumns, 0, grid.Columns - 1), toRow = Math.Clamp(from.Row + byRows, 0, grid.Rows - 1);
            for (int tries = grid.Columns * grid.Rows; tries > 0 && !used.Add(new DeskPlace(spot.Device, toColumn, toRow)); tries--)
            {
                (toColumn, toRow) = toRow + 1 < grid.Rows ? (toColumn, toRow + 1) : ((toColumn + 1) % grid.Columns, 0);
            }

            places[item.Path] = new DeskPlace(spot.Device, toColumn, toRow);
        }

        Save();
        ArrangeDesk();
    }

    // ---- Wallpaper -------------------------------------------------------------------------------------------------

    /// <summary>What this theme has behind the icons.</summary>
    public Wallpaper Wallpaper
    {
        get
        {
            if (!Settings.Wallpapers.TryGetValue(Skin.Id, out Wallpaper? own))
            {
                Settings.Wallpapers[Skin.Id] = own = new Wallpaper();
            }

            return own;
        }
    }

    public int Drawing => Wallpaper.Drawing is >= 0 and int chosen && chosen < Drawings.Names.Length ? chosen : Skin.Drawing;

    public bool WallpaperInColours => Wallpaper.InColours ?? Skin.Pictures != PictureStyle.AsTheyAre;

    public ColorF Ground => Skin.Ground ?? Theme.Background;

    private static Drawings.Paints PaintsOf(Skin skin, Theme theme) =>
        new(skin.Ground ?? theme.Background, skin.GroundText ?? theme.Text, theme.Accent, skin.Pictures == PictureStyle.AsTheyAre ? 1 : 1.5f);

    /// <summary>The screens with a desktop, the main one first.</summary>
    public MonitorSpot[] DeskScreens => _deskSpots;

    public Backdrop? BackdropOf(MonitorSpot spot) => _backdrops.GetValueOrDefault(spot.Device);

    /// <summary>What is wrong with the wallpaper that was chosen, or null.</summary>
    public string? WallpaperProblem => _backdrops.Values.Select(static backdrop => backdrop.Problem).FirstOrDefault(static problem => problem != null);

    /// <summary>Changes this theme's wallpaper.</summary>
    public void SetWallpaper(Action<Wallpaper> change)
    {
        change(Wallpaper);
        Save();
        ReadBackdrops();
        Refresh();
    }

    /// <summary>Puts a picture behind the icons: on one screen, or on all of them.</summary>
    public void SetPicture(string path, MonitorSpot? only) => SetWallpaper(own =>
    {
        own.From = WallpaperFrom.Picture;
        if (only == null)
        {
            own.Picture = path;
            own.Screens.Clear();
        }
        else
        {
            own.Screens[only.Device] = path;
        }
    });

    public void NextWallpaper()
    {
        _slide++;
        ReadBackdrops();
    }

    /// <summary>Makes the wallpaper of every screen where it isn't the one that is there.</summary>
    private void ReadBackdrops()
    {
        if (_deskSpots.Length == 0)
        {
            return;
        }

        Wallpaper own = Wallpaper;
        // The picture of Windows is looked at now and then, as it may be changed there.
        _nextSlide = own.From switch
        {
            WallpaperFrom.Folder => Environment.TickCount64 + (Math.Max(1, own.Minutes) * 60_000L),
            WallpaperFrom.Windows => Environment.TickCount64 + 20_000,
            _ => long.MaxValue,
        };
        (WallpaperFrom from, string? picture, string? folder, WallpaperFit fit) = (own.From, own.Picture, own.Folder, own.Fit);
        Dictionary<string, string> screens = new(own.Screens);
        (int drawing, bool inColours, int slide) = (Drawing, WallpaperInColours, _slide);
        Skin skin = Skin;
        Drawings.Paints paints = PaintsOf(skin, Theme);
        MonitorSpot[] spots = _deskSpots;
        int turn = ++_deskTurn;
        Pool("Wallpaper", () =>
        {
            List<string>? pictures = from == WallpaperFrom.Folder && folder != null ? Wallpapers.In(folder) : null;
            string? windows = from == WallpaperFrom.Windows ? Wallpapers.OfWindows() : null;
            for (int i = 0; i < spots.Length && turn == Volatile.Read(ref _deskTurn); i++)
            {
                MonitorSpot spot = spots[i];
                string? path = from switch
                {
                    WallpaperFrom.Windows => windows,
                    WallpaperFrom.Picture => screens.GetValueOrDefault(spot.Device) ?? picture,
                    WallpaperFrom.Folder => pictures is { Count: > 0 } ? pictures[(slide + i) % pictures.Count] : null,
                    _ => null,
                };
                // Until something is chosen, and where it can't be shown, the theme's drawing stays.
                string? problem = path != null ? null : from switch
                {
                    WallpaperFrom.Windows => "Windows has a plain colour now, not a picture. The theme's drawing is shown instead.",
                    WallpaperFrom.Folder when folder != null => "There are no pictures in that folder. Choose another one.",
                    _ => null,
                };
                // A picture saved again under the same name is another picture.
                long saved = path != null && File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0;
                string key = $"{skin.Stamp}|{paints}|{spot.Bounds.Width}x{spot.Bounds.Height}@{spot.Scale}|{path}|{saved}|{drawing}|{fit}|{inColours}|{problem}";
                lock (_backdropKeys)
                {
                    if (_backdropKeys.GetValueOrDefault(spot.Device) == key)
                    {
                        continue;
                    }
                }

                Backdrop Make(string? file) =>
                    Pictures.MakeBackdrop(file, drawing, fit, file == null || inColours, skin, paints, spot.Bounds.Width, spot.Bounds.Height, spot.Scale);

                Backdrop made = Make(path);
                // In a folder, one that can't be read is passed over for the next.
                for (int next = 1; made.Problem != null && pictures != null && next < Math.Min(pictures.Count, 8); next++)
                {
                    made = Make(pictures[(slide + i + next) % pictures.Count]);
                }

                if (path != null && made.Problem != null)
                {
                    made = Make(null) with { Problem = made.Problem };
                }

                made = made with { Problem = made.Problem ?? problem };
                OnUi(() =>
                {
                    if (turn != _deskTurn)
                    {
                        return;
                    }

                    lock (_backdropKeys)
                    {
                        _backdropKeys[spot.Device] = key;
                    }

                    Backdrop? old = _backdrops.GetValueOrDefault(spot.Device);
                    _backdrops[spot.Device] = made;
                    _tidied = 0;
                    Interlocked.Exchange(ref _tidyAt, Environment.TickCount64 + 3000);
                    // The settings say it themselves while they are open.
                    if (made.Problem is { } why && old?.Problem != why && _settings == null)
                    {
                        Notify("The wallpaper can't be shown", why, false);
                    }
                });
            }
        });
    }

    // Beside the reading that is made each second.
    private void TurnWallpaper()
    {
        if (Environment.TickCount64 >= Interlocked.Read(ref _nextSlide))
        {
            Interlocked.Exchange(ref _nextSlide, long.MaxValue);
            OnUi(NextWallpaper);
        }

        // Making a wallpaper takes tens of megabytes for each screen, which stay with this process until they are given back.
        // The buffers in it are only let go when they are found idle twice, so once isn't enough.
        if (Environment.TickCount64 >= Interlocked.Read(ref _tidyAt))
        {
            Interlocked.Exchange(ref _tidyAt, ++_tidied < 3 ? Environment.TickCount64 + (_tidied * 12_000) : long.MaxValue);
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
        }
    }

    /// <summary>A small picture of one of the drawings in a theme's colours; null until it is made.</summary>
    public ImageSource? ThumbOf(Skin skin, Theme theme, int drawing)
    {
        Drawings.Paints paints = PaintsOf(skin, theme);
        (string, int) key = ($"{skin.Stamp}|{paints}", drawing);
        if (_thumbs.TryGetValue(key, out ImageSource? thumb))
        {
            return thumb;
        }

        _thumbs[key] = null;
        Pool("Wallpaper", () =>
        {
            Backdrop made = Pictures.MakeBackdrop(null, drawing, WallpaperFit.Fill, true, skin, paints, 320, 180, 0.5f);
            ImageSource? small = made.Pixels == null ? null : ImageSource.FromPixels(made.Wide, made.High, made.Pixels);
            OnUi(() => _thumbs[key] = small);
        });
        return null;
    }
}
