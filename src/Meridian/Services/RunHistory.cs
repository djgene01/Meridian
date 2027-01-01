using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meridian.Services;

/// <summary>A command run from the Run window. Kept until the person removes it.</summary>
public sealed class RunEntry
{
    public string Command { get; set; } = "";

    public DateTime Last { get; set; }

    public int Times { get; set; }

    public bool Failed { get; set; }

    /// <summary>0 when it isn't pinned, else its place among the pinned ones.</summary>
    public int Pin { get; set; }

    /// <summary>Names its row while the shell runs; not kept.</summary>
    [JsonIgnore]
    public int Id { get; set; }

    public RunEntry Copy() => (RunEntry)MemberwiseClone();
}

public sealed class RunFile
{
    public int Version { get; set; }

    public List<RunEntry>? Commands { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(RunFile))]
internal sealed partial class RunJson : JsonSerializerContext;

/// <summary>The commands of the Run window, in run.json: newest first, with no limit and nothing cleared by itself.
/// Safe from any thread. The one thing it must never do is write over a file it couldn't read.</summary>
public sealed class RunHistory
{
    private const string Name = "run.json";
    private readonly Lock _gate = new();
    // Held for every read and write of the file, so two of them can't cross.
    private readonly Lock _file = new();
    private readonly List<RunEntry> _entries = [];
    private readonly Dictionary<string, RunEntry> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? _folder;
    private Timer? _again;
    private int _queued, _ids, _version;
    private volatile bool _loaded, _dirty;

    /// <param name="folder">Where run.json is; null for one that is only in memory, as a made-up one.</param>
    public RunHistory(string? folder)
    {
        _folder = folder;
        _loaded = folder == null;
    }

    /// <summary>Something to tell the person, once.</summary>
    public Action<string>? Warn { get; set; }

    /// <summary>What was read from the file has arrived.</summary>
    public Action? Arrived { get; set; }

    public bool IsLoaded => _loaded;

    /// <summary>Goes up with every change, so a view knows when to look again.</summary>
    public int Version => Volatile.Read(ref _version);

    /// <summary>All of them, the last run first.</summary>
    public RunEntry[] All()
    {
        lock (_gate)
        {
            return [.. _entries];
        }
    }

    public RunEntry? Find(string command)
    {
        lock (_gate)
        {
            return _known.GetValueOrDefault(command.Trim());
        }
    }

    /// <summary>Reads the file, where it hasn't been. A file that is in use is tried again later.</summary>
    public void Load()
    {
        bool arrived;
        lock (_file)
        {
            arrived = TryLoad();
        }

        if (arrived)
        {
            Arrived?.Invoke();
            if (_dirty)
            {
                Queue();
            }
        }
        else if (!_loaded)
        {
            Later();
        }
    }

    // Only under _file. True when this call was the one that read it.
    private bool TryLoad()
    {
        if (_loaded)
        {
            return false;
        }

        string path = Path.Combine(_folder!, Name);
        List<RunEntry> read = [];
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (Parse(bytes) is { } entries)
            {
                read = entries;
            }
            else if (!SetAside(path))
            {
                return false;
            }
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            // The first use.
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        lock (_gate)
        {
            // What was run while it couldn't be read is added to what it holds.
            RunEntry[] since = [.. _entries];
            _entries.Clear();
            _known.Clear();
            foreach (RunEntry entry in read.OrderByDescending(e => e.Last))
            {
                if (_known.TryGetValue(entry.Command, out RunEntry? twin))
                {
                    twin.Times += entry.Times;
                    twin.Pin = twin.Pin > 0 ? twin.Pin : entry.Pin;
                    continue;
                }

                entry.Id = ++_ids;
                _entries.Add(entry);
                _known[entry.Command] = entry;
            }

            for (int i = since.Length - 1; i >= 0; i--)
            {
                RunEntry now = since[i];
                if (_known.TryGetValue(now.Command, out RunEntry? old))
                {
                    now.Times += old.Times;
                    now.Pin = old.Pin;
                    _entries.Remove(old);
                }

                _entries.Insert(0, now);
                _known[now.Command] = now;
            }

            _loaded = true;
            _version++;
        }

        return true;
    }

