using System.Diagnostics;
using CushtyUI.Hosting;
using Meridian;
using Meridian.Native;
using Meridian.Services;

// The guard: a second process that waits for the shell to end, however it ends, and gives the taskbar back.
if (args is ["--guard", var watched])
{
    // So that the installer's --quit knows not to end this one.
    using var mark = new EventWaitHandle(false, EventResetMode.ManualReset, Leaving.GuardMark(Environment.ProcessId));
    try
    {
        using Process shellProcess = Process.GetProcessById(int.Parse(watched, System.Globalization.CultureInfo.InvariantCulture));
        shellProcess.WaitForExit();
    }
    catch (ArgumentException)
    {
        // It has ended already.
    }

    Taskbar.RestoreIfNoShell();
    return 0;
}

// The installer, before it replaces or removes this copy.
if (args is ["--quit"] or ["--quit", "--uninstall"])
{
    return Leaving.Run(forGood: args.Length == 2);
}

// An agent on this computer speaks to this process, which speaks to the shell where it has to.
if (args is ["--mcp"])
{
    AgentServer.Run();
    return 0;
}

Shell.IsDry = Array.Exists(args, a => a is "--headless");
// Before the first look at the screens: they are told in pixels of this process's own kind.
Win.SetProcessDpiAwarenessContext(-4);
using var only = new Mutex(false, @"Local\Meridian.Shell");
if (!Shell.IsDry)
{
    try
    {
        if (!only.WaitOne(0))
        {
            return 0;
        }
    }
    catch (AbandonedMutexException)
    {
        // The last one was ended by force; this one takes over.
    }

    Process.Start(new ProcessStartInfo(
        Environment.ProcessPath!, ["--guard", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)])
    {
        UseShellExecute = false,
        CreateNoWindow = true,
    })?.Dispose();
}

AppDomain.CurrentDomain.UnhandledException += static (_, e) =>
{
    if (e.ExceptionObject is Exception error)
    {
        Log.Write("Shell", error);
    }

    if (!Shell.IsDry)
    {
        Taskbar.SetHidden(false);
    }
};

Ole.EnterMta();
var shell = new Shell();
MonitorSpot main = Monitors.All()[0];
try
{
    return DesktopHost.Run(shell.MakeAnchor(main), Shell.BarOptions(main), new DesktopOptions { AppId = "Meridian.Shell", LiveStats = false });
}
finally
{
    shell.Stop();
    Settings.Discard();
}
