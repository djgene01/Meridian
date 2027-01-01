using System.Runtime.InteropServices;
using Meridian.Native;
using Microsoft.Win32;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;

namespace Meridian.Services;

public sealed record NetworkState(bool IsConnected, bool IsWireless, string Name, int Bars)
{
    public static readonly NetworkState None = new(false, false, "", 0);
}

public sealed record BatteryState(bool HasBattery, float Level, bool IsCharging, int MinutesLeft)
{
    public static readonly BatteryState None = new(false, 1, false, -1);
}

/// <summary>Null: this computer has no such radio.</summary>
public sealed record RadioStates(bool? Wifi, bool? Bluetooth)
{
    public static readonly RadioStates None = new(null, null);
}

/// <summary>Power, radios, screen brightness, Windows' light and dark mode, and signing out.</summary>
public static unsafe partial class Machine
{
    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte Line, Flag, Percent, Saver;
        public int Seconds, Full;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PHYSICAL_MONITOR
    {
        public nint Handle;
        public fixed char Description[128];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAY_BRIGHTNESS
    {
        public byte Policy, Mains, Battery;
    }

    [LibraryImport("kernel32")]
    private static partial int GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    [LibraryImport("kernel32")]
    private static partial uint SetThreadExecutionState(uint state);

    [LibraryImport("powrprof")]
    private static partial int SetSuspendState(int hibernate, int force, int noWake);

    [LibraryImport("dxva2")]
    private static partial int GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out uint count);

    [LibraryImport("dxva2")]
    private static partial int GetPhysicalMonitorsFromHMONITOR(nint monitor, uint count, PHYSICAL_MONITOR* monitors);

    [LibraryImport("dxva2")]
    private static partial int DestroyPhysicalMonitor(nint monitor);

    [LibraryImport("dxva2")]
    private static partial int GetMonitorBrightness(nint monitor, out uint least, out uint now, out uint most);

    [LibraryImport("dxva2")]
    private static partial int SetMonitorBrightness(nint monitor, uint value);

