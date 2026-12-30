using System.Runtime.InteropServices;
using Meridian.Native;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>Puts a wallpaper in a texture of its own. As one of the toolkit's images it would be copied into the page a
/// window keeps for all its pictures, which holds on to the old ones and grows to 64 MB twice over.</summary>
public sealed unsafe class BackdropView : IGpuSurface
{
    private const int Rows = 128;

    public void Draw(in GpuSurfaceFrame frame)
    {
        if (frame.Api != GpuSurfaceApi.D3D11 || frame.State is not Backdrop { Pixels: { } pixels } backdrop)
        {
            return;
        }

        (nint device, nint context, nint texture, _) = frame.D3D11;
        int width = frame.PixelWidth, height = frame.PixelHeight, dot = backdrop.Dot;

        // The picture goes over in strips through one small buffer. Handed over whole, the graphics driver makes a copy of
        // 32 MB for each wallpaper and never gives it back.
        TextureDesc desc;
        ((delegate* unmanaged[Stdcall]<nint, TextureDesc*, void>)Method(texture, 10))(texture, &desc);
        desc = new TextureDesc { Width = (uint)width, Height = Rows, MipLevels = 1, ArraySize = 1, Format = desc.Format, Samples = 1, Usage = 3, CpuAccess = 0x10000 };
        nint strip;
        int result = ((delegate* unmanaged[Stdcall]<nint, TextureDesc*, void*, nint*, int>)Method(device, 5))(device, &desc, null, &strip);
        if (result < 0)
        {
            Log.Write("Wallpaper", Marshal.GetExceptionForHR(result)!);
            return;
        }

        for (int top = 0; top < height; top += Rows)
        {
            int rows = Math.Min(Rows, height - top);
            Mapped mapped;
            result = ((delegate* unmanaged[Stdcall]<nint, nint, uint, int, uint, Mapped*, int>)Method(context, 14))(context, strip, 0, 2, 0, &mapped);
            if (result < 0)
            {
                Log.Write("Wallpaper", Marshal.GetExceptionForHR(result)!);
                break;
            }

            fixed (byte* from = pixels)
            {
                for (int y = 0; y < rows; y++)
                {
                    uint* row = (uint*)from + ((long)Math.Min((top + y) / dot, backdrop.High - 1) * backdrop.Wide);
                    uint* to = (uint*)(mapped.Data + ((long)y * mapped.RowPitch));
                    if (dot == 1 && backdrop.Wide == width)
                    {
                        new ReadOnlySpan<uint>(row, width).CopyTo(new Span<uint>(to, width));
                        continue;
                    }

                    // Its dots are larger than the screen's.
                    for (int x = 0; x < width; x++)
                    {
                        to[x] = row[Math.Min(x / dot, backdrop.Wide - 1)];
                    }
                }
            }

            ((delegate* unmanaged[Stdcall]<nint, nint, uint, void>)Method(context, 15))(context, strip, 0);
            Box box = new() { Right = (uint)width, Bottom = (uint)rows, Back = 1 };
            ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, uint, nint, uint, Box*, void>)Method(context, 46))(
                context, texture, 0, 0, (uint)top, 0, strip, 0, &box);
        }

        ((delegate* unmanaged[Stdcall]<nint, uint>)Method(strip, 2))(strip);
    }

    public void Dispose()
    {
    }

    private static void* Method(nint of, int which) => (*(void***)of)[which];

    private struct TextureDesc
    {
        public uint Width, Height, MipLevels, ArraySize, Format, Samples, Quality, Usage, BindFlags, CpuAccess, Misc;
    }

    private struct Mapped
    {
        public byte* Data;
        public uint RowPitch, DepthPitch;
    }

    private struct Box
    {
        public uint Left, Top, Front, Right, Bottom, Back;
    }
}
