using CushtyUI.Imaging;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>One thing the launcher can open or do.</summary>
public sealed record Hit(int Id, string Name, string Detail, AppEntry? App, VectorPath? Mark, Action Open, string? Path = null);

/// <summary>Everything by name: apps, files, settings, commands and sums, from one field that keeps the keys.</summary>
public sealed partial class LauncherApp(Shell shell) : PanelApp(shell, PanelKind.Launcher)
{
    private const int FieldId = 1, ListId = 2;
    private const float RowHigh = 40, HeadHigh = 31;
    private readonly TextEditor _query = new();
    private readonly List<Hit> _hits = [];
    private readonly List<Hit> _commands = [];
    private readonly List<int> _letters = [];
    private int[] _heads = [];
    private List<FoundFile> _files = [];
    private int _active, _asked, _menuFor = -1, _appsSeen = -1;
    private bool _powerOpen;

    public override PanelSide Side => PanelSide.Start;


    private bool IsSearching => _query.Length > 0;

    protected override void Started(UiContext ui)
    {
        base.Started(ui);
        _query.Suggesting = true;
        AddCommands();
        Fill();
        ReadMenu();
        FocusKeys();
    }

    // ---- What is found ---------------------------------------------------------------------------------------------

    private void AddCommands()
    {
        void Add(string name, string detail, VectorPath mark, Action act) =>
            _commands.Add(new Hit(900_000 + _commands.Count, name, detail, null, mark, act));
        void Page(string name, string page) =>
            Add(name, "Windows settings", Marks.Sliders, () => Shell.OpenPath("ms-settings:" + page));

        Add("Lock", "Command", Marks.Lock, () => { Shell.ClosePanel(); Shell.Lock(); });
        Add("Sleep", "Command", Marks.Sleep, () => { Shell.ClosePanel(); Shell.Sleep(); });
        Add("Sign out", "Asks first", Marks.SignOut, () => AskToLeave(Leaving.SignOut));
        Add("Restart", "Asks first", Marks.Restart, () => AskToLeave(Leaving.Restart));
        Add("Shut down", "Asks first", Marks.Power, () => AskToLeave(Leaving.ShutDown));
        Add("Show all windows", "Command", Marks.Overview, () => Shell.Toggle(PanelKind.Overview, Spot));
        Add("Show the desktop", "Command", Marks.Desktop, Shell.ShowDesktop);
        Add("New desktop", "Command", Marks.Plus, () => { Shell.ClosePanel(); Shell.AddDesktop(); });
        if (Shell.DesktopRow.Names.Count > 1)
        {
            Add("Close this desktop", "Its windows move to the next", Marks.Close, () => { Shell.ClosePanel(); Shell.CloseDesktop(); });
        }

        Add("Timer", "Type how long: timer 10, timer 1 h 30 min bread", Marks.Timer, () => { _query.SetText("timer 10 min"); Typed(); });
        Add("Take a screenshot", "Command", Marks.Crop, () => Shell.OpenPath("ms-screenclip:"));
        Add("Recycle bin", "Opens the folder", Marks.Bin, () => Shell.OpenPath("shell:RecycleBinFolder"));
        Add(Shell.IsDarkMode ? "Light mode" : "Dark mode", "Command", Marks.Dark, () => { Shell.SetDarkMode(!Shell.IsDarkMode); Shell.ClosePanel(); });
        Add(Shell.IsAwake ? "Let the computer sleep" : "Keep awake", "Command", Marks.Awake, () => { Shell.SetAwake(!Shell.IsAwake); Shell.ClosePanel(); });
        Add("Play music", "Your Music folder", Marks.Note, () => Shell.Toggle(PanelKind.Music, Spot, Spot.Bounds.Width / Spot.Scale / 2));
        Add("Show the top apps by processor and memory", "Command", Marks.Gauge, () => Shell.ShowSummary(Spot));
        Add("Run a command", "Command", Marks.Run, () => Shell.Toggle(PanelKind.Run, Spot));
        Add("Task Manager", "Command", Marks.Gauge, () => Shell.OpenPath("taskmgr.exe"));
        Add("Meridian settings", "Command", Marks.Sliders, Shell.OpenSettings);
        bool tucked = Shell.Settings.PinsInDrawer;
        Add(tucked ? "Show pinned apps on the bar" : "Collapse pinned apps into a drawer", "Command", Marks.Drawer,
            () => { Shell.ClosePanel(); Shell.SetPinsInDrawer(!tucked); });
        if (Shell.Settings.DrawsDesktop)
        {
            Add("Wallpaper", "Choose what is behind the icons", Marks.Picture, Shell.OpenWallpapers);
            if (Shell.Wallpaper.From == WallpaperFrom.Folder)
            {
                Add("Next wallpaper", "The next picture of the folder", Marks.Picture, () => { Shell.ClosePanel(); Shell.NextWallpaper(); });
            }

            bool shown = Shell.Settings.ShowDeskIcons;
            Add(shown ? "Hide the desktop icons" : "Show the desktop icons", "Command", Marks.Desktop,
                () => { Shell.ClosePanel(); Shell.SetDeskIcons(Shell.Settings.DeskIconSize, !shown); });
        }

        Add("Quit Meridian", "Command", Marks.Close, Shell.Quit);
        foreach (Skin skin in Skins.All)
        {
            Add($"{skin.Name} theme", skin.Year > 0 ? $"{skin.About}, {skin.Year}" : skin.About, Marks.Dark, () => Shell.SetTheme(skin.Id));
        }

        Page("Display", "display");
        Page("Sound", "sound");
        Page("Bluetooth and devices", "bluetooth");
        Page("Network and internet", "network-status");
        Page("Wi-Fi settings", "network-wifi");
        Page("Personalisation", "personalization");
        Page("Installed apps", "appsfeatures");
        Page("Default apps", "defaultapps");
        Page("Windows Update", "windowsupdate");
        Page("Power and battery", "powersleep");
        Page("Storage", "storagesense");
        Page("Printers and scanners", "printers");
        Page("Mouse", "mousetouchpad");
        Page("Date and time", "dateandtime");
        Page("Privacy", "privacy");
        Page("About this computer", "about");
    }

