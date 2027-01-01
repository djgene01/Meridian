using CushtyUI.Imaging;
using Meridian.Services;

namespace Meridian;

/// <summary>A made-up computer for pictures: nothing in them comes from the one they are taken on, except the icons of
/// the apps that come with Windows. Only for a run off screen: <c>MERIDIAN_SAMPLE=1</c> with <c>--headless</c>.</summary>
public sealed partial class Shell
{
    private const long Gigabyte = 1L << 30;

    private static readonly string[] s_sampleApps =
    [
        "File Explorer", "Microsoft Edge", "Terminal", "Paint", "Settings", "Snipping Tool", "Camera", "Character Map",
        "Control Panel", "Microsoft Store", "Task Manager", "Notepad", "Calculator", "Photos", "Clock",
    ];

    public static bool IsSample => IsDry && Environment.GetEnvironmentVariable("MERIDIAN_SAMPLE") is "1";

    /// <summary><c>MERIDIAN_SAMPLE_CAST</c>: a folder of pictures named <c>01 Notes.png</c>, each an invented app and
    /// its icon, for pictures that show no one's product. Without it the sample is as it always was.</summary>
    private static string? Cast => IsSample && Environment.GetEnvironmentVariable("MERIDIAN_SAMPLE_CAST") is { Length: > 0 } folder ? folder : null;

    private static string Invented(string name) => Cast == null ? name : name switch
    {
        "Microsoft Edge" => "Atlas",
        "Paint" => "Sketchpad",
        "File Explorer" => "Files",
        "Settings" => "Preferences",
        "Notepad" => "Notes",
        "Microsoft Store" => "Library",
        "Character Map" => "Glyphs",
        "Snipping Tool" => "Clipper",
        "Control Panel" => "Calendar",
        "Antimalware Service" => "Guard service",
        "Desktop Window Manager" => "Compositor",
        "Service Host" => "Background services",
        _ => name,
    };

    private void TakeSample()
    {
        DateTime now = DateTime.Now;
        Network = new NetworkState(true, true, "Studio", 4);
        Battery = new BatteryState(true, 0.82f, false, 312);
        Radios = new RadioStates(true, true);
        Brightness = 0.7f;
        Sound = new AudioState(
            true, 0.46f, false, "a", true, false, [new AudioDevice("a", "Speakers"), new AudioDevice("b", "Headphones")], []);
        DesktopRow = new DesktopList(["Desk", "Research", "Music"], 0);
        // MERIDIAN_SAMPLE_QUIET=1 for a picture of the bar with nothing playing.
        _theirs = Environment.GetEnvironmentVariable("MERIDIAN_SAMPLE_QUIET") is "1"
            ? null
            : new MediaState("Slow Orbit", "The Longitudes", true, true, true, null);
        TakeSampleMusic();
        TakeSampleRuns(now);
        Recent =
        [
            new FoundFile("Route plan.pdf", @"C:\Atlas\Expedition", "", now.AddMinutes(-12)),
            new FoundFile("Coastline.png", @"C:\Atlas\Maps", "", now.AddMinutes(-47)),
            new FoundFile("Budget.xlsx", @"C:\Atlas", "", now.AddHours(-3)),
            new FoundFile("Field notes.docx", @"C:\Atlas\Expedition", "", now.AddHours(-26)),
        ];
        Busiest =
        [
            new ProcessLoad("Microsoft Edge", 0.093f, 1_240 * 1_048_576L), new ProcessLoad("Terminal", 0.041f, 212 * 1_048_576L),
            new ProcessLoad("Paint", 0.022f, 164 * 1_048_576L), new ProcessLoad("Meridian", 0.004f, 251 * 1_048_576L),
            new ProcessLoad("File Explorer", 0.003f, 190 * 1_048_576L), new ProcessLoad("Settings", 0.001f, 88 * 1_048_576L),
        ];
        Busiest = [.. Busiest.Select(static load => load with { Name = Invented(load.Name) })];
        Drives = [new DriveUse("C:", 412 * Gigabyte, 953 * Gigabyte), new DriveUse("D:", 1_180 * Gigabyte, 1_863 * Gigabyte)];
        for (int i = 0; i < Vitals.History; i++)
        {
            double wave = Math.Sin(i * 0.31) + (0.6 * Math.Sin(i * 0.83)) + (0.3 * Math.Sin(i * 2.1));
            TakeLoad(new Vitals.Sample(
                (float)(0.24 + (0.08 * wave)), 13 * Gigabyte, 32 * Gigabyte,
                (float)(900_000 + (420_000 * wave)), (float)(160_000 + (60_000 * Math.Sin(i * 0.5)))));
        }
    }

