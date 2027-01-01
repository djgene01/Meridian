using System.Diagnostics;
using Meridian.Native;

namespace Meridian.Services;

/// <summary>What the installer asks of the copy it installed, before replacing or removing it: end every process run
/// from this very file, and on removal drop the entry that opens it at sign-in. A copy in any other folder, and
/// whatever it runs, is left alone.</summary>
public static class Leaving
{
    /// <summary>The event a running shell waits on; it quits as from its own settings when this is set.</summary>
    public static string Signal(int process) => $@"Local\Meridian.Quit.{process.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>Held by a guard for as long as it lives, so that it is told apart from what may be ended.</summary>
    public static string GuardMark(int process) => $@"Local\Meridian.Guard.{process.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    private static bool IsGuard(int process)
    {
        if (!EventWaitHandle.TryOpenExisting(GuardMark(process), out EventWaitHandle? mark))
        {
            return false;
        }

        mark.Dispose();
        return true;
    }

    public static int Run(bool forGood)
    {
        string me = Environment.ProcessPath!;
        var others = new List<Process>();
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(me)))
        {
            if (process.Id != Environment.ProcessId && PathOf(process) is { } path && path.Equals(me, StringComparison.OrdinalIgnoreCase))
            {
                others.Add(process);
            }
            else
            {
                process.Dispose();
            }
        }

        // A guard is never ended from here: it ends by itself once its shell has, after giving the taskbar back.
        List<Process> guards = others.FindAll(p => IsGuard(p.Id));
        List<Process> rest = others.FindAll(p => !guards.Contains(p));

        // Asked first: a shell gives the taskbar back itself.
        var asked = new List<Process>();
        foreach (Process process in rest)
        {
            if (EventWaitHandle.TryOpenExisting(Signal(process.Id), out EventWaitHandle? signal))
            {
                using (signal)
                {
                    signal.Set();
                }

                asked.Add(process);
            }
        }

        // A shell that does not answer is ended, and its guard does the rest. So is what is left, such as an agent's
        // --mcp process.
        WaitFor(asked, 10000);
        asked.ForEach(End);
        WaitFor(rest, 3000);
        rest.ForEach(End);
        WaitFor(others, 10000);
        bool gone = others.TrueForAll(p => p.HasExited);
        others.ForEach(p => p.Dispose());

        // The last resort, should a guard have failed or been missing.
        if (others.Count > 0 || forGood)
        {
            Taskbar.RestoreIfNoShell();
        }

        // A test names another value, so that the person's own entry is never written over to try this.
        string entry = Environment.GetEnvironmentVariable("MERIDIAN_TEST_RUN_VALUE") is { Length: > 0 } named ? named : "Meridian";
        if (forGood && Machine.StartsWithWindows(entry))
        {
            Machine.SetStartsWithWindows(false, entry);
        }

        return gone ? 0 : 1;
    }

    private static string? PathOf(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Another person's, or it has just ended.
            return null;
        }
    }

    private static void WaitFor(List<Process> processes, int milliseconds)
    {
        var clock = Stopwatch.StartNew();
        foreach (Process process in processes)
        {
            process.WaitForExit((int)Math.Max(0, milliseconds - clock.ElapsedMilliseconds));
        }
    }

    private static void End(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill();
                process.WaitForExit(2000);
            }
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // It ended by itself, or may not be ended; the caller sees which.
        }
    }
}
