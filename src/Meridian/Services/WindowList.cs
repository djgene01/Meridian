using System.Runtime.InteropServices;
using CushtyUI.Imaging;
using Meridian.Native;

namespace Meridian.Services;

/// <summary>An app window as a task bar shows it.</summary>
public sealed record TaskWindow(nint Handle, string Title, string? AppId, string? Path, nint Monitor, bool IsMinimized)
{
    /// <summary>What its windows are grouped by.</summary>
    public string Key => AppId ?? Path ?? "window:" + Handle;
}

public static unsafe partial class WindowList
{
    // What each window's app is doesn't change: asked once.
    private static readonly Dictionary<nint, (uint Process, string? AppId, string? Path)> s_known = [];

    [ThreadStatic]
    private static List<nint>? t_found;

    [LibraryImport("kernel32")]
    private static partial nint OpenProcess(uint access, int inherit, uint process);

    [LibraryImport("kernel32")]
    private static partial int CloseHandle(nint handle);

    [LibraryImport("kernel32", EntryPoint = "QueryFullProcessImageNameW")]
    private static partial int QueryFullProcessImageName(nint process, uint flags, char* name, ref uint size);

    [LibraryImport("kernel32")]
    private static partial int GetApplicationUserModelId(nint process, ref uint size, char* id);

    /// <summary>The windows on this virtual desktop that belong in a task bar, front to back.</summary>
    public static List<TaskWindow> Read()
    {
        t_found = [];
        Win.EnumWindows(&Each, 0);
        var windows = new List<TaskWindow>();
        foreach (nint hwnd in t_found)
        {
            if (!Belongs(hwnd))
            {
                continue;
            }

            string title = Win.TextOf(hwnd);
            if (title.Length == 0)
            {
                continue;
            }

            (string? id, string? path) = AppOf(hwnd);
            windows.Add(new TaskWindow(hwnd, title, id, path, Win.MonitorFromWindow(hwnd, 2), Win.IsIconic(hwnd)));
        }

        foreach (nint gone in s_known.Keys.Where(hwnd => !Win.IsWindow(hwnd)).ToList())
        {
            s_known.Remove(gone);
        }

        return windows;
    }

    [UnmanagedCallersOnly]
    private static int Each(nint hwnd, nint data)
    {
        t_found!.Add(hwnd);
        return 1;
    }

    private static bool Belongs(nint hwnd)
    {
        if (!Win.IsWindowVisible(hwnd))
        {
            return false;
        }

        long style = Win.GetWindowLong(hwnd, Win.GwlExStyle);
        bool forced = (style & Win.ExAppWindow) != 0;
        if (!forced && ((style & (Win.ExToolWindow | Win.ExNoActivate)) != 0 || Win.GetWindow(hwnd, 4) != 0))
        {
            return false;
        }

        if (Win.CloakOf(hwnd) != 0)
        {
            return false;
        }

        Win.GetWindowThreadProcessId(hwnd, out uint process);
        return process != Environment.ProcessId || (style & Win.ExToolWindow) == 0;
    }

    private static (string? Id, string? Path) AppOf(nint hwnd)
    {
        Win.GetWindowThreadProcessId(hwnd, out uint process);
        if (s_known.TryGetValue(hwnd, out var known) && known.Process == process)
        {
            return (known.AppId, known.Path);
        }

        string? id = Ole.WindowAppId(hwnd);
        string? path = null;
        nint handle = OpenProcess(0x1000, 0, process);
        if (handle != 0)
        {
            char* text = stackalloc char[1024];
            uint size = 1024;
            if (QueryFullProcessImageName(handle, 0, text, ref size) != 0)
            {
                path = new string(text, 0, (int)size);
            }

            size = 1024;
            if (id == null && GetApplicationUserModelId(handle, ref size, text) == 0 && size > 1)
            {
                id = new string(text, 0, (int)size - 1);
            }

            CloseHandle(handle);
        }

        if (id == null && path != null && path.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase))
        {
            id = "Microsoft.Windows.Explorer";
        }

