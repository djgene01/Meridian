using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;

namespace Meridian.Services;

public sealed record ProcessLoad(string Name, float Cpu, long Memory);

/// <summary>One program at one moment: every process of the same file added up.</summary>
public sealed record AppLoad(string Name, string? Path, int Processes, float Cpu, long Memory);

/// <summary>What ran, taken once so that it can be read. Each order is its own top of all the programs.</summary>
public sealed record Snapshot(DateTime Taken, float Cpu, long MemoryUsed, long MemoryTotal, int Apps, int Processes, AppLoad[] ByCpu, AppLoad[] ByMemory)
{
    public string AsText(bool byMemory)
    {
        AppLoad[] rows = byMemory ? ByMemory : ByCpu;
        var text = new StringBuilder();
        CultureInfo now = CultureInfo.CurrentCulture;
        text.AppendLine(now, $"Meridian summary, taken at {Taken:HH:mm:ss}");
        text.AppendLine(now, $"Processor {Cpu * 100:0}%, memory {MemoryUsed / 1073741824.0:0.0} of {MemoryTotal / 1073741824.0:0} GB, {Apps} apps in {Processes} processes");
        text.AppendLine(now, $"Top {rows.Length} by {(byMemory ? "memory" : "processor")}");
        int wide = rows.Length == 0 ? 0 : rows.Max(static row => row.Name.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            AppLoad row = rows[i];
            string many = row.Processes > 1 ? row.Processes.ToString(now) : "";
            text.AppendLine(now, $"{i + 1,2}. {row.Name.PadRight(wide)}  {many,4}  {row.Cpu * 100,5:0.0}%  {row.Memory / 1048576,7:N0} MB");
        }

        return text.ToString();
    }
}

public sealed record DriveUse(string Name, long Used, long Total);

/// <summary>How hard the computer is working: processor, memory, network, and what is using them.</summary>
public sealed unsafe partial class Vitals
{
    public const int History = 60;
    private long _idle, _kernel, _user, _received, _sent;
    private long _at;
    // The live list's last reading. A snapshot keeps its own, so neither disturbs the other.
    private Reading? _last;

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

    /// <summary>The programs using the most processor since the last call.</summary>
    public List<ProcessLoad> ReadProcesses(int count)
    {
        Reading now = ReadAll();
        List<AppLoad> all = AddUp(_last, now);
        _last = now;
        return [.. ByProcessor(all).Take(count).Select(Named).Select(static app => new ProcessLoad(app.Name, app.Cpu, app.Memory))];
    }

    private static (long Used, long Total) MemoryNow()
    {
        var memory = new MEMORYSTATUSEX { Length = (uint)sizeof(MEMORYSTATUSEX) };
        GlobalMemoryStatusEx(ref memory);
        return ((long)(memory.Total - memory.Available), (long)memory.Total);
    }

    // Rounded to what is shown, so that rows which read the same stand by memory.
    private static IEnumerable<AppLoad> ByProcessor(List<AppLoad> all) =>
        all.OrderByDescending(static app => MathF.Round(app.Cpu, 3)).ThenByDescending(static app => app.Memory);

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
