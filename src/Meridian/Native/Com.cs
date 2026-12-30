using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Meridian.Native;

[StructLayout(LayoutKind.Sequential)]
public struct PROPERTYKEY(Guid format, uint id)
{
    public Guid Format = format;
    public uint Id = id;
}

[StructLayout(LayoutKind.Sequential)]
public struct PROPVARIANT
{
    public ushort Type;
    private readonly ushort _r1, _r2, _r3;
    public nint Pointer;
    private readonly nint _tail;
}

[GeneratedComInterface, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
public partial interface IShellItem
{
    [PreserveSig] int BindToHandler(nint context, in Guid handler, in Guid iid, out nint result);
    [PreserveSig] int GetParent(out nint parent);
    [PreserveSig] int GetDisplayName(uint kind, out nint name);
    [PreserveSig] int GetAttributes(uint mask, out uint attributes);
    [PreserveSig] int Compare(nint other, uint hint, out int order);
}

[GeneratedComInterface, Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93")]
public partial interface IShellItem2 : IShellItem
{
    [PreserveSig] int GetPropertyStore(uint flags, in Guid iid, out nint store);
    [PreserveSig] int GetPropertyStoreWithCreateObject(uint flags, nint factory, in Guid iid, out nint store);
    [PreserveSig] int GetPropertyStoreForKeys(nint keys, uint count, uint flags, in Guid iid, out nint store);
    [PreserveSig] int Update(nint context);
    [PreserveSig] int GetProperty(in PROPERTYKEY key, out PROPVARIANT value);
    [PreserveSig] int GetCLSID(in PROPERTYKEY key, out Guid value);
    [PreserveSig] int GetFileTime(in PROPERTYKEY key, out long value);
    [PreserveSig] int GetInt32(in PROPERTYKEY key, out int value);
    [PreserveSig] int GetString(in PROPERTYKEY key, out nint value);
}

[GeneratedComInterface, Guid("70629033-e363-4a28-a567-0db78006e6d7")]
public partial interface IEnumShellItems
{
    [PreserveSig] int Next(uint count, out nint item, out uint fetched);
}

[GeneratedComInterface, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
public partial interface IShellItemImageFactory
{
    [PreserveSig] int GetImage(SIZE size, int flags, out nint bitmap);
}

[GeneratedComInterface, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
public partial interface IPropertyStore
{
    [PreserveSig] int GetCount(out uint count);
    [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
    [PreserveSig] int GetValue(in PROPERTYKEY key, out PROPVARIANT value);
}

[GeneratedComInterface, Guid("a95664d2-9614-4f35-a746-de8db63617e6")]
public partial interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int flow, uint states, out IMMDeviceCollection devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
}

[GeneratedComInterface, Guid("0bd7a1be-7a1a-44db-8397-cc5392387b5e")]
public partial interface IMMDeviceCollection
{
    [PreserveSig] int GetCount(out uint count);
    [PreserveSig] int Item(uint index, out IMMDevice device);
}

[GeneratedComInterface, Guid("d666063f-1587-4e43-81f1-b948e807363f")]
public partial interface IMMDevice
{
    [PreserveSig] int Activate(in Guid iid, uint context, nint parameters, out nint result);
    [PreserveSig] int OpenPropertyStore(uint access, out IPropertyStore store);
    [PreserveSig] int GetId(out nint id);
}

[GeneratedComInterface, Guid("5cdf2c82-841e-4546-9722-0cf74078229a")]
public partial interface IAudioEndpointVolume
{
    [PreserveSig] int RegisterControlChangeNotify(nint notify);
    [PreserveSig] int UnregisterControlChangeNotify(nint notify);
    [PreserveSig] int GetChannelCount(out uint count);
    [PreserveSig] int SetMasterVolumeLevel(float level, nint context);
    [PreserveSig] int SetMasterVolumeLevelScalar(float level, nint context);
    [PreserveSig] int GetMasterVolumeLevel(out float level);
    [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
    [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, nint context);
    [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, nint context);
    [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
    [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
    [PreserveSig] int SetMute(int mute, nint context);
    [PreserveSig] int GetMute(out int mute);
}

[GeneratedComInterface, Guid("77aa99a0-1bd6-484f-8bc7-2c654c9a9b6f")]
public partial interface IAudioSessionManager2
{
    [PreserveSig] int GetAudioSessionControl(nint session, uint flags, out nint control);
    [PreserveSig] int GetSimpleAudioVolume(nint session, uint flags, out nint volume);
    [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
}

[GeneratedComInterface, Guid("e2f5bb11-0570-40ca-acdd-3aa01277dee8")]
public partial interface IAudioSessionEnumerator
{
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int GetSession(int index, out nint session);
}

[GeneratedComInterface, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d")]
public partial interface IAudioSessionControl2
{
    [PreserveSig] int GetState(out int state);
    [PreserveSig] int GetDisplayName(out nint name);
    [PreserveSig] int SetDisplayName(nint name, nint context);
    [PreserveSig] int GetIconPath(out nint path);
    [PreserveSig] int SetIconPath(nint path, nint context);
    [PreserveSig] int GetGroupingParam(out Guid group);
    [PreserveSig] int SetGroupingParam(in Guid group, nint context);
    [PreserveSig] int RegisterAudioSessionNotification(nint events);
    [PreserveSig] int UnregisterAudioSessionNotification(nint events);
    [PreserveSig] int GetSessionIdentifier(out nint id);
    [PreserveSig] int GetSessionInstanceIdentifier(out nint id);
    [PreserveSig] int GetProcessId(out uint process);
    [PreserveSig] int IsSystemSoundsSession();
}

[GeneratedComInterface, Guid("87ce5498-68d6-44e5-9215-6da47ef883d8")]
public partial interface ISimpleAudioVolume
{
    [PreserveSig] int SetMasterVolume(float level, nint context);
    [PreserveSig] int GetMasterVolume(out float level);
    [PreserveSig] int SetMute(int mute, nint context);
    [PreserveSig] int GetMute(out int mute);
}

/// <summary>What Windows' own sound page calls to change the default device: there is no documented call for it.</summary>
[GeneratedComInterface, Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
public partial interface IPolicyConfig
{
    [PreserveSig] int GetMixFormat();
    [PreserveSig] int GetDeviceFormat();
    [PreserveSig] int ResetDeviceFormat();
    [PreserveSig] int SetDeviceFormat();
    [PreserveSig] int GetProcessingPeriod();
    [PreserveSig] int SetProcessingPeriod();
    [PreserveSig] int GetShareMode();
    [PreserveSig] int SetShareMode();
    [PreserveSig] int GetPropertyValue();
    [PreserveSig] int SetPropertyValue();
    [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
}

public static unsafe partial class Ole
{
    private static readonly StrategyBasedComWrappers s_wrappers = new();

    public static readonly PROPERTYKEY AppId = new(new Guid("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"), 5);
    public static readonly PROPERTYKEY LinkTarget = new(new Guid("b9b4b3fc-2b51-4a42-b5d8-324146afcf25"), 2);
    public static readonly PROPERTYKEY DeviceName = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);

    [LibraryImport("ole32")]
    private static partial int CoInitializeEx(nint reserved, uint mode);

    [LibraryImport("ole32")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint result);

    [LibraryImport("ole32")]
    private static partial int PropVariantClear(ref PROPVARIANT value);

    [LibraryImport("shell32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, nint context, in Guid iid, out nint item);

    [LibraryImport("shell32")]
    private static partial int SHGetPropertyStoreForWindow(nint hwnd, in Guid iid, out nint store);

    public static void EnterMta() => CoInitializeEx(0, 0);

    /// <summary>Wraps an interface pointer and lets go of the reference it came with.</summary>
    public static T? Take<T>(nint pointer)
        where T : class
    {
        if (pointer == 0)
        {
            return null;
        }

        object wrapped = s_wrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);
        Marshal.Release(pointer);
        return wrapped as T;
    }

    public static T? Create<T>(string clsid)
        where T : class
    {
        Guid unknown = new("00000000-0000-0000-c000-000000000046");
        return CoCreateInstance(new Guid(clsid), 0, 23, unknown, out nint result) < 0 ? null : Take<T>(result);
    }

    public static T? Activate<T>(this IMMDevice device, string iid)
        where T : class
    {
        return device.Activate(new Guid(iid), 23, 0, out nint result) < 0 ? null : Take<T>(result);
    }

    public static IShellItem2? Item(string path)
    {
        Guid iid = new("7e9fb0d3-919f-4307-ab2e-9b1860310c93");
        return SHCreateItemFromParsingName(path, 0, iid, out nint item) < 0 ? null : Take<IShellItem2>(item);
    }

    public static string? WindowAppId(nint hwnd)
    {
        Guid iid = new("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99");
        return SHGetPropertyStoreForWindow(hwnd, iid, out nint pointer) < 0 ? null : Text(Take<IPropertyStore>(pointer), AppId);
    }

    public static string? Text(IPropertyStore? store, in PROPERTYKEY key)
    {
        if (store == null || store.GetValue(key, out PROPVARIANT value) < 0)
        {
            return null;
        }

        string? text = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null;
        PropVariantClear(ref value);
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>Reads a string COM allocated, and frees it.</summary>
    public static string? TakeText(nint pointer)
    {
        if (pointer == 0)
        {
            return null;
        }

        string? text = Marshal.PtrToStringUni(pointer);
        Marshal.FreeCoTaskMem(pointer);
        return text;
    }
}
