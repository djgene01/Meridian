using System.Collections.Concurrent;
using System.Diagnostics;
using CushtyUI.Imaging;
using Meridian.Native;
using Meridian.Services;
using Meridian.Ui;

namespace Meridian;

/// <summary>An app on the bar: pinned, running, or both.</summary>
public sealed class DockItem
{
    public required long Id { get; init; }

    public required string Key { get; init; }

    public required string Name { get; init; }

    public AppEntry? App { get; init; }

    public ImageSource? OwnIcon { get; init; }

    public ImageSource? Icon => App?.Icon ?? OwnIcon;

    public bool IsPinned { get; init; }

    public List<TaskWindow> Windows { get; } = [];
}

public sealed record Notice(long Id, string Title, string Text, DateTime At)
{
    /// <summary>Waits a minute rather than some seconds: it was asked for.</summary>
    public bool Stays { get; init; }
}

/// <summary>What the shell knows and does. Its state belongs to the app thread; the readings come from a thread of
/// their own and are handed over by <see cref="OnUi"/>.</summary>
public sealed partial class Shell
{
    private readonly ConcurrentQueue<(Action Act, bool Desks)> _handed = new();
    private readonly BlockingCollection<Action> _work = [];
    private readonly Dictionary<string, long> _ids = [];
    private readonly Dictionary<string, ImageSource?> _windowIcons = [];
    private readonly List<string> _order = [];
    private readonly Lock _reading = new();
    private readonly Audio _audio = new();
    private readonly Vitals _vitals = new();
    private readonly Media _media = new();
    private Watch? _watch;
    private Thread? _services;
    private volatile bool _stopping;
    private int _windowsStale, _levelQueued;
    private float _wantedLevel;
    private long _nextNotice = 1;

    public static Shell? Current { get; private set; }

    /// <summary>Set for a run with no desktop, as a test's: everything is read, nothing is done to the computer.</summary>
    public static bool IsDry { get; set; }

    /// <summary>For pictures taken off screen, where there is no pointer to rest on the start button.</summary>
    public bool ForcesStartHover { get; } = IsDry && Environment.GetEnvironmentVariable("MERIDIAN_STARTHOVER") == "1";

    public Shell()
    {
        Current = this;
        Widget.Readings = () => SystemReadings;
        // Before the first window: the theme says how high the bar is.
        if (ReadsOwn)
        {
            Skins.TakeOwn(OwnThemes.Read());
        }

        Skin = Skins.Of(Settings.Theme);
    }

    /// <summary>A test of what is kept across a restart: only off screen, only when asked, and only in a folder the test
    /// named, which the person's own never is.</summary>
    // Read each time: IsDry is set after this class is first touched.
    private static bool KeepsDry => IsDry && Environment.GetEnvironmentVariable("MERIDIAN_KEEP") == "1"
        && Environment.GetEnvironmentVariable("MERIDIAN_FOLDER") is { Length: > 0 }
        && !Services.Settings.Folder.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meridian"), StringComparison.OrdinalIgnoreCase);

    public Settings Settings { get; } = IsDry && !(KeepsDry && File.Exists(Path.Combine(Services.Settings.Folder, "settings.json")))
        ? new Settings
        {
            Theme = Environment.GetEnvironmentVariable("MERIDIAN_THEME") ?? "meridian",
            StartMenu = Enum.TryParse(Environment.GetEnvironmentVariable("MERIDIAN_STARTMENU"), out Ui.StartStyle menu) ? menu : null,
            StartButton = Environment.GetEnvironmentVariable("MERIDIAN_STARTBUTTON"),
            StartLabel = Environment.GetEnvironmentVariable("MERIDIAN_STARTLABEL"),
            StartPictureStrip = Environment.GetEnvironmentVariable("MERIDIAN_STARTSTRIP") == "1",
        }
        : Settings.Load();

    public AppIndex Apps { get; } = new();

    public Finder Files { get; } = new();

    public IReadOnlyList<TaskWindow> Windows { get; private set; } = [];

    public IReadOnlyList<DockItem> Dock { get; private set; } = [];

    /// <summary>The window in front, 0 when it is one of the shell's.</summary>
    public nint Front { get; private set; }