    private static List<RunEntry>? Parse(byte[] bytes)
    {
        try
        {
            ReadOnlySpan<byte> text = bytes;
            // An editor may have saved it with a byte order mark.
            if (text is [0xEF, 0xBB, 0xBF, ..])
            {
                text = text[3..];
            }

            RunFile? file = JsonSerializer.Deserialize(text, RunJson.Default.RunFile);
            // Anything that would be lost by writing it back means it isn't understood.
            return file is { Version: 1, Commands: { } commands } && commands.TrueForAll(e => e?.Command is { Length: > 0 })
                ? commands
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private bool SetAside(string path)
    {
        string stamp = DateTime.Now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        for (int i = 1; i < 100; i++)
        {
            string aside = Path.Combine(_folder!, i == 1 ? $"run-damaged-{stamp}.json" : $"run-damaged-{stamp}-{i}.json");
            if (File.Exists(aside))
            {
                continue;
            }

            try
            {
                File.Move(path, aside);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return false;
            }

            Warn?.Invoke($"The saved commands couldn't be read, so a new list was started. The old file is kept as {Path.GetFileName(aside)}.");
            return true;
        }

        return false;
    }

    // ---- Changes ---------------------------------------------------------------------------------------------------

    public void Ran(string command, DateTime? when = null)
    {
        command = command.Trim();
        if (command.Length == 0)
        {
            return;
        }

        lock (_gate)
        {
            if (_known.TryGetValue(command, out RunEntry? entry))
            {
                _entries.Remove(entry);
            }
            else
            {
                entry = new RunEntry { Id = ++_ids };
                _known[command] = entry;
            }

            entry.Command = command;
            entry.Last = when ?? DateTime.Now;
            entry.Times++;
            entry.Failed = false;
            _entries.Insert(0, entry);
        }

        Changed();
    }

    public void SetFailed(string command)
    {
        lock (_gate)
        {
            if (!_known.TryGetValue(command.Trim(), out RunEntry? entry))
            {
                return;
            }

            entry.Failed = true;
        }

        Changed();
    }

    public void SetPinned(string command, bool pinned)
    {
        lock (_gate)
        {
            if (!_known.TryGetValue(command, out RunEntry? entry) || entry.Pin > 0 == pinned)
            {
                return;
            }

            entry.Pin = pinned ? _entries.Max(e => e.Pin) + 1 : 0;
        }

        Changed();
    }

    /// <summary>Moves a pinned one up (-1) or down (1) among the pinned.</summary>
    public void MovePin(string command, int by)
    {
        lock (_gate)
        {
            List<RunEntry> pinned = [.. _entries.Where(e => e.Pin > 0).OrderBy(e => e.Pin)];
            int at = pinned.FindIndex(e => string.Equals(e.Command, command, StringComparison.OrdinalIgnoreCase));
            int to = at + by;
            if (at < 0 || to < 0 || to >= pinned.Count)
            {
                return;
            }

            (pinned[at], pinned[to]) = (pinned[to], pinned[at]);
            for (int i = 0; i < pinned.Count; i++)
            {
                pinned[i].Pin = i + 1;
            }
        }

        Changed();
    }

    /// <summary>Takes one out, and returns it for putting back.</summary>
    public RunEntry? Remove(string command)
    {
        RunEntry? entry;
        lock (_gate)
        {
            if (!_known.Remove(command, out entry))
            {
                return null;
            }

            _entries.Remove(entry);
        }

        Changed();
        return entry;
    }

    public void Restore(RunEntry removed)
    {
        lock (_gate)
        {
            if (_known.TryGetValue(removed.Command, out RunEntry? again))
            {
                // Run again since it was removed: the two are one.
                again.Times += removed.Times;
                again.Pin = again.Pin > 0 ? again.Pin : removed.Pin;
            }
            else
            {
                int at = _entries.FindIndex(e => e.Last < removed.Last);
                _entries.Insert(at < 0 ? _entries.Count : at, removed);
                _known[removed.Command] = removed;
            }
        }

        Changed();
    }

    // ---- Writing ---------------------------------------------------------------------------------------------------

    private void Changed()
    {
        lock (_gate)
        {
            _version++;
            _dirty = _folder != null;
        }

        if (_dirty)
        {
            Queue();
        }
    }

    private void Queue()
    {
        // One waiting write takes every change made before it starts.
        if (Interlocked.Exchange(ref _queued, 1) == 0)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Interlocked.Exchange(ref _queued, 0);
                Flush();
            });
        }
    }

    private void Later()
    {
        lock (_gate)
        {
            _again ??= new Timer(_ =>
            {
                lock (_gate)
                {
                    _again?.Dispose();
                    _again = null;
                }

                if (_loaded)
                {
                    Flush();
                }
                else
                {
                    Load();
                }
            }, null, 3000, Timeout.Infinite);
        }
    }

    /// <summary>Writes what hasn't been written, on the calling thread.</summary>
    public void Flush()
    {
        bool arrived, later = false;
        lock (_file)
        {
            arrived = _folder != null && TryLoad();
            if (_loaded && _dirty)
            {
                later = !Write();
            }
            else if (!_loaded)
            {
                later = true;
            }
        }

        if (arrived)
        {
            Arrived?.Invoke();
        }

        if (later)
        {
            Later();
        }
    }

    // Only under _file.
    private bool Write()
    {
        var file = new RunFile { Version = 1 };
        lock (_gate)
        {
            file.Commands = _entries.ConvertAll(e => e.Copy());
            _dirty = false;
        }

        try
        {
            Directory.CreateDirectory(_folder!);
            string path = Path.Combine(_folder!, Name), next = path + ".new";
            using (var stream = new FileStream(next, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, file, RunJson.Default.RunFile);
                // On the disk before it takes the old one's place.
                stream.Flush(flushToDisk: true);
            }

            File.Move(next, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _dirty = true;
            return false;
        }
    }

    /// <summary>Whether a command holds every word of a search, in any order.</summary>
    public static bool Matches(string command, string[] words)
    {
        foreach (string word in words)
        {
            if (!command.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
