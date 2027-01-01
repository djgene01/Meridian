using Meridian.Services;

namespace Meridian.Ui;

/// <summary>A line of a menu: something to open, a submenu, or a rule between groups.</summary>
public sealed record MenuNode(string Name)
{
    public VectorPath? Mark { get; init; }

    public AppEntry? App { get; init; }

    public Action? Open { get; init; }

    public Func<List<MenuNode>>? Sub { get; init; }

    public string? Path { get; init; }

    /// <summary>In a list of what is used, so it can be taken out of it.</summary>
    public bool IsFrequent { get; init; }

    /// <summary>How far in it stands, in a tree shown in place.</summary>
    public int Depth { get; init; }

    /// <summary>A round ground behind the mark, where a theme picks the line out.</summary>
    public ColorF? Badge { get; init; }

    /// <summary>One of the main places, set heavier than the rest.</summary>
    public bool Strong { get; init; }

    /// <summary>Its words in the middle and the mark after them.</summary>
    public bool Centred { get; init; }

    public bool IsLine => Name.Length == 0;

    public static MenuNode Line => new("");
}

/// <summary>What the menus of the other styles are made of. Opening, searching, pinning and power are the engine's, in
/// LauncherApp.</summary>
public sealed partial class LauncherApp
{
    private ProgramFolder? _programs;

    public StartStyle Style => Shell.Settings.StartMenu ?? Shell.Skin.StartMenu;

    private bool IsClassic => Style is StartStyle.Classic95 or StartStyle.Classic98;

    private void ReadMenu()
    {
        if (Style is StartStyle.TwoColumnXp or StartStyle.TwoColumn7)
        {
            ReadFace();
        }

        // In a picture of the made-up computer nothing is read from this one.
        string? test = Shell.IsDry ? Environment.GetEnvironmentVariable("MERIDIAN_PROGRAMS") : null;
        if (!IsClassic && Style != StartStyle.TwoColumnXp && Style != StartStyle.TwoColumn7 || Shell.IsSample && test == null)
        {
            return;
        }

        string[] roots = test != null
            ? [test]
            : [Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)];
        ThreadPool.QueueUserWorkItem(_ =>
        {
            ProgramFolder read = ProgramFolder.Read(roots);
            Shell.OnUi(() =>
            {
                if (Window.IsOpen)
                {
                    _programs = read;
                    Invalidate();
                }
            });
        });
    }

    private MenuNode OfMenu(AppEntry app, bool frequent = false) =>
        new(app.Name) { App = app, Open = () => Shell.Launch(app), IsFrequent = frequent };

    /// <summary>Every app, by the folders of the Programs menu where they could be read, else by letter.</summary>
    private List<MenuNode> Programs()
    {
        if (_programs is { } top && (top.Folders.Count > 0))
        {
            var byName = new Dictionary<string, AppEntry>(StringComparer.CurrentCultureIgnoreCase);
            foreach (AppEntry app in Shell.Apps.Apps)
            {
                byName.TryAdd(app.Name, app);
            }

            var placed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<MenuNode> Of(ProgramFolder folder)
            {
                var made = new List<MenuNode>();
                foreach (ProgramFolder child in folder.Folders.Values)
                {
                    List<MenuNode> inside = Of(child);
                    if (inside.Count > 0)
                    {
                        made.Add(new MenuNode(child.Name) { Mark = Marks.Folder, Sub = () => inside });
                    }
                }

                foreach (string name in folder.Shortcuts)
                {
                    if (byName.TryGetValue(name, out AppEntry? app) && placed.Add(app.Id))
                    {
                        made.Add(OfMenu(app));
                    }
                }

                return made;
            }

            List<MenuNode> tree = Of(top);
            tree.AddRange(Shell.Apps.Apps.Where(a => !placed.Contains(a.Id)).Select(a => OfMenu(a)));
            return tree;
        }

        if (Shell.Apps.Apps.Count <= 18)
        {
            return [.. Shell.Apps.Apps.Select(a => OfMenu(a))];
        }

        return
        [
            .. Shell.Apps.Apps.GroupBy(LetterOf).Select(group =>
            {
                List<MenuNode> inside = [.. group.Select(a => OfMenu(a))];
                return new MenuNode($"{group.Key}") { Mark = Marks.Folder, Sub = () => inside };
            }),
        ];
    }

    private List<MenuNode> Pinned() =>
        [.. (Shell.Settings.Pins ?? []).Select(Shell.Apps.ById).OfType<AppEntry>().Select(a => OfMenu(a))];

    /// <summary>The apps opened most from here, then others, so that the column is never half empty. No heading says
    /// which is which.</summary>
    private List<MenuNode> Frequent(int count)
    {
        var shown = new HashSet<string>(Shell.Settings.Pins ?? [], StringComparer.OrdinalIgnoreCase);
        var made = new List<MenuNode>();
        foreach (string id in Shell.Uses.Most)
        {
            if (made.Count < count && Shell.Apps.ById(id) is { } app && shown.Add(app.Id))
            {
                made.Add(OfMenu(app, frequent: true));
            }
        }

        made.AddRange(Shell.Apps.Apps.Where(a => !shown.Contains(a.Id)).Take(count - made.Count).Select(a => OfMenu(a)));
        return made;
    }

    private List<MenuNode> RecentFiles() => Shell.Recent.Count == 0
        ? [new MenuNode("No files yet")]
        : [.. Shell.Recent.Select(f => new MenuNode(f.Name) { Mark = Marks.Document, Path = f.Path, Open = () => Shell.OpenPath(f.Path) })];

    private MenuNode Place(string name, VectorPath mark, string path) => new(name) { Mark = mark, Open = () => Shell.OpenPath(path) };

    private MenuNode Folder(string name, VectorPath mark, Environment.SpecialFolder folder) =>
        new(name) { Mark = mark, Open = () => Shell.OpenPath(Environment.GetFolderPath(folder)) };

    /// <summary>Commands of the launcher by name, so a menu's line does just what typing the name does.</summary>
    private MenuNode Command(string command, string? name = null, VectorPath? mark = null)
    {
        Hit hit = _commands.First(c => c.Name == command);
        return new MenuNode(name ?? command) { Mark = mark ?? hit.Mark, Open = hit.Open };
    }

    private List<MenuNode> SettingsMenu() =>
    [
        Command("Meridian settings"),
        .. _commands.Where(c => c.Detail == "Windows settings").Select(c => new MenuNode(c.Name) { Mark = c.Mark, Open = c.Open }),
        MenuNode.Line,
        Command("Quit Meridian"),
    ];

    private List<MenuNode> PowerMenu() =>
        [Command("Lock"), Command("Sleep"), Command("Sign out"), Command("Restart"), Command("Shut down")];
}
