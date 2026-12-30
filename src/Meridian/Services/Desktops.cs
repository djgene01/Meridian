using Meridian.Native;
using Microsoft.Win32;

namespace Meridian.Services;

public sealed record DesktopList(IReadOnlyList<string> Names, int Current);

/// <summary>Windows' virtual desktops: listed from where Explorer keeps them, switched with its own shortcuts.</summary>
public static class Desktops
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
    private const ushort Ctrl = 0x11, WinKey = 0x5B, Left = 0x25, Right = 0x27;

    public static DesktopList Read()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Key);
        if (key?.GetValue("VirtualDesktopIDs") is not byte[] ids || ids.Length < 16)
        {
            return new DesktopList(["Desktop 1"], 0);
        }

        Guid now = key.GetValue("CurrentVirtualDesktop") is byte[] { Length: 16 } current ? new Guid(current) : Guid.Empty;
        var names = new List<string>();
        int at = 0;
        for (int i = 0; i + 16 <= ids.Length; i += 16)
        {
            var id = new Guid(ids.AsSpan(i, 16));
            if (id == now)
            {
                at = names.Count;
            }

            using RegistryKey? desktop = key.OpenSubKey($"Desktops\\{id:B}");
            names.Add(desktop?.GetValue("Name") is string { Length: > 0 } name ? name : $"Desktop {names.Count + 1}");
        }

        return new DesktopList(names, at);
    }

    public static async Task Go(int from, int to)
    {
        for (int i = from; i != to; i += Math.Sign(to - from))
        {
            Win.Chord(WinKey, Ctrl, to > from ? Right : Left);
            await Task.Delay(60);
        }
    }

    /// <summary>Clears the desktop of windows, or brings them back.</summary>
    public static void ShowDesktop() => Win.Chord(WinKey, (ushort)'D');

    public static void Add() => Win.Chord(WinKey, Ctrl, (ushort)'D');

    public static void CloseCurrent() => Win.Chord(WinKey, Ctrl, 0x73);
}
