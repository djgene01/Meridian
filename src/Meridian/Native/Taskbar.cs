namespace Meridian.Native;

/// <summary>Hides Explorer's taskbars while the shell runs, and shows them again. Explorer keeps the strip of screen
/// they reserve, so maximised windows go on stopping above it, and no Windows setting is changed.</summary>
public static class Taskbar
{
    private const int Hide = 0, ShowNoActivate = 8;

    public static void SetHidden(bool hidden)
    {
        foreach (nint bar in Find())
        {
            if (Win.IsWindowVisible(bar) == hidden)
            {
                Win.ShowWindowAsync(bar, hidden ? Hide : ShowNoActivate);
            }
        }
    }

    /// <summary>Shows them again unless a shell is running, which then has them hidden on purpose. The mutex is the
    /// one a shell holds for as long as it lives; one ended by force leaves it abandoned, or gone.</summary>
    public static void RestoreIfNoShell()
    {
        using var only = new Mutex(false, @"Local\Meridian.Shell");
        try
        {
            if (!only.WaitOne(0))
            {
                return;
            }
        }
        catch (AbandonedMutexException)
        {
            // Ended by force; it is ours now.
        }

        SetHidden(false);
        only.ReleaseMutex();
    }

    /// <summary>Explorer's own bars: a tray window of the shell's has the same class name.</summary>
    public static List<nint> Find()
    {
        var found = new List<nint>();
        foreach (string name in (ReadOnlySpan<string>)["Shell_TrayWnd", "Shell_SecondaryTrayWnd"])
        {
            nint hwnd = 0;
            while ((hwnd = Win.FindWindowEx(0, hwnd, name, null)) != 0)
            {
                Win.GetWindowThreadProcessId(hwnd, out uint process);
                if (process != Environment.ProcessId)
                {
                    found.Add(hwnd);
                }
            }
        }

        return found;
    }
}
