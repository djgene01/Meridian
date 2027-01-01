using Windows.Storage;
using FileAttributes = System.IO.FileAttributes;

namespace Meridian.Services;

/// <summary>One song of the music folder. The names are filled in from its tags after it has been listed.</summary>
public sealed class Song
{
    public required string Path { get; init; }

    /// <summary>The folders under the music folder it stands in; empty for one at the top.</summary>
    public required string Folder { get; init; }

    /// <summary>True for a file that is only in the cloud: opening it would download it, so its tags are left.</summary>
    public required bool IsCloud { get; init; }

    public long Stamp { get; init; }

    public required string Title { get; set; }

    public string Artist { get; set; } = "";

    /// <summary>Zero while it isn't known.</summary>
    public int Seconds { get; set; }

    public bool IsTagged { get; set; }
}

public enum LibraryState
{
    Scanning,
    Ready,
    Missing,
}

/// <summary>The songs under one folder, listed and read in the background. Nothing is watched: it looks again when
/// asked to. Files are only ever read.</summary>
public sealed class Library(Action changed)
{
    private const int Most = 100_000, Deepest = 32;

    // Recall on open and on data access, which .NET's names leave out, beside Offline.
    private const FileAttributes Cloud = FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000;

    private static readonly HashSet<string> s_kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".m4a", ".aac", ".wma", ".wav", ".flac", ".ogg", ".opus",
    };

    private int _asked;

    public string Root { get; private set; } = "";

    public LibraryState State { get; private set; } = LibraryState.Scanning;

    /// <summary>Replaced whole, never changed, so what holds it can go through it.</summary>
    public Song[] Songs { get; private set; } = [];

    /// <summary>Goes up whenever the songs or what is known of them does.</summary>
    public int Version { get; private set; }

    /// <summary>Looks through a folder. Songs that have not changed since the last look keep what was read of them.</summary>
    public void Scan(string root)
    {
        int asked = Interlocked.Increment(ref _asked);
        Song[] last = root == Root ? Songs : [];
        if (root != Root)
        {
            (Root, Songs, State) = (root, [], LibraryState.Scanning);
            Version++;
        }

        _ = Task.Run(() => Read(root, last, asked));
    }

    /// <summary>Puts a made-up library in place of a folder, for pictures.</summary>
    public void Show(string root, Song[] songs)
    {
        (Root, Songs, State) = (root, songs, LibraryState.Ready);
        Version++;
    }

    private bool IsOld(int asked) => asked != Volatile.Read(ref _asked);

    private async Task Read(string root, Song[] last, int asked)
    {
        try
        {
            if (!Directory.Exists(root))
            {
                Publish(asked, [], LibraryState.Missing);
                return;
            }

            Dictionary<string, Song> known = last.ToDictionary(song => song.Path, StringComparer.OrdinalIgnoreCase);
            List<Song> found = List(root, known, asked);
            if (IsOld(asked))
            {
                return;
            }

            found.Sort(static (a, b) =>
                string.Compare(a.Folder, b.Folder, StringComparison.CurrentCultureIgnoreCase) is not 0 and var folders
                    ? folders
                    : string.Compare(System.IO.Path.GetFileName(a.Path), System.IO.Path.GetFileName(b.Path), StringComparison.CurrentCultureIgnoreCase));
            Publish(asked, [.. found], LibraryState.Ready);

            long told = Environment.TickCount64;
            bool any = false;
            foreach (Song song in found)
            {
                if (IsOld(asked))
                {
                    return;
                }

                if (song.IsTagged || song.IsCloud)
                {
                    continue;
                }

                await Tag(song);
                any = true;
                if (Environment.TickCount64 - told > 500)
                {
                    told = Environment.TickCount64;
                    any = false;
                    Tell(asked);
                }
            }

            if (any)
            {
                Tell(asked);
            }
        }
        catch (Exception error)
        {
            Log.Write("Music", error);
            Publish(asked, [], LibraryState.Missing);
        }
    }

    private List<Song> List(string root, Dictionary<string, Song> known, int asked)
    {
        var found = new List<Song>();
        var folders = new Stack<(DirectoryInfo Folder, int Deep)>();
        folders.Push((new DirectoryInfo(root), 0));
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
        while (folders.Count > 0 && found.Count < Most && !IsOld(asked))
        {
            (DirectoryInfo folder, int deep) = folders.Pop();
            try
            {
                string under = System.IO.Path.GetRelativePath(root, folder.FullName);
                foreach (FileSystemInfo entry in folder.EnumerateFileSystemInfos("*", options))
                {
                    if (entry is DirectoryInfo inner)
                    {
                        // A link or a junction can lead back to where it started. OneDrive's folders are reparse
                        // points too, but lead nowhere else, and have no target.
                        if (deep < Deepest && (!inner.Attributes.HasFlag(FileAttributes.ReparsePoint) || inner.LinkTarget == null))
                        {
                            folders.Push((inner, deep + 1));
                        }
                    }
                    else if (entry is FileInfo file && s_kinds.Contains(file.Extension))
                    {
                        long stamp = file.LastWriteTimeUtc.Ticks ^ file.Length;
                        bool cloud = (file.Attributes & Cloud) != 0;
                        found.Add(known.TryGetValue(file.FullName, out Song? old) && old.Stamp == stamp && old.IsCloud == cloud
                            ? old
                            : new Song
                            {
                                Path = file.FullName,
                                Folder = under == "." ? "" : under,
                                IsCloud = cloud,
                                Stamp = stamp,
                                Title = System.IO.Path.GetFileNameWithoutExtension(file.Name),
                            });
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // A folder that can't be read is passed over.
            }
        }

        return found;
    }

    private static async Task Tag(Song song)
    {
        try
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(song.Path);
            var about = await file.Properties.GetMusicPropertiesAsync();
            if (!string.IsNullOrWhiteSpace(about.Title))
            {
                song.Title = about.Title.Trim();
            }

            song.Artist = about.Artist?.Trim() ?? "";
            song.Seconds = (int)Math.Round(about.Duration.TotalSeconds);
        }
        catch (Exception)
        {
            // A damaged file, or one Windows can't look into: its file name stands.
        }

        song.IsTagged = true;
    }

    private void Publish(int asked, Song[] songs, LibraryState state)
    {
        if (!IsOld(asked))
        {
            (Songs, State) = (songs, state);
            Tell(asked);
        }
    }

    private void Tell(int asked)
    {
        if (!IsOld(asked))
        {
            Version++;
            changed();
        }
    }
}