    private readonly HashSet<nint> _wanting = [];

    /// <summary>Whether a window has flashed for attention and not been looked at since.</summary>
    public bool Wants(nint window) => _wanting.Contains(window);

    public void Flashed(nint window)
    {
        if (window != Front)
        {
            _wanting.Add(window);
        }
    }

    public IReadOnlyList<TrayIcon> TrayIcons { get; set; } = [];

    public List<Notice> Notices { get; } = [];

    public AudioState Sound { get; private set; } = AudioState.None;

    public NetworkState Network { get; private set; } = NetworkState.None;

    public BatteryState Battery { get; private set; } = BatteryState.None;

    public RadioStates Radios { get; private set; } = RadioStates.None;

    public float? Brightness { get; private set; }

    public bool IsAwake { get; private set; }

    public bool IsDarkMode { get; private set; }

    public bool StartsWithWindows { get; private set; }


    public DesktopList DesktopRow { get; private set; } = new([], 0);

    public Vitals.Sample? Load { get; private set; }

    public PlotSeries CpuPast { get; } = new(Vitals.History);

    public PlotSeries DownPast { get; } = new(Vitals.History);

    public PlotSeries UpPast { get; } = new(Vitals.History);

    public IReadOnlyList<ProcessLoad> Busiest { get; private set; } = [];

    public IReadOnlyList<DriveUse> Drives { get; private set; } = [];

    public IReadOnlyList<FoundFile> Recent { get; private set; } = [];

    /// <summary>Runs something on the app thread, then shows what changed. Safe from any thread. The desktops are large,
    /// so what they don't show, as a reading of every second, leaves them out.</summary>
    public void OnUi(Action act, bool desks = true)
    {
        _handed.Enqueue((act, desks));
        _anchor?.Post(_anchor.TakeHandedCommand);
    }

    public void TakeHanded()
    {
        bool any = false, desks = false;
        while (_handed.TryDequeue(out (Action Act, bool Desks) handed))
        {
            any = true;
            desks |= handed.Desks;
            try
            {
                handed.Act();
            }
            catch (Exception error)
            {
                Log.Write("Hand-over", error);
            }
        }

        if (any)
        {
            Refresh(desks);
        }
    }

    /// <summary>Queues work for the services' thread.</summary>
    private void Work(Action act)
    {
        if (!_work.IsAddingCompleted)
        {
            _work.Add(act);
        }
    }

    private static void Pool(string what, Action act) => ThreadPool.QueueUserWorkItem(_ =>
    {
        try
        {
            act();
        }
        catch (Exception error)
        {
            Log.Write(what, error);
        }
    });

    // Set by the installer's --quit; see Leaving.
    private EventWaitHandle? _leave;

    public void Start()
    {
        CpuPast.SetRange(0, 1);
        _leave = new EventWaitHandle(false, EventResetMode.AutoReset, Leaving.Signal(Environment.ProcessId));
        ThreadPool.RegisterWaitForSingleObject(_leave, (_, _) => OnUi(Quit), null, Timeout.Infinite, executeOnlyOnce: true);
        OpenOwn();
        if (IsSample)
        {
            IsDarkMode = true;
            TakeSample();
            ReadApps();
            return;
        }

        IsDarkMode = Machine.IsDarkMode();
        StartsWithWindows = Machine.StartsWithWindows();
        _services = new Thread(Serve) { IsBackground = true, Name = "Services" };
        _services.Start();
        if (!IsDry)
        {
            Taskbar.SetHidden(true);
            _watch = new Watch(this);
            _watch.Start();
        }

        ReadApps();
        Pool("Run history", Runs.Load);
        Pool("Files", Files.Build);
        Pool("Recent files", ReadRecent);
        if (IsDry && Environment.GetEnvironmentVariable("MERIDIAN_TEST_NOTICE") is { Length: > 0 } said)
        {
            Notify("Test notice", said);
        }
    }

    public void Stop()
    {
        if (_stopping)
        {
            return;
        }

        _stopping = true;
        _watch?.Stop();
        _deskWatch?.Dispose();
        CloseOwn();
        CloseMusic();
        _runs?.Flush();
        Work(static () => { });
        _services?.Join(1500);
        if (!IsDry)
        {
            Taskbar.SetHidden(false);
        }
    }