    // A name typed and Enter pressed must not end the session: the buttons below do that.
    private void AskToLeave(Leaving way)
    {
        CloseFlies(0);
        _powerOpen = true;
        Ask(way);
        Invalidate();
    }

    private void ShowPower()
    {
        _powerOpen = true;
        Invalidate();
    }

    private Hit OfApp(AppEntry app, int id) => new(id, app.Name, "App", app, null, () => Shell.Launch(app));

    private void Fill()
    {
        _hits.Clear();
        _letters.Clear();
        _active = 0;
        _menuFor = -1;
        _appsSeen = Shell.Apps.Apps.Count;
        if (!IsSearching)
        {
            char last = '\0';
            foreach (AppEntry app in Shell.Apps.Apps)
            {
                char letter = LetterOf(app);
                if (letter != last)
                {
                    _letters.Add(_hits.Count);
                    last = letter;
                }

                _hits.Add(OfApp(app, _hits.Count + 1));
            }

            _heads = [.. _letters];
            return;
        }

        _heads = [];
        string query = _query.Value.Trim();
        if (Countdown.TryRead(query, out TimeSpan length, out string timer))
        {
            string ends = $"Ends at {DateTime.Now + length:t}";
            _hits.Add(new Hit(800_002, $"Start a timer of {Countdown.Say(length)}", timer.Length > 0 ? $"{timer}. {ends}" : ends, null, Marks.Timer, () =>
            {
                Shell.StartTimer(length, timer);
                Shell.ClosePanel();
            }));
        }

        if (Units.TryConvert(query, out string answer) || Calculator.TryWorkOut(query, out answer))
        {
            _hits.Add(new Hit(800_000, answer, "Enter copies the answer", null, Marks.Sum, () =>
            {
                SetClipboard(answer);
                Shell.ClosePanel();
            }));
        }

        var scored = new List<(int Score, Hit Hit)>();
        int id = 1;
        foreach (AppEntry app in Shell.Apps.Apps)
        {
            int score = Matching.Score(app.Name, query);
            if (score > 0)
            {
                // What is pinned is what is used.
                scored.Add((score + (Shell.IsPinned(app.Id) ? 8 : 0), OfApp(app, id)));
            }

            id++;
        }

        foreach (Hit command in _commands)
        {
            int score = Matching.Score(command.Name, query);
            if (score > 0)
            {
                scored.Add((score - 5, command));
            }
        }

        _hits.AddRange(scored.OrderByDescending(s => s.Score).ThenBy(s => s.Hit.Name.Length).Take(12).Select(s => s.Hit));
        for (int i = 0; i < _files.Count; i++)
        {
            FoundFile file = _files[i];
            _hits.Add(new Hit(
                500_000 + i, file.Name, file.Folder, null, Directory.Exists(file.Path) ? Marks.Folder : Marks.Document,
                () => Shell.OpenPath(file.Path), file.Path));
        }

        if (query.Length > 0)
        {
            _hits.Add(new Hit(800_001, $"Search the web for “{query}”", "In your browser", null, Marks.Web,
                () => Shell.OpenPath("https://www.google.com/search?q=" + Uri.EscapeDataString(query))));
        }
    }

