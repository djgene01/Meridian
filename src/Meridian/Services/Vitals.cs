using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Meridian.Services;

public sealed record ProcessLoad(string Name, float Cpu, long Memory);

public sealed record DriveUse(string Name, long Used, long Total);

/// <summary>How hard the computer is working: processor, memory, network, and what is using them.</summary>
public sealed unsafe partial class Vitals
{
    public const int History = 60;
    private long _idle, _kernel, _user, _received, _sent;
    private long _at;
    private readonly Dictionary<int, TimeSpan> _spent = [];
    private long _spentAt;

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint Length, Load;
        public ulong Total, Available, PageTotal, PageAvailable, VirtualTotal, VirtualAvailable, Extended;
    }

    [LibraryImport("kernel32")]
    private static partial int GetSystemTimes(out long idle, out long kernel, out long user);

    [LibraryImport("kernel32")]
    private static partial int GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);

    public sealed record Sample(float Cpu, long MemoryUsed, long MemoryTotal, float Down, float Up);

    /// <summary>Processor use since the last call, memory now, and bytes a second in and out.</summary>
    public Sample Read()
    {
        GetSystemTimes(out long idle, out long kernel, out long user);
        long total = kernel - _kernel + user - _user;
        float cpu = _kernel == 0 || total <= 0 ? 0 : Math.Clamp(1 - ((idle - _idle) / (float)total), 0, 1);
        (_idle, _kernel, _user) = (idle, kernel, user);

        var memory = new MEMORYSTATUSEX { Length = (uint)sizeof(MEMORYSTATUSEX) };
        GlobalMemoryStatusEx(ref memory);

        long received = 0, sent = 0;
        foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
        {
            // Only real cards: a virtual switch counts the same bytes again.
            if (network.OperationalStatus == OperationalStatus.Up &&
                network.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 &&
                network.GetIPProperties().GatewayAddresses.Count > 0)
            {
                IPInterfaceStatistics counts = network.GetIPStatistics();
                received += counts.BytesReceived;
                sent += counts.BytesSent;
            }
        }

        long now = Stopwatch.GetTimestamp();
        double seconds = _at == 0 ? 0 : Stopwatch.GetElapsedTime(_at, now).TotalSeconds;
        float down = seconds > 0 && received >= _received ? (float)((received - _received) / seconds) : 0;
        float up = seconds > 0 && sent >= _sent ? (float)((sent - _sent) / seconds) : 0;
        (_received, _sent, _at) = (received, sent, now);
        return new Sample(cpu, (long)(memory.Total - memory.Available), (long)memory.Total, down, up);
    }

    /// <summary>The processes using the most processor since the last call, the same program's added up.</summary>
    public List<ProcessLoad> ReadProcesses(int count)
    {
        long now = Stopwatch.GetTimestamp();
        double span = _spentAt == 0 ? 0 : Stopwatch.GetElapsedTime(_spentAt, now).TotalSeconds * Environment.ProcessorCount;
        var loads = new Dictionary<string, (float Cpu, long Memory)>();
        var spent = new Dictionary<int, TimeSpan>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id is 0 or 4)
                    {
                        continue;
                    }

                    TimeSpan time = process.TotalProcessorTime;
                    spent[process.Id] = time;
                    float cpu = span > 0 && _spent.TryGetValue(process.Id, out TimeSpan before)
                        ? (float)Math.Max(0, (time - before).TotalSeconds / span)
                        : 0;
                    loads.TryGetValue(process.ProcessName, out var sum);
                    loads[process.ProcessName] = (sum.Cpu + cpu, sum.Memory + process.WorkingSet64);
                }
                catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    // Another account's, or gone since the list was made.
                }
            }
        }

        _spent.Clear();
        foreach (var (id, time) in spent)
        {
            _spent[id] = time;
        }

        _spentAt = now;
        return loads
            .OrderByDescending(load => MathF.Round(load.Value.Cpu, 3)).ThenByDescending(load => load.Value.Memory)
            .Take(count)
            .Select(load => new ProcessLoad(load.Key, load.Value.Cpu, load.Value.Memory))
            .ToList();
    }

    public static List<DriveUse> ReadDrives()
    {
        var drives = new List<DriveUse>();
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                {
                    drives.Add(new DriveUse(drive.Name.TrimEnd('\\'), drive.TotalSize - drive.TotalFreeSpace, drive.TotalSize));
                }
            }
            catch (IOException)
            {
                // Taken out since it was listed.
            }
        }

        return drives;
    }
}
