using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Meridian.Services;

/// <summary>Every process from one call to the system, which opens none of them: those of other accounts and protected
/// ones are counted too.</summary>
public sealed unsafe partial class Vitals
{
    private const int ProcessInformation = 5, ProcessIdInformation = 88;
    private const int LengthMismatch = unchecked((int)0xC0000004);

    // SYSTEM_PROCESS_INFORMATION as 64-bit Windows lays it out, as far as is read here.
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct Entry
    {
        [FieldOffset(0)] public uint Next;
        [FieldOffset(8)] public long PrivateWorkingSet;
        [FieldOffset(32)] public long Created;
        [FieldOffset(40)] public long UserTime;
        [FieldOffset(48)] public long KernelTime;
        [FieldOffset(56)] public ushort NameBytes;
        [FieldOffset(64)] public char* Name;
        [FieldOffset(80)] public nint Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IdName
    {
        public nint Id;
        public ushort Bytes, Room;
        public char* Name;
    }

    private readonly record struct Times(long Spent, long Memory, Program Program);

    // A process is its number and when it began: Windows gives a number out again.
    private sealed record Reading(long At, long Began, Dictionary<(nint Id, long Created), Times> Processes);

    private sealed record Program(string Key, string Image, string? Path);

    private readonly Lock _processes = new();
    private Dictionary<(nint Id, long Created), Program> _known = [];
    private readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private List<(string Device, string Drive)>? _drives;
    private byte[] _buffer = new byte[1 << 19];

    [LibraryImport("ntdll")]
    private static partial int NtQuerySystemInformation(int what, void* into, uint room, out uint needed);

    [LibraryImport("kernel32", EntryPoint = "QueryDosDeviceW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint QueryDosDevice(string drive, char* target, uint room);

    private Reading ReadAll()
    {
        lock (_processes)
        {
            long at, began;
            uint length;
            while (true)
            {
                int status;
                fixed (byte* into = _buffer)
                {
                    at = Stopwatch.GetTimestamp();
                    began = DateTime.UtcNow.ToFileTimeUtc();
                    status = NtQuerySystemInformation(ProcessInformation, into, (uint)_buffer.Length, out length);
                }

                if (status >= 0)
                {
                    break;
                }

                if (status != LengthMismatch || _buffer.Length >= 1 << 26)
                {
                    throw new InvalidOperationException($"The processes can't be read (status 0x{status:X8}).");
                }

                _buffer = new byte[Math.Max(_buffer.Length * 2, (int)length + 65536)];
            }

            var found = new Dictionary<(nint, long), Times>(512);
            var known = new Dictionary<(nint, long), Program>(512);
            fixed (byte* start = _buffer)
            {
                byte* end = start + Math.Min(length, (uint)_buffer.Length);
                for (byte* at1 = start; at1 + sizeof(Entry) <= end;)
                {
                    Entry* entry = (Entry*)at1;
                    // Number 0 is the processor doing nothing.
                    if (entry->Id != 0)
                    {
                        (nint, long) which = (entry->Id, entry->Created);
                        if (!_known.TryGetValue(which, out Program? program))
                        {
                            byte* name = (byte*)entry->Name;
                            string image = name >= start && name + entry->NameBytes <= end
                                ? new string(entry->Name, 0, entry->NameBytes / 2)
                                : "";
                            string? path = PathOf(entry->Id);
                            program = new Program(path ?? "?" + image, image.Length > 0 ? image : "System", path);
                        }

                        known[which] = program;
                        found[which] = new Times(entry->UserTime + entry->KernelTime, entry->PrivateWorkingSet, program);
                    }

                    if (entry->Next == 0)
                    {
                        break;
                    }

                    at1 += entry->Next;
                }
            }

            _known = known;
            return new Reading(at, began, found);
        }
    }

    /// <summary>The programs of a reading, each with what it used of all the cores since the one before.</summary>
    private List<AppLoad> AddUp(Reading? before, Reading now)
    {
        lock (_processes)
        {
            // Both in ticks of 100 ns, as the processor times are.
            double span = before == null ? 0 : Stopwatch.GetElapsedTime(before.At, now.At).Ticks * (double)Environment.ProcessorCount;
            var sums = new Dictionary<string, (Program Program, int Count, long Spent, long Memory)>(StringComparer.OrdinalIgnoreCase);
            foreach (var (which, times) in now.Processes)
            {
                Program program = times.Program;
                long spent = 0;
                if (before != null)
                {
                    // One that began in between has spent all it has since then.
                    spent = before.Processes.TryGetValue(which, out Times old) ? times.Spent - old.Spent
                        : which.Created >= before.Began ? times.Spent : 0;
                }

                sums.TryGetValue(program.Key, out var sum);
                sums[program.Key] = (program, sum.Count + 1, sum.Spent + Math.Max(0, spent), sum.Memory + times.Memory);
            }

            return [.. sums.Values.Select(sum => new AppLoad(
                sum.Program.Image, sum.Program.Path, sum.Count, span > 0 ? (float)(sum.Spent / span) : 0, sum.Memory))];
        }
    }

    // What the file calls itself, asked once for each file and only of those that are shown: asking every one
    // takes seconds the first time. Until then an app goes by the name of its file.
    private AppLoad Named(AppLoad app)
    {
        string key = app.Path ?? "?" + app.Name;
        lock (_processes)
        {
            return app with { Name = _names.TryGetValue(key, out string? known) ? known : _names[key] = NameOf(app.Name, app.Path) };
        }
    }

    private static string NameOf(string image, string? path)
    {
        string name = image.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? image[..^4] : image;
        if (path != null)
        {
            try
            {
                if (FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is { Length: > 0 } said)
                {
                    name = said;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // The file's own name will do.
            }
        }

        return name;
    }

    // The file of a process, also of one that may not be opened.
    private string? PathOf(nint id)
    {
        char* text = stackalloc char[1024];
        var ask = new IdName { Id = id, Room = 2048, Name = text };
        if (NtQuerySystemInformation(ProcessIdInformation, &ask, (uint)sizeof(IdName), out _) < 0 || ask.Bytes == 0)
        {
            return null;
        }

        var path = new string(text, 0, ask.Bytes / 2);
        if (path.StartsWith(@"\Device\Mup\", StringComparison.OrdinalIgnoreCase))
        {
            return @"\\" + path[12..];
        }

        foreach (var (device, drive) in _drives ??= Drives())
        {
            if (path.StartsWith(device, StringComparison.OrdinalIgnoreCase))
            {
                return drive + path[(device.Length - 1)..];
            }
        }

        return path;
    }

    private static List<(string Device, string Drive)> Drives()
    {
        var drives = new List<(string, string)>();
        char* target = stackalloc char[512];
        foreach (string root in Environment.GetLogicalDrives())
        {
            string drive = root.TrimEnd('\\');
            if (QueryDosDevice(drive, target, 512) != 0)
            {
                drives.Add((new string(target) + "\\", drive));
            }
        }

        return drives;
    }
}
