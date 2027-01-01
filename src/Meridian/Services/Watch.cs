using System.Runtime.InteropServices;
using Meridian.Native;

namespace Meridian.Services;

/// <summary>A thread with a hidden window that hears what Windows tells a shell: windows coming and going, the Windows
/// key, the screens changing, and the notification area's icons. It does nothing slow, as every key pressed anywhere
/// waits for it.</summary>
public sealed unsafe class Watch
{
    private const uint WmTimer = 0x113, WmDisplayChange = 0x7E, WmQuit = 0x12, WmDestroy = 2;
    private static Watch? s_watch;
    private readonly Shell _shell;
    private readonly Tray _tray;
    private readonly Thread _thread;
    private uint _threadId;
    private uint _hook;
    private readonly KeyRules _rules = new();

    public Watch(Shell shell)
    {
        _shell = shell;
        _tray = new Tray(shell);
        _thread = new Thread(Run) { IsBackground = true, Name = "Watch", Priority = ThreadPriority.AboveNormal };
    }

    public void Start()
    {
        s_watch = this;
        _thread.Start();
    }

    public void Stop()
    {
        Win.PostThreadMessage(_threadId, WmQuit, 0, 0);
        _thread.Join(1000);
    }

    private void Run()
    {
        _threadId = Win.GetCurrentThreadId();
        nint module = Win.GetModuleHandle(0);
        fixed (char* name = "Shell_TrayWnd")
        {
            var type = new WNDCLASSEX { Size = (uint)sizeof(WNDCLASSEX), Proc = &Proc, Instance = module, ClassName = name };
            Win.RegisterClassEx(type);
        }

        // Unseen, and off Alt+Tab: a tool window that never shows.
        nint window = Win.CreateWindowEx(
            (uint)(Win.ExToolWindow | Win.ExTopMost), "Shell_TrayWnd", "", 0x80000000, 0, 0, 0, 0, 0, 0, module, 0);
        _tray.Start(window);
        // Windows that flash for attention are only told to a shell hook.
        _hook = Win.RegisterWindowMessage("SHELLHOOK");
        RegisterShellHookWindow(window);
        SetTimer(window, 1, 1000, 0);
        nint keys = Win.SetWindowsHookEx(13, &Key, module, 0);
        nint[] events =
        [
            Listen(3, 3),           // the window in front
            Listen(0x16, 0x17),     // minimised, restored
            Listen(0x8000, 0x8003), // made, gone, shown, hidden
            Listen(0x800C, 0x800C), // renamed
            Listen(0x8017, 0x8018), // cloaked, as on changing desktop
        ];
        while (Win.GetMessage(out MSG message, 0, 0, 0) > 0)
        {
            Win.DispatchMessage(message);
        }

        Win.UnhookWindowsHookEx(keys);
        foreach (nint hook in events)
        {
            UnhookWinEvent(hook);
        }

        DeregisterShellHookWindow(window);
        Win.DestroyWindow(window);
    }

    private static nint Listen(uint from, uint to) => Win.SetWinEventHook(from, to, 0, &Happened, 0, 0, 0);

    [UnmanagedCallersOnly]
    private static nint Proc(nint hwnd, uint message, nint wParam, nint lParam)
    {
        Watch watch = s_watch!;
        try
        {
            if (message == watch._hook && message != 0)
            {
                // HSHELL_FLASH
                if (wParam == 0x8006)
                {
                    watch._shell.OnUi(() => watch._shell.Flashed(lParam));
                }

                return 0;
            }

            switch (message)
            {
                case Win.WmCopyData:
                    return watch._tray.OnCopyData(wParam, lParam);
                case WmDisplayChange:
                    watch._shell.OnUi(watch._shell.ScreensChanged);
                    break;
                case WmTimer:
                    watch._tray.Raise();
                    watch._tray.Sweep();
                    return 0;
            }
        }
        catch (Exception error)
        {
            Log.Write("Watch", error);
        }

        return Win.DefWindowProc(hwnd, message, wParam, lParam);
    }

    [UnmanagedCallersOnly]
    private static void Happened(nint hook, uint what, nint hwnd, int part, int child, uint thread, uint time)
    {
        if (part == 0 && child == 0 && hwnd != 0)
        {
            s_watch!._shell.WindowsChanged(what == 3);
        }
    }

    [UnmanagedCallersOnly]
    private static nint Key(int code, nint wParam, nint lParam)
    {
        var key = (KBDLLHOOKSTRUCT*)lParam;
        if (code == 0 && key->Extra != Win.Mark && s_watch!.Takes((uint)wParam, key->Key))
        {
            return 1;
        }

        return Win.CallNextHookEx(0, code, wParam, lParam);
    }

    private bool Takes(uint message, uint key)
    {
        Settings settings = _shell.Settings;
        var choices = new KeyChoices(
            settings.WinKeyOpensLauncher, settings.WinTabOpensOverview, _shell.HasDesk, settings.WinROpensRun);
        KeyVerdict verdict = _rules.Take(message, key, choices, static () => new KeysHeld(
            (Win.GetAsyncKeyState(0x5B) | Win.GetAsyncKeyState(0x5C)) < 0,
            Win.GetAsyncKeyState(0x11) < 0 || Win.GetAsyncKeyState(0x10) < 0 || Win.GetAsyncKeyState(0x12) < 0));
        Action? act = verdict.Asks switch
        {
            ShellKey.Launcher => _shell.ToggleLauncherHere,
            ShellKey.Overview => _shell.ToggleOverviewHere,
            ShellKey.Desktop => _shell.ShowDesktop,
            ShellKey.Run => _shell.ToggleRunHere,
            _ => null,
        };
        if (act != null)
        {
            _shell.OnUi(act);
        }

        if (verdict.Masks)
        {
            // Another key between its press and its release keeps Windows from opening Start.
            Win.Chord(0xE8);
            Win.Release((ushort)key);
        }

        return verdict.Takes;
    }

    [DllImport("user32")]
    private static extern nuint SetTimer(nint hwnd, nuint id, uint every, nint proc);

    [DllImport("user32")]
    private static extern int UnhookWinEvent(nint hook);

    [DllImport("user32")]
    private static extern int RegisterShellHookWindow(nint hwnd);

    [DllImport("user32")]
    private static extern int DeregisterShellHookWindow(nint hwnd);
}