    // ---- Readings -------------------------------------------------------------------------------------------------

    private void Serve()
    {
        Ole.EnterMta();
        var clock = Stopwatch.StartNew();
        double sound = 0, load = 0, network = 0, battery = 0, media = 0.5, windows = 0;
        while (!_stopping)
        {
            bool near = OpenKind == PanelKind.Quick;
            Every(ref sound, near ? 0.25 : 1, "Sound", () =>
            {
                AudioState last = Sound;
                AudioState read = _audio.Read(near, last);
                if (read != last)
                {
                    OnUi(() => Sound = read, desks: false);
                }
            });
            Every(ref load, 1, "Load", () =>
            {
                if (DateTime.UtcNow.Ticks >= Interlocked.Read(ref _nextRing))
                {
                    OnUi(Ring);
                }

                TurnWallpaper();

                Vitals.Sample sample = _vitals.Read();
                OnUi(() => TakeLoad(sample), desks: false);
            });
            Every(ref network, 4, "Network", () =>
            {
                NetworkState read = Machine.ReadNetwork();
                if (read != Network)
                {
                    OnUi(() => Network = read, desks: false);
                }
            });
            Every(ref battery, 10, "Battery", () =>
            {
                BatteryState read = Machine.ReadBattery();
                if (read != Battery)
                {
                    OnUi(() => Battery = read, desks: false);
                }
            });
            Every(ref media, near ? 1 : 2, "Media", () =>
            {
                if (IsMusicTest)
                {
                    return;
                }

                MediaState? read = _media.Read().GetAwaiter().GetResult();
                if (read != _theirs)
                {
                    OnUi(() => _theirs = read, desks: false);
                }
            });
            Every(ref windows, 2, "Windows", () =>
            {
                ReadWindows();
                DesktopList read = Desktops.Read();
                if (read.Current != DesktopRow.Current || !read.Names.SequenceEqual(DesktopRow.Names))
                {
                    OnUi(() => DesktopRow = read, desks: false);
                }

                if (!IsDry && !_stopping)
                {
                    // Explorer shows its bars again after a restart, or when an app of it asks for attention.
                    Taskbar.SetHidden(true);
                }
            });

            double next = Math.Min(Math.Min(sound, load), Math.Min(Math.Min(network, battery), Math.Min(media, windows)));
            int wait = Math.Clamp((int)((next - clock.Elapsed.TotalSeconds) * 1000), 1, 1000);
            while (_work.TryTake(out Action? act, wait))
            {
                try
                {
                    act();
                }
                catch (Exception error)
                {
                    Log.Write("Work", error);
                }

                wait = 0;
            }
        }

        void Every(ref double due, double seconds, string what, Action read)
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now < due)
            {
                return;
            }

