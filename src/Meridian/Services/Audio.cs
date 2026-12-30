using System.Runtime.InteropServices;
using Meridian.Native;

namespace Meridian.Services;

public sealed record AudioDevice(string Id, string Name);

public sealed record AudioSession(uint Process, string Name, float Level, bool Muted);

public sealed record AudioState(
    bool HasDevice,
    float Level,
    bool Muted,
    string DeviceId,
    bool HasMicrophone,
    bool MicrophoneMuted,
    IReadOnlyList<AudioDevice> Devices,
    IReadOnlyList<AudioSession> Sessions)
{
    public static readonly AudioState None = new(false, 0, false, "", false, false, [], []);
}

/// <summary>The sound devices, their volume and each app's. Called on the services' thread only.</summary>
public sealed class Audio
{
    private const string Endpoint = "5cdf2c82-841e-4546-9722-0cf74078229a";
    private const string Manager = "77aa99a0-1bd6-484f-8bc7-2c654c9a9b6f";
    private readonly IMMDeviceEnumerator? _devices = Ole.Create<IMMDeviceEnumerator>("bcde0395-e52f-467c-8e3d-c4579291692e");

    public AudioState Read(bool detailed, AudioState last)
    {
        if (_devices == null || _devices.GetDefaultAudioEndpoint(0, 1, out IMMDevice output) < 0)
        {
            return AudioState.None;
        }

        output.GetId(out nint idText);
        string id = Ole.TakeText(idText) ?? "";
        IAudioEndpointVolume? volume = output.Activate<IAudioEndpointVolume>(Endpoint);
        float level = 0;
        int muted = 0;
        volume?.GetMasterVolumeLevelScalar(out level);
        volume?.GetMute(out muted);
        int micMuted = 0;
        IAudioEndpointVolume? microphone = Microphone();
        microphone?.GetMute(out micMuted);
        return new AudioState(
            true,
            level,
            muted != 0,
            id,
            microphone != null,
            micMuted != 0,
            detailed ? ReadDevices() : last.Devices,
            detailed ? ReadSessions(output) : last.Sessions);
    }

    public void SetLevel(float level)
    {
        IAudioEndpointVolume? volume = Output();
        volume?.SetMasterVolumeLevelScalar(Math.Clamp(level, 0, 1), 0);
        if (level > 0)
        {
            volume?.SetMute(0, 0);
        }
    }

    public void SetMuted(bool muted) => Output()?.SetMute(muted ? 1 : 0, 0);

    public void SetMicrophoneMuted(bool muted) => Microphone()?.SetMute(muted ? 1 : 0, 0);

    public void SetDevice(string id)
    {
        IPolicyConfig? policy = Ole.Create<IPolicyConfig>("870af99c-171d-4f9e-af0d-e63df40c2bc9");
        // For apps, for media and for calls.
        for (int role = 0; role < 3; role++)
        {
            policy?.SetDefaultEndpoint(id, role);
        }
    }

    public void SetSession(uint process, float level)
    {
        if (_devices == null || _devices.GetDefaultAudioEndpoint(0, 1, out IMMDevice output) < 0)
        {
            return;
        }

        foreach (IAudioSessionControl2 session in Sessions(output))
        {
            if (session.GetProcessId(out uint owner) >= 0 && owner == process && session is ISimpleAudioVolume volume)
            {
                volume.SetMasterVolume(Math.Clamp(level, 0, 1), 0);
                volume.SetMute(0, 0);
            }
        }
    }

    private IAudioEndpointVolume? Output() =>
        _devices != null && _devices.GetDefaultAudioEndpoint(0, 1, out IMMDevice device) >= 0
            ? device.Activate<IAudioEndpointVolume>(Endpoint)
            : null;

    private IAudioEndpointVolume? Microphone() =>
        _devices != null && _devices.GetDefaultAudioEndpoint(1, 1, out IMMDevice device) >= 0
            ? device.Activate<IAudioEndpointVolume>(Endpoint)
            : null;

    private List<AudioDevice> ReadDevices()
    {
        var found = new List<AudioDevice>();
        if (_devices!.EnumAudioEndpoints(0, 1, out IMMDeviceCollection devices) < 0)
        {
            return found;
        }

        devices.GetCount(out uint count);
        for (uint i = 0; i < count; i++)
        {
            if (devices.Item(i, out IMMDevice device) >= 0 && device.GetId(out nint id) >= 0 &&
                device.OpenPropertyStore(0, out IPropertyStore store) >= 0)
            {
                found.Add(new AudioDevice(Ole.TakeText(id) ?? "", Ole.Text(store, Ole.DeviceName) ?? "Sound output"));
            }
        }

        return found;
    }

    private static IEnumerable<IAudioSessionControl2> Sessions(IMMDevice output)
    {
        IAudioSessionManager2? manager = output.Activate<IAudioSessionManager2>(Manager);
        if (manager == null || manager.GetSessionEnumerator(out IAudioSessionEnumerator sessions) < 0)
        {
            yield break;
        }

        sessions.GetCount(out int count);
        for (int i = 0; i < count; i++)
        {
            if (sessions.GetSession(i, out nint pointer) >= 0 && Ole.Take<IAudioSessionControl2>(pointer) is { } session)
            {
                yield return session;
            }
        }
    }

    private static List<AudioSession> ReadSessions(IMMDevice output)
    {
        var found = new List<AudioSession>();
        foreach (IAudioSessionControl2 session in Sessions(output))
        {
            // 2: over, its app gone or done with sound.
            if (session.GetState(out int state) < 0 || state == 2 || session is not ISimpleAudioVolume volume)
            {
                continue;
            }

            session.GetProcessId(out uint process);
            volume.GetMasterVolume(out float level);
            volume.GetMute(out int muted);
            string name = session.IsSystemSoundsSession() == 0 ? "System sounds" : NameOf(process);
            if (name.Length > 0 && !found.Exists(s => s.Name == name))
            {
                found.Add(new AudioSession(process, name, level, muted != 0));
            }
        }

        found.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return found;
    }

    private static string NameOf(uint process)
    {
        try
        {
            using var owner = System.Diagnostics.Process.GetProcessById((int)process);
            string? described = owner.MainModule?.FileVersionInfo.FileDescription;
            return string.IsNullOrWhiteSpace(described) ? owner.ProcessName : described;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return "";
        }
    }
}
