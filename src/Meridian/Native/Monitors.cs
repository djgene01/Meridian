using System.Runtime.InteropServices;

namespace Meridian.Native;

public sealed record MonitorSpot(nint Handle, string Device, RECT Bounds, RECT Work, bool IsPrimary, float Scale)
{
    /// <summary>What is reserved along the bottom, in physical pixels.</summary>
    public int BottomStrip => Bounds.Bottom - Work.Bottom;
}

public static unsafe class Monitors
{
    [ThreadStatic]
    private static List<nint>? t_found;

    public static List<MonitorSpot> All()
    {
        t_found = [];
        Win.EnumDisplayMonitors(0, 0, &Each, 0);
        var spots = new List<MonitorSpot>();
        foreach (nint handle in t_found)
        {
            if (Read(handle) is { } spot)
            {
                spots.Add(spot);
            }
        }

        spots.Sort((a, b) => a.IsPrimary != b.IsPrimary ? (a.IsPrimary ? -1 : 1) : a.Bounds.Left.CompareTo(b.Bounds.Left));
        return spots;
    }

    public static MonitorSpot? Read(nint handle)
    {
        var info = new MONITORINFOEX { Size = (uint)sizeof(MONITORINFOEX) };
        if (!Win.GetMonitorInfo(handle, ref info))
        {
            return null;
        }

        Win.GetDpiForMonitor(handle, 0, out uint dpi, out _);
        return new MonitorSpot(handle, new string(info.Device), info.Monitor, info.Work, (info.Flags & 1) != 0, Math.Max(dpi, 96) / 96f);
    }

    [UnmanagedCallersOnly]
    private static int Each(nint monitor, nint dc, RECT* rect, nint data)
    {
        t_found!.Add(monitor);
        return 1;
    }
}
