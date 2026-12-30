using System.Runtime.InteropServices;

namespace Meridian.Native;

[StructLayout(LayoutKind.Sequential)]
public struct RECT
{
    public int Left, Top, Right, Bottom;
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}

[StructLayout(LayoutKind.Sequential)]
public struct POINT
{
    public int X, Y;
}

[StructLayout(LayoutKind.Sequential)]
public struct WINDOWPOS
{
    public nint Hwnd, After;
    public int X, Y, Cx, Cy;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
public struct MSG
{
    public nint Hwnd;
    public uint Message;
    public nint WParam, LParam;
    public uint Time;
    public POINT Point;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct MONITORINFOEX
{
    public uint Size;
    public RECT Monitor, Work;
    public uint Flags;
    public fixed char Device[32];
}

[StructLayout(LayoutKind.Sequential)]
public struct WINDOWPLACEMENT
{
    public uint Length, Flags, ShowCmd;
    public POINT Min, Max;
    public RECT Normal;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct WNDCLASSEX
{
    public uint Size, Style;
    public delegate* unmanaged<nint, uint, nint, nint, nint> Proc;
    public int ClsExtra, WndExtra;
    public nint Instance, Icon, Cursor, Background;
    public char* MenuName;
    public char* ClassName;
    public nint IconSmall;
}

[StructLayout(LayoutKind.Sequential)]
public struct COPYDATASTRUCT
{
    public nint Data;
    public uint Size;
    public nint Pointer;
}

[StructLayout(LayoutKind.Sequential)]
public struct INPUT
{
    public uint Type;
    private readonly uint _pad;
    public ushort Key, Scan;
    public uint Flags, Time;
    public nuint Extra;
    private readonly ulong _tail;
}

[StructLayout(LayoutKind.Sequential)]
public struct KBDLLHOOKSTRUCT
{
    public uint Key, Scan, Flags, Time;
    public nuint Extra;
}

// dwmapi.h packs its structures to the byte.
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct THUMBNAIL
{
    public uint Flags;
    public RECT Destination, Source;
    public byte Opacity;
    public int Visible, ClientOnly;
}

[StructLayout(LayoutKind.Sequential)]
public struct SIZE
{
    public int Width, Height;
}

/// <summary>The Win32 calls the shell makes about windows, monitors and input.</summary>
public static unsafe partial class Win
{
    public const int GwlStyle = -16, GwlExStyle = -20;
    public const long ExTopMost = 0x8, ExTransparent = 0x20, ExToolWindow = 0x80, ExAppWindow = 0x40000, ExNoActivate = 0x08000000;
    public const uint SwpNoSize = 1, SwpNoMove = 2, SwpNoZOrder = 4, SwpNoActivate = 0x10, SwpFrameChanged = 0x20, SwpShow = 0x40, SwpHide = 0x80, SwpNoOwnerZOrder = 0x200;
    public const uint WmClose = 0x10, WmNcActivate = 0x86, WmMouseActivate = 0x21, WmWindowPosChanging = 0x46, WmCopyData = 0x4A, WmGetIcon = 0x7F, WmSysCommand = 0x112;
    public static readonly nint TopMost = -1;

    [LibraryImport("user32", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint FindWindowEx(nint parent, nint after, string? className, string? title);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindow(nint hwnd, int cmd);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindowAsync(nint hwnd, int cmd);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);

    [LibraryImport("user32", EntryPoint = "GetWindowLongPtrW")]
    public static partial nint GetWindowLong(nint hwnd, int index);

    [LibraryImport("user32", EntryPoint = "SetWindowLongPtrW")]
    public static partial nint SetWindowLong(nint hwnd, int index, nint value);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetWindowRect(nint hwnd, out RECT rect);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(nint hwnd);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(nint hwnd);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsIconic(nint hwnd);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsHungAppWindow(nint hwnd);

    [LibraryImport("user32")]
    public static partial nint GetForegroundWindow();

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint hwnd);

    [LibraryImport("user32")]
    public static partial nint GetWindow(nint hwnd, uint cmd);

    [LibraryImport("user32")]
    public static partial nint GetAncestor(nint hwnd, uint flags);

    [LibraryImport("user32")]
    public static partial nint GetLastActivePopup(nint hwnd);

    [LibraryImport("user32")]
    public static partial nint GetShellWindow();

    [LibraryImport("user32")]
    public static partial uint GetWindowThreadProcessId(nint hwnd, out uint process);

    [LibraryImport("user32", EntryPoint = "GetWindowTextW")]
    private static partial int GetWindowText(nint hwnd, char* text, int max);

    [LibraryImport("user32", EntryPoint = "GetClassNameW")]
    private static partial int GetClassName(nint hwnd, char* text, int max);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint data);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumDisplayMonitors(nint dc, nint clip, delegate* unmanaged<nint, nint, RECT*, nint, int> callback, nint data);