    private static char LetterOf(AppEntry app)
    {
        char first = app.Name.Length > 0 ? char.ToUpperInvariant(app.Name[0]) : '#';
        return char.IsLetter(first) ? first : '#';
    }

    [Command]
    private void Typed()
    {
        // The files are looked for beside the app thread; the last answer stays until the new one comes.
        CloseFlies(0);
        _powerOpen = false;
        if (!IsSearching && !_finding)
        {
            FocusKeys();
        }

        int asked = ++_asked;
        string query = _query.Value.Trim();
        if (query.Length < 2)
        {
            _files = [];
        }
        else
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<FoundFile> found = Shell.Files.Find(query, 12);
                Shell.OnUi(() =>
                {
                    if (asked == _asked && Window.IsOpen)
                    {
                        int active = _active;
                        _files = found;
                        Fill();
                        _active = Math.Min(active, Math.Max(0, _hits.Count - 1));
                    }
                });
            });
        }

        Fill();
        if (_hits.Count > 0)
        {
            ScrollToRow(ListId, 0);
        }
    }

    // ---- What is shown ---------------------------------------------------------------------------------------------

    private sealed class Shown(Action shown) : ControlState
    {
        protected override void OnRendered() => shown();
    }

    private Shown? _shown;

    [Command]
    private void Nothing()
    {
    }

    protected override void Body()
    {
        Theme theme = Colors;
        if (Shell.IsDry)
        {
            // Nothing to see: it is there to be told when the menu has been painted.
            Column().Size(0, 0).Decorative().Control(_shown ??= new Shown(() => Shell.NoteMenuShown(Style)), NothingCommand).Dispose();
        }

        if (_appsSeen != Shell.Apps.Apps.Count)
        {
            Fill();
        }

        if (Style != StartStyle.Meridian)
        {
            MenuBody(theme);
            return;
        }

        using (Column().FillWidth().Grow().MinHeight(0))
        {
            using (Row().FillWidth().Height(60).PadX(20).Gap(14).ItemsCenter().BorderBottom(1, theme.Border)
                .OnKey(Keys.PageDown, StepCommand(8)).OnKey(Keys.PageUp, StepCommand(-8))
                .OnKey(Keys.Enter, OpenActiveCommand).OnKey(Keys.Enter, KeyModifiers.Ctrl, ElevateActiveCommand)
                .OnKey(Keys.P, KeyModifiers.Ctrl, PinActiveCommand)
                // Bound here too: a field keeps Escape to itself unless what it is in asks for it.
                .OnKey(Keys.Escape, LeaveNowCommand))
            {
                Icon(Marks.Search).Size(20).TextColor(theme.MutedText).Decorative();
                Skin skin = Skin;
                using (Row().Grow().MinWidth(0).Height(34).PadX(skin.IsChiselled ? 8 : 0).ItemsCenter()
                    .Fill(skin.IsChiselled ? theme.Field : ColorF.Transparent).Edge(skin, Relief.Sunken))
                {
                    // Up and Down are bound on the field itself, which would otherwise keep them for its caret.
                    TextField(_query, "Search, or try a sum, 5 km in miles, timer 10", id: FieldId, label: "Search")
                        .OnKey(Keys.Down, StepCommand(1)).OnKey(Keys.Up, StepCommand(-1))
                        .Grow().Lead().Fill(ColorF.Transparent).Border(0, ColorF.Transparent).Pad(0).FocusRing(false).OnChange(TypedCommand);
                }
            }

            using (Row().FillWidth().Grow().MinHeight(0))
            {
                List(theme);
                if (!IsSearching)
                {
                    Aside(theme);
                }
            }

            Foot(theme);
        }
    }

    private void List(Theme theme)
    {
        if (_hits.Count == 0)
        {
            using (Column().Grow().FillHeight().Pad(20).Gap(4))
            {
                Text(Shell.Apps.IsLoaded ? "Nothing has that name." : "Reading the list of apps. This takes a second or two after the start.").Small().Muted().Wrap();
            }

            return;
        }

        using (Container list = Column(id: ListId, role: Role.List, label: IsSearching ? "Found" : "All apps")
            .Grow().MinWidth(0).FillHeight().Pad(8).Bars(Colors).Virtualize(_hits.Count, RowHigh)
            .VirtualHeaders(_heads, _heads.Length, HeadHigh))
        {
            foreach (int row in list.RowsOnScreen)
            {
                HitRow(theme, row);
            }
        }
    }

    private void HitRow(Theme theme, int row)
    {
        Hit hit = _hits[row];
        bool lit = row == _active;
        Inks inks = Skin.RowInksOr(theme, lit);
        using (Column(id: hit.Id).FillWidth())
        {
            if (Array.BinarySearch(_heads, row) >= 0)
            {
                Text($"{LetterOf(hit.App!)}").Font(Skin.Figures).Small().Muted().Height(HeadHigh).PadX(12).PadTop(Context.TextScale > 1.25f ? 4 : 8);
            }

            using (Row(label: hit.Name).FillWidth().Height(RowHigh).PadX(12).Gap(12).ItemsCenter().ListRow(theme, lit)
                .OnClick(OpenRowCommand(row)).OnContextMenu(MenuCommand(row)).KeepsFocus().Role(Role.Option, lit))
            {
                if (hit.Mark is { } mark)
                {
                    using (Column().Size(24).Center().Decorative())
                    {
                        Icon(mark).Size(20).TextColor(inks.Muted);
                    }
                }
                else
                {
                    AppIcon(hit.App?.Icon, 24, lit);
                }

                if (hit.Id == 800_000)
                {
                    Text(hit.Name).Font(Skin.Figures).Heading().TextColor(inks.Text).Grow().MinWidth(0).Ellipsis();
                }
                else
                {
                    Text(hit.Name).TextColor(inks.Text).Grow().MinWidth(0).Ellipsis();
                }

                // A narrow list has no room for what kind of thing it is; the mark says enough.
                if (IsSearching && Style == StartStyle.Meridian)
                {
                    Text(hit.Detail).Caption().TextColor(inks.Muted).MaxWidth(300).Ellipsis(EllipsisAt.Start);
                }
            }

            if (_menuFor == row)
            {
                using (ContextMenu().OnDismiss(DropMenuCommand))
                {
                    MenuItem("Open", OpenRowCommand(row));
                    if (hit.App is { } app)
                    {
                        MenuItem("Open as administrator", ElevateCommand(row), new KeyChord(Keys.Enter, KeyModifiers.Ctrl));
                        MenuItem(Shell.IsPinned(app.Id) ? "Unpin from the bar" : "Pin to the bar", PinCommand(row), new KeyChord(Keys.P, KeyModifiers.Ctrl));
                    }
                    else if (hit.Path != null)
                    {
                        MenuItem("Show in its folder", RevealCommand(row));
                    }
                }
            }
        }
    }

    private void Aside(Theme theme)
    {
        using (Column(label: "Recent files").Width(264).KeepSize().FillHeight().ScrollY().PadX(8).PadY(12).Gap(2).Border(new Edges(1, 0, 0, 0), theme.Border))
        {
            Text("Recent files").Small().Muted().PadX(12).PadBottom(6);
            if (Shell.Recent.Count == 0)
            {
                Text("Files you open will be listed here.").Small().Muted().PadX(12).Wrap();
            }

            for (int i = 0; i < Shell.Recent.Count; i++)
            {
                FoundFile file = Shell.Recent[i];
                using (Column(id: i + 1, label: file.Name).FillWidth().Height(48).PadX(12).JustifyCenter().Key(theme).KeepSize().OnClick(OpenRecentCommand(i)).Role(Role.Button).RingsFocus())
                {
                    Text(file.Name).Small().Ellipsis();
                    Text(file.Folder).Caption().Muted().Ellipsis(EllipsisAt.Start);
                }
            }
        }
    }

    private void Foot(Theme theme)
    {
        using (Column().FillWidth().PadX(12).PadY(8).Gap(8).BorderTop(1, theme.Border))
        {
            using (Row().FillWidth().Gap(4).ItemsCenter())
            {
                Text("Enter opens, Ctrl+Enter opens as administrator, Ctrl+P pins").Caption().Muted().PadX(8).Ellipsis().Grow().MinWidth(0);
                MarkButton(Marks.Sliders, "Meridian settings", SettingsCommand);
                MarkButton(Marks.Lock, "Lock", LockCommand);
                MarkButton(Marks.Power, "Power", PowerCommand).Expanded(_powerOpen);
            }

            if (_powerOpen)
            {
                // In line with the words over it.
                using (Column().FillWidth().PadX(8).PadBottom(4))
                {
                    PowerRow();
                }
            }
        }
    }

    // ---- What is done ----------------------------------------------------------------------------------------------

    [Command]
    private void Step(int by)
    {
        if (_hits.Count > 0)
        {
            _active = Math.Clamp(_active + by, 0, _hits.Count - 1);
            ScrollToRow(ListId, _active);
        }
    }

    [Command]
    private void OpenActive() => OpenRow(_active);

    [Command]
    private void ElevateActive() => Elevate(_active);

    [Command]
    private void PinActive() => Pin(_active);

    [Command]
    private void OpenRow(int row)
    {
        _menuFor = -1;
        if (row >= 0 && row < _hits.Count)
        {
            _hits[row].Open();
        }
    }

    [Command]
    private void Elevate(int row)
    {
        _menuFor = -1;
        if (row < _hits.Count && _hits[row].App is { } app)
        {
            Shell.Launch(app, true);
        }
    }

    [Command]
    private void Pin(int row)
    {
        _menuFor = -1;
        if (row < _hits.Count && _hits[row].App is { } app)
        {
            Shell.SetPinned(app.Id, !Shell.IsPinned(app.Id));
        }
    }

    [Command]
    private void Reveal(int row)
    {
        _menuFor = -1;
        if (row < _hits.Count && _hits[row].Path is { } path)
        {
            Shell.OpenPath("explorer.exe", $"/select,\"{path}\"");
        }
    }

    [Command]
    private void Menu(int row) => (_menuFor, _active) = (row, row);

    [Command]
    private void DropMenu() => _menuFor = -1;

    [Command]
    private void OpenRecent(int at)
    {
        if (at < Shell.Recent.Count)
        {
            Shell.OpenPath(Shell.Recent[at].Path);
        }
    }

    [Command]
    private void Settings() => Shell.OpenSettings();

    [Command]
    private void Lock()
    {
        Shell.ClosePanel();
        Shell.Lock();
    }

    [Command]
    private void Power()
    {
        _powerOpen = !_powerOpen;
        Stay();
    }
}
