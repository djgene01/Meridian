using Meridian.Services;

namespace Meridian.Ui;

/// <summary>What can be done with the icons that are selected, or with the desktop itself. A name is changed in the same
/// place.</summary>
public sealed partial class DeskMenuApp(Shell shell, DeskApp desk, int column, int row, bool renames) : PanelApp(shell, PanelKind.Menu)
{
    private const int NameId = 40;
    private static readonly (string Name, int Size)[] s_sizes = [("Small", 32), ("Medium", 48), ("Large", 72)];
    private readonly DeskItem[] _items = [.. shell.Picked];
    private readonly TextEditor _name = new();
    private readonly bool _canPaste = shell.CanPaste;
    private bool _renames = renames;
    private string? _wrong;

    public override PanelSide Side => PanelSide.Centre;

    // Its row of sizes doesn't wrap, so it widens with the text.
    public override float Width => 264 * Math.Max(1, Shell.TextScale);

    public override float Height => _renames ? 150 : _items.Length > 0 ? 270 : 365;

    protected override bool FitsContent => true;

    protected override string CaptionName => _items.Length switch { 0 => "Desktop", 1 => _items[0].Name, int count => $"{count} items" };

    protected override void Started(UiContext ui)
    {
        base.Started(ui);
        if (_renames)
        {
            StartNaming();
        }
    }

    protected override void Body()
    {
        Theme theme = Colors;
        if (_renames)
        {
            Naming();
            return;
        }

        using (Column(label: CaptionName).FillWidth().Pad(6))
        {
            if (_items.Length == 0)
            {
                OfDesktop(theme);
            }
            else
            {
                OfItems(theme);
            }
        }
    }

    private void OfDesktop(Theme theme)
    {
        Act(theme, 1, Marks.Folder, "New folder", FolderCommand);
        if (_canPaste)
        {
            Act(theme, 2, Marks.Paste, "Paste", PasteCommand);
        }

        Gap(theme);
        Act(theme, 3, Marks.Sort, "Sort by name", SortCommand(false));
        Act(theme, 4, Marks.Document, "Sort by kind", SortCommand(true));
        using (Column().FillWidth().Pad(new Edges(4, 6, 4, 6)))
        using (Segmented(label: "Icon size").FillWidth())
        {
            for (int i = 0; i < s_sizes.Length; i++)
            {
                Segment(s_sizes[i].Name, Shell.Settings.DeskIconSize == s_sizes[i].Size, SizeCommand(i), id: i + 1);
            }
        }

        Act(theme, 5, Marks.Desktop, Shell.Settings.ShowDeskIcons ? "Hide the icons" : "Show the icons", IconsCommand);
        Gap(theme);
        if (Shell.Wallpaper.From == WallpaperFrom.Folder)
        {
            Act(theme, 6, Marks.Next, "Next wallpaper", NextCommand);
        }

        Act(theme, 7, Marks.Picture, "Wallpaper and themes", SettingsCommand);
        Act(theme, 8, Marks.Sliders, "Display settings", DisplayCommand);
        Act(theme, 9, Marks.Run, "Run a command", RunCommandCommand);
    }

    private void OfItems(Theme theme)
    {
        DeskItem? one = _items.Length == 1 ? _items[0] : null;
        bool areReal = _items.Any(static item => item.IsReal);
        Act(theme, 1, Marks.Window, one != null ? "Open" : $"Open all {_items.Length}", OpenCommand);
        if (one is { IsReal: true })
        {
            if (one.Kind == DeskKind.Link || one.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                Act(theme, 2, Marks.Shield, "Open as administrator", ElevatedCommand);
            }

            if (one.Kind == DeskKind.Picture)
            {
                Act(theme, 3, Marks.Picture, "Set as wallpaper", WallpaperCommand);
            }

            Act(theme, 4, Marks.Folder, "Show in folder", ShowCommand);
        }

        if (one?.Kind == DeskKind.Bin)
        {
            Act(theme, 5, Marks.Bin, "Empty the Recycle Bin", EmptyCommand);
        }

        if (areReal)
        {
            Gap(theme);
            Act(theme, 6, Marks.Cut, "Cut", HoldCommand(true));
            Act(theme, 7, Marks.Copy, "Copy", HoldCommand(false));
            if (one != null)
            {
                Act(theme, 8, Marks.Rename, "Rename", RenameCommand);
            }

            Act(theme, 9, Marks.Bin, "Delete", DeleteCommand);
        }

        if (one != null)
        {
            Gap(theme);
            Act(theme, 10, Marks.Sliders, "Properties", PropertiesCommand);
        }
    }

