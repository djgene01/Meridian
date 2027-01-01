namespace Meridian.Services;

/// <summary>A folder of the Programs menu: its folders, and the names of the shortcuts straight in it.</summary>
public sealed class ProgramFolder(string name)
{
    public string Name { get; } = name;

    public SortedDictionary<string, ProgramFolder> Folders { get; } = new(StringComparer.CurrentCultureIgnoreCase);

    public SortedSet<string> Shortcuts { get; } = new(StringComparer.CurrentCultureIgnoreCase);

    /// <summary>Reads the person's Programs folder and everybody's as one. Only names are read; an app is then found by
    /// its name among those Windows lists, so what is not an app (a manual, an uninstaller) is never shown.</summary>
    public static ProgramFolder Read(IEnumerable<string> roots)
    {
        var top = new ProgramFolder("Programs");
        foreach (string root in roots)
        {
            Add(top, root, depth: 0);
        }

        return top;
    }

    private static void Add(ProgramFolder to, string path, int depth)
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(path, "*.lnk"))
            {
                to.Shortcuts.Add(Path.GetFileNameWithoutExtension(file));
            }

            if (depth >= 4)
            {
                return;
            }

            foreach (string folder in Directory.EnumerateDirectories(path))
            {
                string name = Path.GetFileName(folder);
                if (!to.Folders.TryGetValue(name, out ProgramFolder? child))
                {
                    to.Folders[name] = child = new ProgramFolder(name);
                }

                Add(child, folder, depth + 1);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A folder that can't be read leaves its apps at the top.
        }
    }
}