    [LibraryImport("user32", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetMonitorInfo(nint monitor, ref MONITORINFOEX info);

    [LibraryImport("user32")]
    public static partial nint MonitorFromWindow(nint hwnd, uint flags);

    [LibraryImport("user32")]
    public static partial nint MonitorFromPoint(POINT point, uint flags);

    [LibraryImport("shcore")]
    public static partial int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out POINT point);

    [LibraryImport("user32", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("user32", EntryPoint = "SendMessageW")]
    public static partial nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("user32", EntryPoint = "SendMessageTimeoutW")]
    public static partial nint SendMessageTimeout(nint hwnd, uint message, nint wParam, nint lParam, uint flags, uint timeout, out nint result);

    [LibraryImport("user32", EntryPoint = "SendNotifyMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SendNotifyMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("user32", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint RegisterWindowMessage(string name);

    [LibraryImport("user32", EntryPoint = "RegisterClassExW")]
    public static partial ushort RegisterClassEx(in WNDCLASSEX windowClass);

    [LibraryImport("user32", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateWindowEx(uint exStyle, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyWindow(nint hwnd);

    [LibraryImport("user32", EntryPoint = "DefWindowProcW")]
    public static partial nint DefWindowProc(nint hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("user32", EntryPoint = "GetMessageW")]
    public static partial int GetMessage(out MSG message, nint hwnd, uint min, uint max);

    [LibraryImport("user32", EntryPoint = "DispatchMessageW")]
    public static partial nint DispatchMessage(in MSG message);

    [LibraryImport("user32")]
    public static partial void PostQuitMessage(int code);

    [LibraryImport("user32", EntryPoint = "PostThreadMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostThreadMessage(uint thread, uint message, nint wParam, nint lParam);

    [LibraryImport("kernel32")]
    public static partial uint GetCurrentThreadId();

    [LibraryImport("kernel32", EntryPoint = "GetModuleHandleW")]
    public static partial nint GetModuleHandle(nint name);

    [LibraryImport("user32", EntryPoint = "SetWindowsHookExW")]
    public static partial nint SetWindowsHookEx(int kind, delegate* unmanaged<int, nint, nint, nint> proc, nint module, uint thread);

    [LibraryImport("user32")]
    public static partial nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnhookWindowsHookEx(nint hook);

    [LibraryImport("user32")]
    public static partial nint SetWinEventHook(uint min, uint max, nint module, delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void> proc, uint process, uint thread, uint flags);

    [LibraryImport("user32")]
    public static partial uint SendInput(uint count, INPUT* inputs, int size);

    [LibraryImport("user32")]
    public static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32")]
    public static partial nint WindowFromPoint(POINT at);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint info);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AllowSetForegroundWindow(uint process);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool LockWorkStation();

    [LibraryImport("user32")]
    public static partial int SetProcessDpiAwarenessContext(nint context);

    [LibraryImport("user32", EntryPoint = "LoadCursorW")]
    public static partial nint LoadCursor(nint instance, nint name);

    [LibraryImport("user32")]
    public static partial nint CopyIcon(nint icon);

    [LibraryImport("user32")]
    public static partial int DestroyIcon(nint icon);

    [LibraryImport("comctl32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowSubclass(nint hwnd, delegate* unmanaged<nint, uint, nint, nint, nuint, nuint, nint> proc, nuint id, nuint data);

    [LibraryImport("comctl32")]
    public static partial nint DefSubclassProc(nint hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("dwmapi")]
    public static partial int DwmGetWindowAttribute(nint hwnd, uint attribute, void* value, uint size);

    [LibraryImport("dwmapi")]
    public static partial int DwmSetWindowAttribute(nint hwnd, uint attribute, void* value, uint size);

    [LibraryImport("dwmapi")]
    public static partial int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);

    [LibraryImport("dwmapi")]
    public static partial int DwmUnregisterThumbnail(nint thumbnail);

    [LibraryImport("dwmapi")]
    public static partial int DwmUpdateThumbnailProperties(nint thumbnail, in THUMBNAIL properties);

    [LibraryImport("dwmapi")]
    public static partial int DwmQueryThumbnailSourceSize(nint thumbnail, out SIZE size);

    public static string TextOf(nint hwnd)
    {
        char* text = stackalloc char[512];
        int length = GetWindowText(hwnd, text, 512);
        return length > 0 ? new string(text, 0, length) : "";
    }

    public static string ClassOf(nint hwnd)
    {
        char* text = stackalloc char[256];
        int length = GetClassName(hwnd, text, 256);
        return length > 0 ? new string(text, 0, length) : "";
    }

    /// <summary>Whether DWM hides the window: on another virtual desktop, or a suspended store app.</summary>
    public static int CloakOf(nint hwnd)
    {
        int cloaked = 0;
        DwmGetWindowAttribute(hwnd, 14, &cloaked, 4);
        return cloaked;
    }

    /// <summary>Taps keys together: all down in order, then up in reverse.</summary>
    public static void Chord(params ReadOnlySpan<ushort> keys)
    {
        INPUT* inputs = stackalloc INPUT[keys.Length * 2];
        for (int i = 0; i < keys.Length; i++)
        {
            uint extended = keys[i] is 0x5B or 0x25 or 0x26 or 0x27 or 0x28 ? 1u : 0u;
            inputs[i] = new INPUT { Type = 1, Key = keys[i], Flags = extended, Extra = Mark };
            inputs[(keys.Length * 2) - 1 - i] = new INPUT { Type = 1, Key = keys[i], Flags = extended | 2, Extra = Mark };
        }

        SendInput((uint)(keys.Length * 2), inputs, sizeof(INPUT));
    }

    public static void Release(ushort key)
    {
        var input = new INPUT { Type = 1, Key = key, Flags = 3, Extra = Mark };
        SendInput(1, &input, sizeof(INPUT));
    }

    /// <summary>Marks the shell's own key events, so its keyboard hook lets them through.</summary>
    public const nuint Mark = 0x4D45_5249;
}