    // ---- A new name ------------------------------------------------------------------------------------------------

    private void Naming()
    {
        using (Column(label: "Rename").FillWidth().Pad(12).Gap(10))
        {
            TextField(_name, id: NameId, label: "Name").FillWidth().OnChange(ChangedCommand).OnKey(Keys.Enter, DoneCommand).Error(_wrong).Fielded(Colors);
            if (_wrong != null)
            {
                Text(_wrong).Small().Wrap().Decorative();
            }

            using (Row().FillWidth().Gap(8).JustifyEnd())
            {
                Push("Cancel", LeaveNowCommand);
                Button("Rename", DoneCommand, ButtonKind.Primary).Pushed(Colors);
            }
        }
    }

    private void StartNaming()
    {
        _name.SetText(_items[0].Name);
        // What a file is stays as it is unless it is typed over.
        int end = _items[0].Kind == DeskKind.Folder ? -1 : _items[0].Name.LastIndexOf('.');
        if (end > 0 && _items[0].HiddenEnd.Length == 0)
        {
            _name.Select(0, end);
        }
        else
        {
            _name.SelectAll();
        }

        Focus(NameId);
    }

    [Command]
    private void Changed() => _wrong = null;

    [Command]
    private void Done()
    {
        _wrong = Shell.RenameDesk(_items[0], _name.Value);
        if (_wrong == null)
        {
            Shell.ClosePanel();
        }
    }

    [Command]
    private void Rename()
    {
        _renames = true;
        StartNaming();
    }

    // ---- The rest --------------------------------------------------------------------------------------------------

    [Command]
    private void Open()
    {
        Shell.ClosePanel();
        Shell.OpenPicked();
    }

    [Command]
    private void Elevated()
    {
        Shell.ClosePanel();
        Shell.OpenDesk(_items[0], "runas");
    }

    [Command]
    private void Wallpaper()
    {
        Shell.ClosePanel();
        Shell.SetPicture(_items[0].Path, null);
    }

    [Command]
    private void Show()
    {
        Shell.ClosePanel();
        Shell.ShowInFolder(_items[0]);
    }

    [Command]
    private void Empty()
    {
        Shell.ClosePanel();
        Shell.EmptyBin();
    }

    [Command]
    private void Hold(bool cuts)
    {
        Shell.HoldPicked(desk.Hwnd, cuts);
        Shell.ClosePanel();
    }

    [Command]
    private void Delete()
    {
        Shell.ClosePanel();
        Shell.RecyclePicked();
    }

    [Command]
    private void Properties()
    {
        Shell.ClosePanel();
        Shell.ShowProperties(_items[0]);
    }

    [Command]
    private void Folder()
    {
        Shell.ClosePanel();
        Shell.NewFolder(desk, column, row);
    }

    [Command]
    private void Paste()
    {
        Shell.PasteOnDesk(desk.Hwnd);
        Shell.ClosePanel();
    }

    [Command]
    private void Sort(bool byKind)
    {
        Shell.ClosePanel();
        Shell.SortDesk(byKind);
    }

    [Command]
    private void Size(int at) => Shell.SetDeskIcons(s_sizes[at].Size, Shell.Settings.ShowDeskIcons);

    [Command]
    private void Icons()
    {
        Shell.SetDeskIcons(Shell.Settings.DeskIconSize, !Shell.Settings.ShowDeskIcons);
        Shell.ClosePanel();
    }

    [Command]
    private void Next()
    {
        Shell.ClosePanel();
        Shell.NextWallpaper();
    }

    [Command]
    private void Settings() => Shell.OpenWallpapers();

    [Command]
    private void RunCommand() => Shell.Toggle(PanelKind.Run, Spot);

    [Command]
    private void Display() => Shell.OpenPath("ms-settings:display");
}