        s_known[hwnd] = (process, id, path);
        return (id, path);
    }

    /// <summary>The window's own icon, for one whose app isn't in the Start list.</summary>
    public static ImageSource? IconOf(nint hwnd)
    {
        foreach (int kind in (ReadOnlySpan<int>)[1, 2, 0])
        {
            if (Win.SendMessageTimeout(hwnd, Win.WmGetIcon, kind, 0, 2, 100, out nint icon) != 0 && icon != 0)
            {
                return Pictures.OfIcon(icon);
            }
        }

        return null;
    }

    /// <summary>Brings a window to the front, restored if it was minimised.</summary>
    public static void Activate(nint hwnd)
    {
        if (Win.IsIconic(hwnd))
        {
            Win.ShowWindowAsync(hwnd, 9);
        }

        ForceForeground(Win.GetLastActivePopup(hwnd) is var popup && popup != 0 && Win.IsWindowVisible(popup) ? popup : hwnd);
    }

    /// <summary>Windows lets a process take the foreground only just after input to it: a harmless key counts.</summary>
    public static void ForceForeground(nint hwnd)
    {
        if (Win.GetForegroundWindow() == hwnd)
        {
            return;
        }

        if (!Win.SetForegroundWindow(hwnd) || Win.GetForegroundWindow() != hwnd)
        {
            Win.Chord(0xE8);
            Win.SetForegroundWindow(hwnd);
        }
    }

    public static void Minimize(nint hwnd) => Win.ShowWindowAsync(hwnd, 6);

    public static void Close(nint hwnd) => Win.PostMessage(hwnd, Win.WmSysCommand, 0xF060, 0);

    /// <summary>Puts a window over one of <see cref="Zones.All"/> on its monitor.</summary>
    public static void Arrange(nint hwnd, int part)
    {
        if (part == 0)
        {
            Win.ShowWindowAsync(hwnd, 3);
            ForceForeground(hwnd);
            return;
        }

        if (Monitors.Read(Win.MonitorFromWindow(hwnd, 2)) is not { } spot)
        {
            return;
        }

        Win.ShowWindow(hwnd, 9);
        // The frame Windows reports is wider than the one it draws, by an unseen border for resizing.
        RECT seen;
        Win.GetWindowRect(hwnd, out RECT whole);
        if (Win.DwmGetWindowAttribute(hwnd, 9, &seen, (uint)sizeof(RECT)) != 0)
        {
            seen = whole;
        }

        Zone zone = Zones.All[part];
        // Each edge is rounded by itself, so that neighbours meet without a gap.
        int left = spot.Work.Left + (int)MathF.Round(spot.Work.Width * zone.Left);
        int right = spot.Work.Left + (int)MathF.Round(spot.Work.Width * zone.Right);
        int top = spot.Work.Top + (int)MathF.Round(spot.Work.Height * zone.Top);
        int bottom = spot.Work.Top + (int)MathF.Round(spot.Work.Height * zone.Bottom);
        Win.SetWindowPos(
            hwnd,
            0,
            left - (seen.Left - whole.Left),
            top - (seen.Top - whole.Top),
            right - left + (whole.Width - seen.Width),
            bottom - top + (whole.Height - seen.Height),
            Win.SwpNoZOrder);
        ForceForeground(hwnd);
    }

    /// <summary>Whether the window in front covers a whole monitor, as a game or a full-screen video does.</summary>
    public static nint FullScreenMonitor()
    {
        nint hwnd = Win.GetForegroundWindow();
        if (hwnd == 0 || hwnd == Win.GetShellWindow() || Win.ClassOf(hwnd) is "WorkerW" or "Progman")
        {
            return 0;
        }

        Win.GetWindowThreadProcessId(hwnd, out uint process);
        nint monitor = Win.MonitorFromWindow(hwnd, 2);
        if (process == Environment.ProcessId || Win.IsIconic(hwnd) || Win.CloakOf(hwnd) != 0 || Monitors.Read(monitor) is not { } spot)
        {
            return 0;
        }

        Win.GetWindowRect(hwnd, out RECT rect);
        bool covers = rect.Left <= spot.Bounds.Left && rect.Top <= spot.Bounds.Top &&
            rect.Right >= spot.Bounds.Right && rect.Bottom >= spot.Bounds.Bottom;
        return covers ? monitor : 0;
    }
}
