using System.Runtime.InteropServices;
using CushtyUI.Imaging;

namespace Meridian.Native;

[StructLayout(LayoutKind.Sequential)]
public struct BITMAP
{
    public int Type, Width, Height, WidthBytes;
    public ushort Planes, BitsPixel;
    public nint Bits;
}

[StructLayout(LayoutKind.Sequential)]
public struct BITMAPINFOHEADER
{
    public uint Size;
    public int Width, Height;
    public ushort Planes, BitCount;
    public uint Compression, SizeImage;
    public int XPels, YPels;
    public uint Used, Important;
}

[StructLayout(LayoutKind.Sequential)]
public struct ICONINFO
{
    public int IsIcon;
    public uint HotX, HotY;
    public nint Mask, Color;
}

/// <summary>Windows' icons and bitmaps as pictures the toolkit draws.</summary>
public static unsafe partial class Pictures
{
    [LibraryImport("gdi32", EntryPoint = "GetObjectW")]
    private static partial int GetObject(nint handle, int size, void* data);

    [LibraryImport("gdi32")]
    private static partial int GetDIBits(nint dc, nint bitmap, uint start, uint lines, void* bits, BITMAPINFOHEADER* info, uint usage);

    [LibraryImport("gdi32")]
    private static partial int DeleteObject(nint handle);

    [LibraryImport("user32")]
    private static partial nint GetDC(nint hwnd);

    [LibraryImport("user32")]
    private static partial int ReleaseDC(nint hwnd, nint dc);

    [LibraryImport("user32")]
    private static partial int GetIconInfo(nint icon, out ICONINFO info);

    /// <summary>The icon Windows shows for a file or an app, from its shell path.</summary>
    public static ImageSource? OfItem(IShellItem2? item, int size)
    {
        if (item is not IShellItemImageFactory factory)
        {
            return null;
        }

        // Icon only: a thumbnail would make a picture file's icon the picture.
        if (factory.GetImage(new SIZE { Width = size, Height = size }, 0x4, out nint bitmap) < 0 || bitmap == 0)
        {
            return null;
        }

        try
        {
            return Read(bitmap, premultiplied: true) is var (pixels, width, height)
                ? ImageSource.FromPixels(width, height, pixels)
                : null;
        }
        finally
        {
            DeleteObject(bitmap);
        }
    }

    public static ImageSource? OfIcon(nint icon)
    {
        if (icon == 0 || GetIconInfo(icon, out ICONINFO info) == 0)
        {
            return null;
        }

        try
        {
            if (info.Color == 0 || Read(info.Color, premultiplied: false) is not var (pixels, width, height))
            {
                return null;
            }

            bool hasAlpha = false;
            for (int i = 3; i < pixels.Length && !hasAlpha; i += 4)
            {
                hasAlpha = pixels[i] != 0;
            }

            // An old icon has no alpha: its mask says what shows.
            if (!hasAlpha && Read(info.Mask, premultiplied: false) is var (mask, _, _))
            {
                for (int i = 0; i + 3 < pixels.Length && i < mask.Length; i += 4)
                {
                    pixels[i + 3] = (byte)(mask[i] == 0 ? 255 : 0);
                }
            }

            return ImageSource.FromPixels(width, height, pixels);
        }
        finally
        {
            DeleteObject(info.Color);
            DeleteObject(info.Mask);
        }
    }

    private static (byte[] Pixels, int Width, int Height)? Read(nint bitmap, bool premultiplied)
    {
        BITMAP shape;
        if (GetObject(bitmap, sizeof(BITMAP), &shape) == 0 || shape.Width <= 0 || shape.Height <= 0)
        {
            return null;
        }

        var header = new BITMAPINFOHEADER
        {
            Size = (uint)sizeof(BITMAPINFOHEADER),
            Width = shape.Width,
            Height = -shape.Height,
            Planes = 1,
            BitCount = 32,
        };
        byte[] pixels = new byte[shape.Width * shape.Height * 4];
        nint dc = GetDC(0);
        int lines;
        fixed (byte* bits = pixels)
        {
            lines = GetDIBits(dc, bitmap, 0, (uint)shape.Height, bits, &header, 0);
        }

        ReleaseDC(0, dc);
        if (lines == 0)
        {
            return null;
        }

        for (int i = 0; i < pixels.Length; i += 4)
        {
            int alpha = pixels[i + 3];
            (byte blue, byte green, byte red) = (pixels[i], pixels[i + 1], pixels[i + 2]);
            if (premultiplied && alpha is > 0 and < 255)
            {
                red = (byte)Math.Min(255, red * 255 / alpha);
                green = (byte)Math.Min(255, green * 255 / alpha);
                blue = (byte)Math.Min(255, blue * 255 / alpha);
            }

            (pixels[i], pixels[i + 1], pixels[i + 2]) = (red, green, blue);
        }

        return (pixels, shape.Width, shape.Height);
    }
}
