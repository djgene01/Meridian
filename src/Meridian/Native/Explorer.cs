using System.Runtime.InteropServices;
using Meridian.Services;

namespace Meridian.Native;

/// <summary>What Windows' own Explorer does for the desktop: moving files with its questions and its Recycle Bin, the
/// clipboard's files, and where its icons stand.</summary>
public static unsafe partial class Explorer
{
    private const uint Move = 1, Copy = 2, Delete = 3, Rename = 4;
    private const ushort RenameOnCollision = 0x8, NoConfirmation = 0x10, AllowUndo = 0x40, NoMakeFolderQuestion = 0x200, WarnWhenGone = 0x4000;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileWork
    {
        public nint Window;
        public uint What;
        public char* From;
        public char* To;
        public ushort Flags;
        public int WasStopped;
        public nint Names;
        public char* Title;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShellRun
    {
        public int Size;
        public uint Mask;
        public nint Window;
        public char* Verb;
        public char* File;
        public char* Parameters;
        public char* Directory;
        public int Show;
        public nint Instance;
        public nint IdList;
        public char* Class;
        public nint ClassKey;
        public uint HotKey;
        public nint Icon;
        public nint Process;
    }

    /// <summary>To the Recycle Bin. Windows asks first where a file would be gone for good.</summary>
    public static void Recycle(IEnumerable<string> paths) => Work(Delete, paths, null, AllowUndo | NoConfirmation | WarnWhenGone);

    /// <summary>Into a folder. Windows asks where something there has the same name.</summary>
    public static void Bring(IReadOnlyList<string> paths, string folder, bool moves)
    {
        // A copy beside the original gets a name of its own.
        bool isSame = paths.All(path => string.Equals(Path.GetDirectoryName(path), folder, StringComparison.OrdinalIgnoreCase));
        if (!isSame || !moves)
        {
            Work(moves ? Move : Copy, paths, folder, (ushort)(AllowUndo | NoMakeFolderQuestion | (isSame ? RenameOnCollision : 0)));
        }
    }

    public static void Name(string path, string newPath) => Work(Rename, [path], newPath, AllowUndo | NoConfirmation);

    private static void Work(uint what, IEnumerable<string> from, string? to, ushort flags) => Apart(() =>
    {
        // Each name ends with a null, and the list with another.
        string all = string.Concat(from.Select(static path => path + '\0')) + '\0';
        string? target = to == null ? null : to + "\0\0";
        fixed (char* first = all)
        fixed (char* second = target)
        {
            var work = new FileWork { What = what, From = first, To = second, Flags = flags };
            int error = SHFileOperation(ref work);
            if (error != 0 && work.WasStopped == 0)
            {
                Log.Write("Desktop", new IOException($"Windows answered {error} to file work {what}"));
            }
        }
    });

    /// <summary>The sheet Windows shows about a file.</summary>
    public static void ShowProperties(string path) => Apart(() =>
    {
        fixed (char* verb = "properties")
        fixed (char* file = path)
        {
            // By its item, so that the shell's own places have one too.
            var run = new ShellRun { Size = sizeof(ShellRun), Mask = 0x0C, Verb = verb, File = file, Show = 1 };
            ShellExecuteEx(ref run);
        }

        // The sheet asks this thread about the file for as long as it is open.
        SetTimer(0, 0, 1000, 0);
        int quiet = 0;
        while (quiet < 3 && Win.GetMessage(out MSG message, 0, 0, 0) > 0)
        {
            Win.DispatchMessage(message);
            if (message.Hwnd == 0)
            {
                quiet = HasSheet() ? 0 : quiet + 1;
            }
        }
    });

    private static bool HasSheet()
    {
        nint window = 0;
        while ((window = Win.FindWindowEx(0, window, "#32770", null)) != 0)
        {
            Win.GetWindowThreadProcessId(window, out uint process);
            if (process == Environment.ProcessId && Win.IsWindowVisible(window))
            {
                return true;
            }
        }

        return false;
    }

    [LibraryImport("user32")]
    private static partial nuint SetTimer(nint window, nuint id, uint every, nint proc);

    /// <summary>Windows asks before it does.</summary>
    public static void EmptyBin() => Apart(static () => SHEmptyRecycleBin(0, 0, 0));

    // Explorer's calls want a thread to themselves of the kind that windows live on.
    private static void Apart(Action act)
    {
        var thread = new Thread(() =>
        {
            try
            {
                act();
            }
            catch (Exception error)
            {
                Log.Write("Explorer", error);
            }
        }) { IsBackground = true, Name = "Explorer" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    // ---- The clipboard ---------------------------------------------------------------------------------------------

    /// <summary>Puts files on the clipboard as Explorer does, to be copied or moved where they are pasted.</summary>
    public static bool Hold(nint window, IReadOnlyList<string> paths, bool cuts)
    {
        if (OpenClipboard(window) == 0)
        {
            return false;
        }

        try
        {
            EmptyClipboard();
            string all = string.Concat(paths.Select(static path => path + '\0')) + '\0';
            byte[] files = new byte[20 + (all.Length * 2)];
            files[0] = 20;
            files[16] = 1;
            MemoryMarshal.AsBytes(all.AsSpan()).CopyTo(files.AsSpan(20));
            Give(15, files);
            Give(RegisterClipboardFormat("Preferred DropEffect"), [(byte)(cuts ? 2 : 5), 0, 0, 0]);
            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static void Give(uint format, byte[] data)
    {
        nint memory = GlobalAlloc(2, (nuint)data.Length);
        data.CopyTo(new Span<byte>((void*)GlobalLock(memory), data.Length));
        GlobalUnlock(memory);
        // Once it is given, the memory is the clipboard's.
        if (SetClipboardData(format, memory) == 0)
        {
            GlobalFree(memory);
        }
    }

    /// <summary>Whether the files on the clipboard were cut, and so go from where they are.</summary>
    public static bool IsCut(nint window)
    {
        if (OpenClipboard(window) == 0)
        {
            return false;
        }

        try
        {
            nint memory = GetClipboardData(RegisterClipboardFormat("Preferred DropEffect"));
            if (memory == 0)
            {
                return false;
            }

            bool cuts = (*(byte*)GlobalLock(memory) & 2) != 0;
            GlobalUnlock(memory);
            return cuts;
        }
        finally
        {
            CloseClipboard();
        }
    }

    public static void EmptyHeld(nint window)
    {
        if (OpenClipboard(window) != 0)
        {
            EmptyClipboard();
            CloseClipboard();
        }
    }

    // ---- Where the icons stand -------------------------------------------------------------------------------------

    /// <summary>Where Explorer has each icon, in the screens' pixels, by its path. Empty when it can't be asked.</summary>
    public static Dictionary<string, POINT> IconPlaces()
    {
        Dictionary<string, POINT> places = new(StringComparer.OrdinalIgnoreCase);
        nint windows = 0, desktop = 0, browser = 0, shown = 0, view = 0, folder = 0;
        try
        {
            Guid shellWindows = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), windowsId = new("85CB6900-4D95-11CF-960C-0080C7F4EE85");
            if (CoCreateInstance(shellWindows, 0, 4, windowsId, out windows) < 0)
            {
                return places;
            }

            // The desktop's own window (8), and its object rather than only its handle (1).
            Variant here = new() { Kind = 3 }, nothing = default;
            int hwnd;
            nint found;
            if (((delegate* unmanaged<nint, Variant*, Variant*, int, int*, int, nint*, int>)Slot(windows, 15))(windows, &here, &nothing, 8, &hwnd, 1, &found) != 0)
            {
                return places;
            }

            desktop = found;
            Guid providerId = new("6D5140C1-7436-11CE-8034-00AA006009FA"), topBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");
            Guid browserId = new("000214E2-0000-0000-C000-000000000046"), viewId = new("CDE725B0-CCC9-4519-917E-325D72FAB4CE");
            Guid folderId = new("000214E6-0000-0000-C000-000000000046"), itemId = typeof(IShellItem2).GUID;
            if (Marshal.QueryInterface(desktop, providerId, out nint provider) < 0)
            {
                return places;
            }

            nint got = 0;
            int answer = ((delegate* unmanaged<nint, Guid*, Guid*, nint*, int>)Slot(provider, 3))(provider, &topBrowser, &browserId, &got);
            Marshal.Release(provider);
            browser = got;
            if (answer < 0 || ((delegate* unmanaged<nint, nint*, int>)Slot(browser, 15))(browser, &found) < 0)
            {
                return places;
            }

            shown = found;
            if (Marshal.QueryInterface(shown, viewId, out view) < 0
                || ((delegate* unmanaged<nint, Guid*, nint*, int>)Slot(view, 5))(view, &folderId, &found) < 0)
            {
                return places;
            }

            folder = found;
            int count;
            ((delegate* unmanaged<nint, uint, int*, int>)Slot(view, 7))(view, 2, &count);
            int left = GetSystemMetrics(76), top = GetSystemMetrics(77);
            for (int i = 0; i < count; i++)
            {
                nint list;
                if (((delegate* unmanaged<nint, int, nint*, int>)Slot(view, 6))(view, i, &list) < 0)
                {
                    continue;
                }

                POINT at;
                if (((delegate* unmanaged<nint, nint, POINT*, int>)Slot(view, 11))(view, list, &at) >= 0
                    && SHCreateItemWithParent(0, folder, list, itemId, out nint pointer) >= 0)
                {
                    IShellItem2? item = Ole.Take<IShellItem2>(pointer);
                    if (item != null && item.GetDisplayName(0x80028000, out nint name) >= 0 && Ole.TakeText(name) is { } path)
                    {
                        places[path] = new POINT { X = at.X + left, Y = at.Y + top };
                    }
                }

                Marshal.FreeCoTaskMem(list);
            }
        }
        finally
        {
            foreach (nint pointer in (ReadOnlySpan<nint>)[folder, view, shown, browser, desktop, windows])
            {
                if (pointer != 0)
                {
                    Marshal.Release(pointer);
                }
            }
        }

        return places;
    }

    private static nint Slot(nint pointer, int index) => (*(nint**)pointer)[index];

    [StructLayout(LayoutKind.Sequential)]
    private struct Variant
    {
        public ushort Kind;
        private readonly ushort _a, _b, _c;
        public nint Value;
        private readonly nint _more;
    }

    [LibraryImport("ole32")]
    private static partial int CoCreateInstance(in Guid type, nint outer, uint where, in Guid id, out nint pointer);

    [LibraryImport("shell32")]
    private static partial int SHCreateItemWithParent(nint parent, nint folder, nint child, in Guid id, out nint pointer);

    [LibraryImport("shell32", EntryPoint = "SHFileOperationW")]
    private static partial int SHFileOperation(ref FileWork work);

    [LibraryImport("shell32", EntryPoint = "ShellExecuteExW")]
    private static partial int ShellExecuteEx(ref ShellRun run);

    [LibraryImport("shell32", EntryPoint = "SHEmptyRecycleBinW")]
    private static partial int SHEmptyRecycleBin(nint window, nint root, uint flags);

    [LibraryImport("user32")]
    private static partial int GetSystemMetrics(int which);

    [LibraryImport("user32")]
    private static partial int OpenClipboard(nint window);

    [LibraryImport("user32")]
    private static partial int EmptyClipboard();

    [LibraryImport("user32")]
    private static partial int CloseClipboard();

    [LibraryImport("user32")]
    private static partial nint SetClipboardData(uint format, nint memory);

    [LibraryImport("user32")]
    private static partial nint GetClipboardData(uint format);

    [LibraryImport("user32", EntryPoint = "RegisterClipboardFormatW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormat(string name);

    [LibraryImport("kernel32")]
    private static partial nint GlobalAlloc(uint flags, nuint size);

    [LibraryImport("kernel32")]
    private static partial nint GlobalLock(nint memory);

    [LibraryImport("kernel32")]
    private static partial int GlobalUnlock(nint memory);

    [LibraryImport("kernel32")]
    private static partial nint GlobalFree(nint memory);
}
