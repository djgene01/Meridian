using System.Runtime.InteropServices;
using CushtyUI.Imaging;
using Meridian.Native;

namespace Meridian.Services;

/// <summary>An icon an app put in the notification area.</summary>
public sealed class TrayIcon
{
    public nint Owner { get; init; }

    public uint Id { get; init; }

    public Guid Guid { get; set; }

    public uint Callback { get; set; }

    public uint Version { get; set; }

    public bool Hidden { get; set; }

    public string Tip { get; set; } = "";

    public ImageSource? Icon { get; set; }

    /// <summary>One number for the element that shows it.</summary>
    public long Key { get; init; }
}

/// <summary>Stands in for the notification area. Apps send their icons to the first window of the task bar's class,
/// which is this one while the shell runs; each message goes on to Explorer, so its own list stays right for when the
/// shell ends. Lives on the watch thread.</summary>
public sealed unsafe class Tray(Shell shell)
{
    private const int Add = 0, Modify = 1, Delete = 2, SetVersion = 4;
    private const uint HasCallback = 1, HasIcon = 2, HasTip = 4, HasState = 8, HasGuid = 0x20;
    private readonly List<TrayIcon> _icons = [];
    private nint _window;
    private long _nextKey = 1;

    public void Start(nint window)
    {
        _window = window;
        Win.ChangeWindowMessageFilterEx(window, Win.WmCopyData, 1, 0);
        Raise();
        // Tells every app that there is a new task bar to put its icon in.
        Win.SendNotifyMessage(0xFFFF, Win.RegisterWindowMessage("TaskbarCreated"), 0, 0);
    }

    /// <summary>Stays the first of its class: Explorer puts its own back on top now and then.</summary>
    public void Raise() =>
        Win.SetWindowPos(_window, Win.TopMost, 0, 0, 0, 0, Win.SwpNoSize | Win.SwpNoMove | Win.SwpNoActivate);

    public nint OnCopyData(nint sender, nint data)
    {
        var copy = (COPYDATASTRUCT*)data;
        nint answer = 0;
        nint explorer = Taskbar.Find().FirstOrDefault();
        if (explorer != 0)
        {
            Win.SendMessageTimeout(explorer, Win.WmCopyData, sender, data, 2, 500, out answer);
        }

        if (copy->Data == 1 && copy->Size >= 8 + 24)
        {
            Take((byte*)copy->Pointer, (int)copy->Size);
            return 1;
        }

        return answer;
    }

    /// <summary>Drops the icons of apps that ended without taking them down.</summary>
    public void Sweep()
    {
        if (_icons.RemoveAll(icon => !Win.IsWindow(icon.Owner)) > 0)
        {
            Publish();
        }
    }

    private void Take(byte* data, int size)
    {
        // The handles in it are 32 bits wide whoever sends it.
        uint act = *(uint*)(data + 4);
        byte* nid = data + 8;
        int length = size - 8;
        nint owner = *(int*)(nid + 4);
        uint id = *(uint*)(nid + 8);
        uint flags = *(uint*)(nid + 12);
        Guid guid = (flags & HasGuid) != 0 && length >= 952 ? *(Guid*)(nid + 936) : Guid.Empty;
        TrayIcon? icon = _icons.Find(i => guid != Guid.Empty ? i.Guid == guid : i.Owner == owner && i.Id == id);
        switch (act)
        {
            case Delete when icon != null:
                _icons.Remove(icon);
                break;
            case SetVersion when icon != null && length >= 804:
                icon.Version = *(uint*)(nid + 800);
                return;
            case Add or Modify:
                if (icon == null)
                {
                    if (act == Modify && (flags & HasIcon) == 0)
                    {
                        return;
                    }

                    icon = new TrayIcon { Owner = owner, Id = id, Guid = guid, Key = _nextKey++ };
                    _icons.Add(icon);
                }

                if ((flags & HasCallback) != 0)
                {
                    icon.Callback = *(uint*)(nid + 16);
                }

                if ((flags & HasIcon) != 0 && *(int*)(nid + 20) is var handle and not 0)
                {
                    nint copy = Win.CopyIcon(handle);
                    icon.Icon = Pictures.OfIcon(copy) ?? icon.Icon;
                    Win.DestroyIcon(copy);
                }

                if ((flags & HasTip) != 0 && length >= 280)
                {
                    var tip = new ReadOnlySpan<char>(nid + 24, 128);
                    int end = tip.IndexOf('\0');
                    icon.Tip = new string(end < 0 ? tip : tip[..end]).Trim();
                }

                if ((flags & HasState) != 0 && length >= 288 && (*(uint*)(nid + 284) & 1) != 0)
                {
                    icon.Hidden = (*(uint*)(nid + 280) & 1) != 0;
                }

                break;
            default:
                return;
        }

        Publish();
    }

    private void Publish()
    {
        List<TrayIcon> shown = [.. _icons.Where(icon => !icon.Hidden && icon.Icon != null)];
        shell.OnUi(() => shell.TrayIcons = shown, desks: false);
    }

    /// <summary>Tells the icon's app that it was clicked, as Explorer would.</summary>
    public static void Click(TrayIcon icon, bool right, bool twice)
    {
        Win.GetWindowThreadProcessId(icon.Owner, out uint process);
        Win.AllowSetForegroundWindow(process);
        Win.GetCursorPos(out POINT at);
        if (right)
        {
            Send(icon, 0x204, at);
            Send(icon, 0x205, at);
            if (icon.Version >= 3)
            {
                Send(icon, 0x7B, at);
            }
        }
        else
        {
            Send(icon, twice ? 0x203u : 0x201u, at);
            Send(icon, 0x202, at);
            if (icon.Version >= 3)
            {
                Send(icon, 0x400, at);
            }
        }
    }

    private static void Send(TrayIcon icon, uint message, POINT at)
    {
        (nint wide, nint low) = icon.Version >= 4
            ? ((nint)(((at.Y & 0xFFFF) << 16) | (at.X & 0xFFFF)), (nint)(((icon.Id & 0xFFFF) << 16) | message))
            : ((nint)icon.Id, (nint)message);
        Win.SendNotifyMessage(icon.Owner, icon.Callback, wide, low);
    }
}
