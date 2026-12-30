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
        Playing = new MediaState("Slow Orbit", "The Longitudes", true, true, true, null);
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
        Drives = [new DriveUse("C:", 412 * Gigabyte, 953 * Gigabyte), new DriveUse("D:", 1_180 * Gigabyte, 1_863 * Gigabyte)];
        for (int i = 0; i < Vitals.History; i++)
        {
            double wave = Math.Sin(i * 0.31) + (0.6 * Math.Sin(i * 0.83)) + (0.3 * Math.Sin(i * 2.1));
            TakeLoad(new Vitals.Sample(
                (float)(0.24 + (0.08 * wave)), 13 * Gigabyte, 32 * Gigabyte,
                (float)(900_000 + (420_000 * wave)), (float)(160_000 + (60_000 * Math.Sin(i * 0.5)))));
        }
    }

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
        Apps.Set(apps);
        List<AppEntry> pins = [.. s_sampleApps.Take(6).Select(name => apps.Find(app => app.Name == name)).OfType<AppEntry>()];
        Settings.Pins = [.. pins.Select(app => app.Id)];
        Windows = [.. pins.Take(3).Select((app, i) => new TaskWindow(i + 1, app.Name, app.Id, null, 0, false))];
        Front = 2;
        TrayIcons =
        [
            .. apps.Where(app => app.Name is "Clock" or "Microsoft Store" or "Photos")
                .Select((app, i) => new TrayIcon { Key = i + 1, Tip = app.Name, Icon = AppIndex.ReadIcon(app) }),
        ];
    }
}