    [LibraryImport("kernel32", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateFile(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);

    [LibraryImport("kernel32")]
    private static partial int DeviceIoControl(nint device, uint code, void* input, uint inputSize, void* output, uint outputSize, out uint returned, nint overlapped);

    [LibraryImport("kernel32")]
    private static partial int CloseHandle(nint handle);

    public static BatteryState ReadBattery()
    {
        // Flag 128: no battery; 255: not known.
        return GetSystemPowerStatus(out SYSTEM_POWER_STATUS status) == 0 || status.Flag >= 128 || status.Percent > 100
            ? BatteryState.None
            : new BatteryState(true, status.Percent / 100f, status.Line == 1, status.Seconds < 0 ? -1 : status.Seconds / 60);
    }

    public static NetworkState ReadNetwork()
    {
        try
        {
            ConnectionProfile? profile = NetworkInformation.GetInternetConnectionProfile();
            return profile == null
                ? NetworkState.None
                : new NetworkState(true, profile.IsWlanConnectionProfile, profile.ProfileName, profile.GetSignalBars() ?? 0);
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException)
        {
            return NetworkState.None;
        }
    }

}

public static partial class Machine
{
    public static async Task<RadioStates> ReadRadios()
    {
        bool? wifi = null, bluetooth = null;
        try
        {
            foreach (Radio radio in await Radio.GetRadiosAsync())
            {
                bool on = radio.State == RadioState.On;
                if (radio.Kind == RadioKind.WiFi)
                {
                    wifi = on;
                }
                else if (radio.Kind == RadioKind.Bluetooth)
                {
                    bluetooth = on;
                }
            }
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException)
        {
            // Not allowed to ask: shown as having none.
        }

        return new RadioStates(wifi, bluetooth);
    }

    public static async Task<bool> SetRadio(RadioKind kind, bool on)
    {
        try
        {
            foreach (Radio radio in await Radio.GetRadiosAsync())
            {
                if (radio.Kind == kind)
                {
                    return await radio.SetStateAsync(on ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed;
                }
            }
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException)
        {
        }

        return false;
    }
}

public static unsafe partial class Machine
{
    /// <summary>The brightness of the built-in panel, else of the first monitor that answers over its cable; null when
    /// none does. Slow: a monitor takes tens of milliseconds to answer.</summary>
    public static float? ReadBrightness()
    {
        nint panel = CreateFile(@"\\.\LCD", 0xC0000000, 3, 0, 3, 0, 0);
        if (panel != -1)
        {
            DISPLAY_BRIGHTNESS brightness;
            int read = DeviceIoControl(panel, 0x230498, null, 0, &brightness, (uint)sizeof(DISPLAY_BRIGHTNESS), out uint size, 0);
            CloseHandle(panel);
            if (read != 0 && size >= 3)
            {
                return (brightness.Policy == 2 ? brightness.Battery : brightness.Mains) / 100f;
            }
        }

        float? found = null;
        EachMonitor(monitor =>
        {
            if (found == null && GetMonitorBrightness(monitor, out uint least, out uint now, out uint most) != 0 && most > least)
            {
                found = (now - least) / (float)(most - least);
            }
        });
        return found;
    }

    /// <summary>Sets the panel and every monitor that takes it.</summary>
    public static void SetBrightness(float level)
    {
        level = Math.Clamp(level, 0, 1);
        nint panel = CreateFile(@"\\.\LCD", 0xC0000000, 3, 0, 3, 0, 0);
        if (panel != -1)
        {
            byte percent = (byte)MathF.Round(level * 100);
            var brightness = new DISPLAY_BRIGHTNESS { Policy = 3, Mains = percent, Battery = percent };
            DeviceIoControl(panel, 0x23049C, &brightness, (uint)sizeof(DISPLAY_BRIGHTNESS), null, 0, out _, 0);
            CloseHandle(panel);
        }

        EachMonitor(monitor =>
        {
            if (GetMonitorBrightness(monitor, out uint least, out _, out uint most) != 0 && most > least)
            {
                SetMonitorBrightness(monitor, least + (uint)MathF.Round(level * (most - least)));
            }
        });
    }

    private static void EachMonitor(Action<nint> action)
    {
        PHYSICAL_MONITOR* monitors = stackalloc PHYSICAL_MONITOR[8];
        foreach (MonitorSpot spot in Monitors.All())
        {
            if (GetNumberOfPhysicalMonitorsFromHMONITOR(spot.Handle, out uint count) == 0 || count is 0 or > 8)
            {
                continue;
            }

            if (GetPhysicalMonitorsFromHMONITOR(spot.Handle, count, monitors) == 0)
            {
                continue;
            }

            for (uint i = 0; i < count; i++)
            {
                action(monitors[i].Handle);
                DestroyPhysicalMonitor(monitors[i].Handle);
            }
        }
    }

    public static bool IsDarkMode()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Personalize);
        return key?.GetValue("AppsUseLightTheme") is 0;
    }

    /// <summary>Switches Windows itself between light and dark, as its Settings do.</summary>
    public static void SetDarkMode(bool dark)
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Personalize))
        {
            key.SetValue("AppsUseLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
            key.SetValue("SystemUsesLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
        }

        fixed (char* name = "ImmersiveColorSet")
        {
            Win.SendMessageTimeout(0xFFFF, 0x1A, 0, (nint)name, 2, 200, out _);
        }
    }

    /// <summary>Whether this copy opens at sign-in; another copy, such as an earlier version, does not count.</summary>
    public static bool StartsWithWindows(string name = "Meridian")
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(name) is string path && path.Trim('"').Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);
    }

    public static void SetStartsWithWindows(bool on, string name = "Meridian")
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on)
        {
            key.SetValue(name, $"\"{Environment.ProcessPath}\"");
        }
        else
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }
    }

    /// <summary>Keeps the screen and the computer awake, for as long as the calling thread lives or until told not to.</summary>
    public static void KeepAwake(bool on) => SetThreadExecutionState(on ? 0x80000003 : 0x80000000);

    /// <summary>One of the alarms that come with Windows, once.</summary>
    public static void PlayAlarm()
    {
        const uint Async = 1, NoDefault = 2, FromFile = 0x20000;
        string sound = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Alarm01.wav");
        if (!PlaySound(sound, 0, Async | NoDefault | FromFile))
        {
            MessageBeep(0x40);
        }
    }

    [LibraryImport("winmm", EntryPoint = "PlaySoundW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(string sound, nint module, uint how);

    [LibraryImport("user32")]
    private static partial int MessageBeep(uint kind);

    public static void Lock() => Win.LockWorkStation();

    public static void Sleep() => ThreadPool.QueueUserWorkItem(_ => SetSuspendState(0, 0, 0));

    public static void SignOut() => Shutdown("/l");

    public static void Restart() => Shutdown("/r /t 0");

    public static void ShutDown() => Shutdown("/s /hybrid /t 0");

    private static void Shutdown(string arguments)
    {
        var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        };
        System.Diagnostics.Process.Start(start)?.Dispose();
    }
}
