namespace Meridian.Services;

public sealed record FoundFile(string Name, string Folder, string Path, DateTime Changed);

/// <summary>Files by name: those in the person's own folders, and those opened lately.</summary>
public sealed class Finder
{
    private const int Limit = 80_000;
    private static readonly HashSet<string> s_skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", "bin", "obj", "packages", "target", "dist", "__pycache__", "venv", "Library", "Temp",
    };

    private FoundFile[] _files = [];

    public int Count => _files.Length;

    public void Build()
    {
        var found = new List<FoundFile>();
        Environment.SpecialFolder[] roots =
        [
            Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic,
        ];
        var folders = new Queue<(string Path, int Depth)>();
        folders.Enqueue((System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), 0));
        foreach (Environment.SpecialFolder root in roots)
        {
            if (Environment.GetFolderPath(root) is { Length: > 0 } path)
            {
                folders.Enqueue((path, 0));
            }
        }

        // Breadth first: what is near the top matters most if the limit is reached.
        while (folders.TryDequeue(out var folder) && found.Count < Limit)
        {
            try
            {
                foreach (FileSystemInfo entry in new DirectoryInfo(folder.Path).EnumerateFileSystemInfos())
                {
                    if ((entry.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || entry.Name.StartsWith('.'))
                    {
                        continue;
                    }

                    bool isFolder = (entry.Attributes & FileAttributes.Directory) != 0;
                    if (isFolder && s_skipped.Contains(entry.Name))
                    {
                        continue;
                    }

                    found.Add(new FoundFile(entry.Name, folder.Path, entry.FullName, entry.LastWriteTime));
                    if (isFolder && folder.Depth < 7 && (entry.Attributes & FileAttributes.ReparsePoint) == 0)
                    {
                        folders.Enqueue((entry.FullName, folder.Depth + 1));
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // A folder that can't be read has nothing to offer.
            }
        }

        _files = found.ToArray();
    }

    public List<FoundFile> Find(string query, int count)
    {
        var hits = new List<(int Score, FoundFile File)>();
        foreach (FoundFile file in _files)
        {
            int score = Matching.Score(file.Name, query);
            if (score > 0)
            {
                hits.Add((score, file));
            }
        }

        return hits
            .OrderByDescending(hit => hit.Score).ThenByDescending(hit => hit.File.Changed)
            .Take(count).Select(hit => hit.File).ToList();
    }

    /// <summary>What was opened lately, newest first, from the list Windows keeps.</summary>
    public static List<FoundFile> ReadRecent(int count)
    {
        List<FoundFile> recent = ReadOpened(count);
        if (recent.Count > 0)
        {
            return recent;
        }

        // Windows can be told not to keep a list of opened files; then it is what came into the usual folders last.
        var all = new List<FileInfo>();
        foreach (string folder in (string[])
        [
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        ])
        {
            if (Directory.Exists(folder))
            {
                all.AddRange(new DirectoryInfo(folder).EnumerateFiles("*", new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
                }));
            }
        }

        return [.. all.Where(file => file.Extension is not (".lnk" or ".url" or ".ini" or ".tmp" or ".crdownload"))
            .OrderByDescending(file => file.LastWriteTime).Take(count)
            .Select(file => new FoundFile(file.Name, file.DirectoryName ?? "", file.FullName, file.LastWriteTime))];
    }

    private static List<FoundFile> ReadOpened(int count)
    {
        var recent = new List<FoundFile>();
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        if (!Directory.Exists(folder))
        {
            return recent;
        }

        foreach (FileInfo link in new DirectoryInfo(folder).GetFiles("*.lnk").OrderByDescending(file => file.LastWriteTime))
        {
            string? target = null;
            if (Native.Ole.Item(link.FullName) is { } item && item.GetString(Native.Ole.LinkTarget, out nint text) >= 0)
            {
                target = Native.Ole.TakeText(text);
            }

            if (target != null && File.Exists(target) && !recent.Exists(file => file.Path == target))
            {
                recent.Add(new FoundFile(
                    System.IO.Path.GetFileName(target), System.IO.Path.GetDirectoryName(target) ?? "", target, link.LastWriteTime));
                if (recent.Count == count)
                {
                    break;
                }
            }
        }

        return recent;
    }
}

public static class Matching
{
    /// <summary>How well a name answers what was typed: 0 not at all, more for a match nearer the start. The letters of
    /// its words' beginnings count too, so "vsc" finds Visual Studio Code.</summary>
    public static int Score(string name, string query)
    {
        int at = name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
        if (at == 0)
        {
            return name.Length == query.Length ? 100 : 80;
        }

        if (at > 0)
        {
            return char.IsLetterOrDigit(name[at - 1]) ? 40 : 60;
        }

        if (query.Contains(' '))
        {
            foreach (Range word in query.AsSpan().Split(' '))
            {
                if (!name.AsSpan().Contains(query.AsSpan(word), StringComparison.CurrentCultureIgnoreCase))
                {
                    return 0;
                }
            }

            return 35;
        }

        int matched = 0;
        for (int i = 0; i < name.Length && matched < query.Length; i++)
        {
            bool starts = i == 0 || !char.IsLetterOrDigit(name[i - 1]) || (char.IsUpper(name[i]) && char.IsLower(name[i - 1]));
            if (starts && char.ToLowerInvariant(name[i]) == char.ToLowerInvariant(query[matched]))
            {
                matched++;
            }
        }

        return query.Length >= 2 && matched == query.Length ? 50 : 0;
    }
}