    private void TakeSampleRuns(DateTime now)
    {
        string[] commands =
        [
            "notepad", "cmd", @"%APPDATA%", @"\\atlas-server\maps\coastlines", "services.msc", "appwiz.cpl", "ms-settings:display",
            "shell:startup", "https://example.org/charts", "mspaint", "calc", "regedit", "taskschd.msc", "devmgmt.msc",
            @"""C:\Atlas\Tools\plot route.exe"" --scale 4", "ping atlas-server", "powershell -NoProfile", "explorer .", "winword",
            "chrome", "ncpa.cpl", "diskmgmt.msc", "msinfo32", "winver", "dxdiag", "cleanmgr", "snippingtool", "charmap",
            "control", "eventvwr.msc", "perfmon", "resmon", "optionalfeatures", "sysdm.cpl", "mstsc /v:atlas-server",
            "wt -d .", "Documents", "mmsys.cpl",
            @"robocopy ""C:\Atlas\Expedition\Survey photographs and field recordings"" ""\\atlas-server\archive\2026\expedition\survey"" /MIR /R:2 /W:5 /LOG:C:\Atlas\copy.log",
            "surveytool",
        ];
        if (Cast != null)
        {
            commands =
            [
                "ping atlas-server", @"\\atlas-server\maps\coastlines", "https://example.org/charts", @"""C:\Atlas\Tools\plot route.exe"" --scale 4",
                "ssh atlas-server", "git status", @"C:\Atlas\Expedition", "Documents", "tides --today", "surveytool",
            ];
        }

        // The first is the newest, so they are run backwards.
        for (int i = commands.Length - 1; i >= 0; i--)
        {
            Runs.Ran(commands[i], now.AddMinutes(-(3 + (i * i * 7))));
        }