            due = now + seconds;
            try
            {
                read();
            }
            catch (Exception error)
            {
                Log.Write(what, error);
            }
        }
    }

    private void TakeLoad(Vitals.Sample sample)
    {
        Load = sample;
        Push(CpuPast, sample.Cpu);
        Push(DownPast, sample.Down);
        Push(UpPast, sample.Up);
        // Both on one scale, which starts at 100 KB/s so that a quiet line looks quiet.
        float top = Math.Max(100_000, Math.Max(DownPast.High, UpPast.High) * 1.1f);
        DownPast.SetRange(0, top);
        UpPast.SetRange(0, top);
        // Not while the summary is up: it stands still, and what reads for the list would be in its figures.
        if (OpenKind == PanelKind.Load && _panel is not LoadApp { ShowsSummary: true })
        {
            Pool("Processes", ReadProcesses);
        }
    }

    private static void Push(PlotSeries series, float value)
    {
        if (series.Count == series.Capacity)
        {
            Span<float> kept = stackalloc float[series.Capacity];
            series.Values[1..].CopyTo(kept);
            kept[^1] = value;
            series.Set(kept);
        }
        else
        {
            series.Add(value);
        }
    }

    private void ReadProcesses()
    {
        if (IsSample || !_reading.TryEnter())
        {
            return;
        }

        try
        {
            List<ProcessLoad> read = _vitals.ReadProcesses(6);
            List<DriveUse> drives = Vitals.ReadDrives();
            OnUi(() => (Busiest, Drives) = (read, drives), desks: false);
        }
        finally
        {
            _reading.Exit();
        }
    }

    private void ReadRecent()
    {
        if (IsSample)
        {
            return;
        }

        List<FoundFile> recent = Finder.ReadRecent(8);
        OnUi(() => Recent = recent, desks: false);
    }

    /// <summary>A window came, went or changed. From any thread, as often as it happens.</summary>
    public void WindowsChanged(bool front)
    {
        if (Interlocked.Exchange(ref _windowsStale, 1) == 0)
        {
            Task.Delay(front ? 15 : 90).ContinueWith(_ => Work(() =>
            {
                Volatile.Write(ref _windowsStale, 0);
                ReadWindows();
            }), TaskScheduler.Default);
        }
    }

    private void ReadWindows()
    {
        List<TaskWindow> read = WindowList.Read();
        nint front = Win.GetForegroundWindow();
        if (!read.Exists(w => w.Handle == front))
        {
            front = 0;
        }

        nint full = IsDry ? 0 : WindowList.FullScreenMonitor();
        bool same = read.SequenceEqual(Windows);
        foreach (TaskWindow window in read)
        {
            if (AppOf(window) == null && !_windowIcons.ContainsKey(window.Key))
            {
                _windowIcons[window.Key] = WindowList.IconOf(window.Handle)
                    ?? (window.Path != null ? AppIndex.ReadIcon(window.Path) : null);
                same = false;
            }
        }

        if (same && front == Front && full == _fullScreen)
        {
            return;
        }

        var icons = new Dictionary<string, ImageSource?>(_windowIcons);
        OnUi(() =>
        {
            Windows = read;
            Front = front;
            _wanting.Remove(front);
            _fullScreen = full;
            _icons = icons;
            BuildDock();
            StepAside();
        });
    }

    private Dictionary<string, ImageSource?> _icons = [];
    private nint _fullScreen;

    private AppEntry? AppOf(TaskWindow window) => Apps.ById(window.AppId) ?? Apps.ByTarget(window.Path);

    public void ReadApps() => Pool("Apps", () =>
    {
        List<AppEntry> read = AppIndex.Read();
        OnUi(() =>
        {
            if (IsSample)
            {
                TakeSampleApps(read);
            }
            else
            {
                Apps.Set(read);
            }

            if (Settings.Pins == null)
            {
                Settings.Pins = FirstPins();
                Save();
            }

            BuildDock();
            HashSet<string> first = [.. Settings.Pins, .. Dock.Select(item => item.App?.Id ?? "")];
            List<AppEntry> waiting = [.. Apps.Apps.Where(a => a.Icon == null).OrderBy(a => !first.Contains(a.Id))];
            Pool("Icons", () => ReadIcons(waiting));
        });
    });

    private void ReadIcons(List<AppEntry> apps)
    {
        var shown = Stopwatch.StartNew();
        foreach (AppEntry app in apps)
        {
            if (_stopping)
            {
                return;
            }

            try
            {
                app.Icon ??= AppIndex.ReadIcon(app);
            }
            catch (Exception error)
            {
                Log.Write("Icon", error);
            }

            if (shown.ElapsedMilliseconds > 150)
            {
                OnUi(static () => { });
                shown.Restart();
            }
        }

        OnUi(static () => { });
    }

    /// <summary>What was pinned to the Windows taskbar, for a bar that is familiar the first time.</summary>
    private List<string> FirstPins()
    {
        var pins = new List<string>();
        string folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        if (Directory.Exists(folder))
        {
            foreach (string link in Directory.EnumerateFiles(folder, "*.lnk"))
            {
                string name = Path.GetFileNameWithoutExtension(link);
                if (Apps.Apps.FirstOrDefault(a => a.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)) is { } app)
                {
                    pins.Add(app.Id);
                }
            }
        }

        return pins;
    }

    /// <summary>Pins first, as they were put; then what else runs, in the order it was started.</summary>
    private void BuildDock()
    {
        var items = new Dictionary<string, DockItem>();
        var dock = new List<DockItem>();
        foreach (string id in Settings.Pins ?? [])
        {
            if (Apps.ById(id) is { } app && !items.ContainsKey(id))
            {
                dock.Add(items[id] = new DockItem { Id = IdOf(id), Key = id, Name = app.Name, App = app, IsPinned = true });
            }
        }

        var running = new List<DockItem>();
        foreach (TaskWindow window in Windows)
        {
            AppEntry? app = AppOf(window);
            string key = app?.Id ?? window.Key;
            if (!items.TryGetValue(key, out DockItem? item))
            {
                _icons.TryGetValue(window.Key, out ImageSource? icon);
                string name = app?.Name ?? (window.Path != null ? NameOf(window.Path) : window.Title);
                items[key] = item = new DockItem { Id = IdOf(key), Key = key, Name = name, App = app, OwnIcon = icon };
                running.Add(item);
                if (!_order.Contains(key))
                {
                    _order.Add(key);
                }
            }

            item.Windows.Add(window);
        }

        _order.RemoveAll(key => !items.ContainsKey(key));
        dock.AddRange(running.OrderBy(item => _order.IndexOf(item.Key)));
        Dock = dock;
    }

    private static string NameOf(string path)
    {
        try
        {
            string? said = FileVersionInfo.GetVersionInfo(path).FileDescription;
            return string.IsNullOrWhiteSpace(said) ? Path.GetFileNameWithoutExtension(path) : said;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return Path.GetFileNameWithoutExtension(path);
        }
    }

    private long IdOf(string key)
    {
        if (!_ids.TryGetValue(key, out long id))
        {
            _ids[key] = id = 1000 + _ids.Count;
        }

        return id;
    }

    // ---- What the person does -------------------------------------------------------------------------------------

    public void Save()
    {
        if (!IsDry || KeepsDry)
        {
            Settings.Save();
        }
    }

    /// <summary>How often each app has been opened from here, for the menus that show what is used.</summary>
    public FrequentApps Uses => field ??= new FrequentApps(Settings.Folder, keeps: !IsDry || KeepsDry);

    public void Launch(AppEntry app, bool elevated = false)
    {
        Uses.Count(app.Id);

        // Asked for while the panel still has the keyboard, so what opens may take it.
        if (!IsDry)
        {
            AppIndex.Launch(app.Id, elevated);
        }
        else
        {
            NoteDry($"app {app.Id}{(elevated ? " as administrator" : "")}");
        }

        ClosePanel();
    }

    public void OpenPath(string path, string? arguments = null)
    {
        if (!IsDry)
        {
            AppIndex.Open(path, null, arguments);
        }
        else
        {
            NoteDry($"path {path} {arguments}");
        }

        ClosePanel();
    }

    /// <summary>What would have been started, for a test that chose its folder to read.</summary>
    private static void NoteDry(string what, string file = "would-start.txt")
    {
        if (Environment.GetEnvironmentVariable("MERIDIAN_FOLDER") is { Length: > 0 })
        {
            Directory.CreateDirectory(Services.Settings.Folder);
            File.AppendAllText(Path.Combine(Services.Settings.Folder, file), what + Environment.NewLine);
        }
    }

    public void Press(DockItem item)
    {
        ClosePanel();
        if (item.Windows.Count == 0)
        {
            if (item.App != null)
            {
                Launch(item.App);
            }

            return;
        }

        int front = item.Windows.FindIndex(w => w.Handle == Front);
        if (front < 0)
        {
            Activate(item.Windows[0]);
        }
        else if (item.Windows.Count == 1)
        {
            Minimize(item.Windows[0]);
        }
        else
        {
            // Front to back, so the last is the one unseen the longest.
            Activate(item.Windows[^1]);
        }
    }

    public void Activate(TaskWindow window)
    {
        if (!IsDry)
        {
            WindowList.Activate(window.Handle);
        }
    }

    public void Minimize(TaskWindow window)
    {
        if (!IsDry)
        {
            WindowList.Minimize(window.Handle);
        }
    }

    public void Close(TaskWindow window)
    {
        if (!IsDry)
        {
            WindowList.Close(window.Handle);
        }
        else if (IsSample)
        {
            // A made-up window goes at once, so that what follows from its closing can be seen.
            Windows = [.. Windows.Where(w => w.Handle != window.Handle)];
            BuildDock();
            Refresh();
        }
    }

    public void Arrange(TaskWindow window, int part)
    {
        if (!IsDry)
        {
            WindowList.Arrange(window.Handle, part);
        }
    }

    public bool IsPinned(string id) => Settings.Pins?.Contains(id) == true;

    public void SetPinned(string id, bool on)
    {
        List<string> pins = Settings.Pins ??= [];
        pins.Remove(id);
        if (on)
        {
            pins.Add(id);
        }

        Save();
        BuildDock();
        Refresh();
    }

    /// <summary>Whether an app stands on the bar, rather than waiting in the drawer.</summary>
    public bool OnBar(DockItem item) => !Settings.PinsInDrawer || item.Windows.Count > 0;

    public void SetPinsInDrawer(bool on)
    {
        Settings.PinsInDrawer = on;
        if (!on && OpenKind == PanelKind.Pins)
        {
            ClosePanel();
        }

        Save();
        Refresh();
    }

    /// <summary>Puts a pin at a place among the bar's items.</summary>
    public void MovePin(long item, int slot)
    {
        if (Dock.FirstOrDefault(i => i.Id == item) is not { App: { } app } || Settings.Pins is not { } pins)
        {
            return;
        }

        // The slot counts only what can be dragged there: the pins that stand on the bar. Those in the drawer, and a
        // pin whose app is gone, keep their places.
        DockItem[] shown = [.. Dock.Where(i => i.IsPinned && OnBar(i))];
        string? before = shown.Skip(slot).FirstOrDefault(i => i.App != app)?.Key;
        string? after = shown.LastOrDefault(i => i.App != app)?.Key;
        pins.Remove(app.Id);
        // Past the last one seen, it follows that one, not the hidden ones at the end.
        int at = before != null ? pins.IndexOf(before) : after != null ? pins.IndexOf(after) + 1 : pins.Count;
        pins.Insert(at, app.Id);
        Save();
        BuildDock();
        Refresh();
    }

    public void SetLevel(float level)
    {
        Sound = Sound with { Level = level, Muted = false };
        if (IsDry)
        {
            return;
        }

        Volatile.Write(ref _wantedLevel, level);
        if (Interlocked.Exchange(ref _levelQueued, 1) == 0)
        {
            Work(() =>
            {
                Volatile.Write(ref _levelQueued, 0);
                _audio.SetLevel(Volatile.Read(ref _wantedLevel));
                _audio.SetMuted(false);
            });
        }
    }

    public void SetMuted(bool muted)
    {
        Sound = Sound with { Muted = muted };
        Do(() => _audio.SetMuted(muted));
    }

    public void SetMicrophoneMuted(bool muted)
    {
        Sound = Sound with { MicrophoneMuted = muted };
        Do(() => _audio.SetMicrophoneMuted(muted));
    }

    public void SetDevice(string id) => Do(() => _audio.SetDevice(id));

    public void SetSession(uint process, float level) => Do(() => _audio.SetSession(process, level));

    public void SetAwake(bool on)
    {
        IsAwake = on;
        Do(() => Machine.KeepAwake(on));
    }

    public void SetDarkMode(bool dark)
    {
        IsDarkMode = dark;
        Do(() => Machine.SetDarkMode(dark));
    }

    public void SetStartsWithWindows(bool on)
    {
        StartsWithWindows = on;
        Do(() => Machine.SetStartsWithWindows(on));
    }

    public void SetBrightness(float level)
    {
        Brightness = level;
        Do(() => Machine.SetBrightness(level));
    }

    public void SetRadio(Windows.Devices.Radios.RadioKind kind, bool on)
    {
        bool wifi = kind == global::Windows.Devices.Radios.RadioKind.WiFi;
        Radios = wifi ? Radios with { Wifi = on } : Radios with { Bluetooth = on };
        if (IsDry)
        {
            return;
        }

        Task.Run(async () =>
        {
            bool done = await Machine.SetRadio(kind, on);
            RadioStates read = await Machine.ReadRadios();
            OnUi(() => Radios = read, desks: false);
            if (!done)
            {
                Notify(wifi ? "Wi-Fi didn't change" : "Bluetooth didn't change", "Windows refused. Check that apps may control radios, in Settings under Privacy.");
            }
        });
    }


    public void GoToDesktop(int desktop)
    {
        int from = DesktopRow.Current;
        DesktopRow = DesktopRow with { Current = desktop };
        if (!IsDry)
        {
            _ = Desktops.Go(from, desktop);
        }
    }

    public void ShowDesktop()
    {
        ClosePanel(givesBack: false);
        if (IsDry)
        {
            return;
        }

        if (_desks.Count > 0)
        {
            PutAway();
        }
        else
        {
            Desktops.ShowDesktop();
        }
    }

    public void CloseDesktop()
    {
        if (!IsDry && DesktopRow.Names.Count > 1)
        {
            Desktops.CloseCurrent();
        }
    }

    public void AddDesktop()
    {
        if (!IsDry)
        {
            Desktops.Add();
        }
    }

    public void Click(TrayIcon icon, bool right, bool twice)
    {
        if (!IsDry)
        {
            Tray.Click(icon, right, twice);
        }
    }

    public void Lock() => Do(Machine.Lock);

    public void Sleep() => Do(Machine.Sleep);

    public void SignOut() => Do(Machine.SignOut);

    public void Restart() => Do(Machine.Restart);

    public void ShutDown() => Do(Machine.ShutDown);

    private void Do(Action act)
    {
        if (!IsDry)
        {
            Work(act);
        }
    }

    // ---- Timers ---------------------------------------------------------------------------------------------------

    /// <summary>The timers that run, the next to end first. On the window thread.</summary>
    public List<Countdown> Countdowns { get; } = [];

    private long _nextCountdown = 1, _nextRing = long.MaxValue;

    public void StartTimer(TimeSpan length, string name)
    {
        Countdowns.Add(new Countdown(_nextCountdown++, name, length, DateTime.UtcNow + length));
        Countdowns.Sort((a, b) => a.EndsUtc.CompareTo(b.EndsUtc));
        TimersChanged();
    }

    public void StopTimer(long id)
    {
        Countdowns.RemoveAll(timer => timer.Id == id);
        TimersChanged();
    }

    private void TimersChanged()
    {
        Interlocked.Exchange(ref _nextRing, Countdowns.Count > 0 ? Countdowns[0].EndsUtc.Ticks : long.MaxValue);
        Refresh();
    }

    private void Ring()
    {
        DateTime now = DateTime.UtcNow;
        while (Countdowns.Count > 0 && Countdowns[0].EndsUtc <= now)
        {
            Countdown timer = Countdowns[0];
            Countdowns.RemoveAt(0);
            Notify(timer.Name.Length > 0 ? timer.Name : "Time is up", $"Your timer of {Countdown.Say(timer.Length)} has ended.", stays: true);
            Do(Machine.PlayAlarm);
        }

        TimersChanged();
    }

    /// <summary>Tells the person something the shell did or couldn't do. Safe from any thread.</summary>
    public void Notify(string title, string text, bool stays = false) => OnUi(() =>
    {
        var notice = new Notice(_nextNotice++, title, text, DateTime.Now) { Stays = stays };
        Notices.Insert(0, notice);
        if (Notices.Count > 20)
        {
            Notices.RemoveAt(20);
        }

        ShowNotice(notice);
    });

    /// <summary>Reads what the quick settings show and is too slow, or too rarely changed, to keep reading.</summary>
    private void ReadQuick()
    {
        if (IsSample)
        {
            return;
        }

        IsDarkMode = Machine.IsDarkMode();
        Pool("Brightness", () =>
        {
            float? read = Machine.ReadBrightness();
            OnUi(() => Brightness = read, desks: false);
        });
        Task.Run(async () =>
        {
            RadioStates read = await Machine.ReadRadios();
            OnUi(() => Radios = read, desks: false);
        });
    }
}