        string often = Cast == null ? "notepad" : "ping atlas-server";
        Runs.Ran(often, now.AddMinutes(-3));
        Runs.Ran(often, now.AddMinutes(-3));
        foreach (string pinned in (string[])[Cast == null ? "services.msc" : "git status", "ping atlas-server", @"""C:\Atlas\Tools\plot route.exe"" --scale 4", often])
        {
            Runs.SetPinned(pinned, true);
        }

        Runs.SetFailed("surveytool");
    }

    /// <summary>A summary of the made-up computer, as slow to take as a real one. The two orders differ.</summary>
    private async Task<Snapshot> SampleSummary(CancellationToken stop)
    {
        await Task.Delay(2000, stop).ConfigureAwait(false);
        (string Name, int Processes, float Cpu, int Megabytes)[] made =
        [
            ("Microsoft Edge", 14, 0.093f, 1_840), ("Terminal", 3, 0.041f, 212), ("Paint", 1, 0.022f, 164),
            ("Map tile builder", 6, 0.019f, 96), ("System", 1, 0.012f, 3), ("Photos", 2, 0.008f, 640),
            ("Antimalware Service", 1, 0.007f, 318), ("Desktop Window Manager", 1, 0.006f, 142), ("Meridian", 1, 0.004f, 61),
            ("Survey of the northern coastline, field edition", 2, 0.003f, 905), ("File Explorer", 2, 0.003f, 190),
            ("Settings", 1, 0.001f, 88), ("Calculator", 1, 0.001f, 41), ("Notepad", 4, 0f, 112), ("Clock", 1, 0f, 24),
            ("Microsoft Store", 1, 0f, 402), ("Camera", 1, 0f, 133), ("Character Map", 1, 0f, 12), ("Snipping Tool", 1, 0f, 57),
            ("Control Panel", 1, 0f, 33), ("Search indexer", 1, 0.002f, 76), ("Cloud files", 1, 0.002f, 228),
            ("Audio service", 2, 0.001f, 29), ("Print spooler", 1, 0f, 9), ("Star chart", 1, 0f, 517), ("Tide tables", 1, 0f, 281),
            ("Service Host", 68, 0.005f, 734), ("Weather station", 3, 0.0005f, 349),
        ];
        List<AppLoad> all = [.. made.Select(app => new AppLoad(
            Invented(app.Name), Apps.Apps.FirstOrDefault(known => known.Name == Invented(app.Name))?.Id, app.Processes, app.Cpu, app.Megabytes * 1_048_576L))];
        return new Snapshot(
            DateTime.Now, 0.24f, 13 * Gigabyte, 32 * Gigabyte, all.Count, all.Sum(static app => app.Processes),
            [.. all.OrderByDescending(static app => app.Cpu).ThenByDescending(static app => app.Memory).Take(TopApps)],
            [.. all.OrderByDescending(static app => app.Memory).Take(TopApps)]);
    }

    private static int Asked(string name) => int.TryParse(Environment.GetEnvironmentVariable(name), out int many) ? Math.Clamp(many, 0, 100) : 0;

    /// <summary>A desktop of a made-up traveller: nothing of the real one is read.</summary>
    private void TakeSampleDesk()
    {
        const string Home = @"C:\Atlas\Desktop\";
        (string Name, DeskKind Kind)[] files =
        [
            ("Expedition", DeskKind.Folder), ("Maps", DeskKind.Folder), ("Field notes.docx", DeskKind.File), ("Route plan.pdf", DeskKind.File),
            ("Budget for the northern crossing.xlsx", DeskKind.File), ("packing.txt", DeskKind.File), ("Edge", DeskKind.Link), ("Paint", DeskKind.Link),
            ("Terminal", DeskKind.Link), ("Calculator", DeskKind.Link),
        ];
        DeskItems =
        [
            new DeskItem { Id = 5001, Path = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", Name = "This PC", Kind = DeskKind.Place },
            new DeskItem { Id = 5002, Path = Desk.Bin, Name = "Recycle Bin", Kind = DeskKind.Bin },
            .. files.Select(static (file, i) => new DeskItem { Id = 5010 + i, Path = Home + file.Name, Name = file.Name, Kind = file.Kind }),
        ];
        Settings.DeskPlaces = [];
        ArrangeDesk();
        Pool("Desktop icons", () =>
        {
            string room = Directory.CreateTempSubdirectory("Meridian").FullName;
            List<AppEntry> installed = AppIndex.Read();
            foreach (DeskItem item in DeskItems)
            {
                // What Windows draws for a file of that kind.
                string path = item.IsReal ? Path.Combine(room, item.Name) : item.Path;
                if (item.Kind == DeskKind.Folder)
                {
                    Directory.CreateDirectory(path);
                }
                else if (item.Kind == DeskKind.File)
                {
                    File.WriteAllText(path, "");
                }

                item.Icon = item.Kind == DeskKind.Link
                    ? installed.FirstOrDefault(app => app.Name.Contains(item.Name, StringComparison.Ordinal)) is { } app ? AppIndex.ReadIcon(app) : null
                    : Desk.ReadIcon(path, item.Kind);
            }

            Directory.Delete(room, true);
            OnUi(static () => { });
        });
    }

    /// <summary>The apps of the made-up computer, some pinned and some with a window.</summary>
    private void TakeSampleApps(List<AppEntry> installed)
    {
        List<AppEntry> apps = [.. installed.Where(app => s_sampleApps.Contains(app.Name))];
        string[] names = s_sampleApps;
        if (Cast is { } cast)
        {
            string[] pictures = [.. Directory.GetFiles(cast, "*.png").Order(StringComparer.OrdinalIgnoreCase)];
            names = [.. pictures.Select(static path => Path.GetFileNameWithoutExtension(path)[3..])];
            apps = [.. pictures.Select((path, i) => new AppEntry($"Sample.{names[i]}", names[i], null) { Icon = ImageSource.Load(path) })];
        }

        // MERIDIAN_SAMPLE_PINS=30 and MERIDIAN_SAMPLE_WINDOWS=20 for a crowded bar and drawer.
        List<AppEntry> more = [.. Enumerable.Range(1, Asked("MERIDIAN_SAMPLE_PINS")).Select(static i => new AppEntry($"Sample.Pin{i}", $"Sample app {i:00}", null))];
        List<AppEntry> open = [.. Enumerable.Range(1, Asked("MERIDIAN_SAMPLE_WINDOWS")).Select(static i => new AppEntry($"Sample.Open{i}", $"Open app {i:00}", null))];
        // MERIDIAN_SAMPLE_APPS=3 or 400 for a computer with very few apps or very many.
        if (int.TryParse(Environment.GetEnvironmentVariable("MERIDIAN_SAMPLE_APPS"), out int count))
        {
            apps = [.. apps.Take(count), .. Enumerable.Range(1, Math.Clamp(count - apps.Count, 0, 1000)).Select(static i => new AppEntry($"Sample.Many{i}", $"{(char)('A' + i % 26)} made-up app {i:000}", null))];
        }

        Apps.Set([.. apps.OrderBy(static a => a.Name, StringComparer.CurrentCultureIgnoreCase), .. more, .. open]);
        List<AppEntry> pins = [.. names.Take(6).Select(name => apps.Find(app => app.Name == name)).OfType<AppEntry>()];
        Settings.Pins = [.. pins.Select(app => app.Id), .. more.Select(app => app.Id)];
        Windows = [.. pins.Take(3).Concat(open).Select((app, i) => new TaskWindow(i + 1, app.Name, app.Id, null, 0, false))];
        Front = 2;
        if (Asked("MERIDIAN_SAMPLE_ATTENTION") is > 0 and int asking)
        {
            Flashed(asking);
        }
        TrayIcons =
        [
            .. apps.Where(app => app.Name is "Clock" or "Microsoft Store" or "Photos" or "Weather")
                .Select((app, i) => new TrayIcon { Key = i + 1, Tip = app.Name, Icon = app.Icon ?? AppIndex.ReadIcon(app) }),
        ];
    }
}
