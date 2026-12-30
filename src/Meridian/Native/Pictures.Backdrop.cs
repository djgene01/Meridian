using CushtyUI.Imaging;
using Meridian.Services;
using Meridian.Ui;

namespace Meridian.Native;

/// <summary>What stands behind the icons on one screen: made once for its size, theme and picture.</summary>
/// <param name="Pixels">In RGBA; null for the theme's plain ground.</param>
/// <param name="Dot">How many of the screen's pixels each of these is wide and high.</param>
/// <param name="Problem">Why it isn't the picture asked for.</param>
public sealed record Backdrop(byte[]? Pixels, int Wide, int High, int Dot, string? Problem);

public static unsafe partial class Pictures
{
    /// <summary>Makes the wallpaper of a screen. Slow: not on the app's thread.</summary>
    /// <param name="path">A picture, or null for the drawing.</param>
    public static Backdrop MakeBackdrop(string? path, int drawing, WallpaperFit fit, bool inColours, Skin skin, Drawings.Paints paints, int width, int height, float scale)
    {
        if (path == null && drawing == Drawings.Plain)
        {
            return new Backdrop(null, 0, 0, 1, null);
        }

        bool dots = inColours && (skin.Pictures is PictureStyle.OneBit or PictureStyle.Few);
        int dot = dots ? Math.Max(2, (int)Math.Round(2 * scale)) : 1;
        int wide = (width + dot - 1) / dot, high = (height + dot - 1) / dot;
        byte[] pixels;
        if (path == null)
        {
            pixels = Drawings.Paint(drawing, paints, wide, high, scale / dot);
        }
        else
        {
            if (ReadPicture(path, out string? problem) is not { } picture)
            {
                return new Backdrop(null, 0, 0, 1, problem);
            }

            pixels = Fitted(picture, fit, paints.Ground, wide, high, dot);
        }

        if (dots)
        {
            Scatter(pixels, wide, high, skin);
        }
        else if (skin.Pictures == PictureStyle.Tinted && inColours && (path != null || drawing == Drawings.Hills))
        {
            Tint(pixels, wide, high, paints, scale);
        }

        return new Backdrop(pixels, wide, high, dot, null);
    }

    private static Raw? ReadPicture(string path, out string? problem)
    {
        try
        {
            byte[] data = File.ReadAllBytes(path);
            if (BuiltInDecoder.Instance.TryDecode(data, out int width, out int height, out byte[] pixels, out string? error))
            {
                problem = null;
                return Turned(new Raw(width, height, pixels), Orientation(data));
            }

            Log.Write("Wallpaper", new InvalidDataException(error));
            problem = "Meridian can't read this kind of picture. Choose a PNG, JPEG, WebP or BMP file.";
        }
        catch (FileNotFoundException)
        {
            problem = "The picture has been moved or deleted. Choose another one.";
        }
        catch (DirectoryNotFoundException)
        {
            problem = "The folder it was in is gone. Choose another picture.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            problem = "The picture can't be opened: " + error.Message;
        }

        return null;
    }

    /// <summary>Which way up a camera held it: 1 to 8, from the photo's EXIF notes; 1 when it says nothing.</summary>
    private static int Orientation(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
        {
            return 1;
        }

        for (int at = 2; at + 4 <= data.Length && data[at] == 0xFF && data[at + 1] != 0xDA;)
        {
            int length = (data[at + 2] << 8) | data[at + 3];
            ReadOnlySpan<byte> part = data.Slice(at + 4, Math.Clamp(length - 2, 0, data.Length - at - 4));
            if (data[at + 1] == 0xE1 && part.Length > 14 && part.StartsWith("Exif\0\0"u8))
            {
                ReadOnlySpan<byte> notes = part[6..];
                bool little = notes[0] == (byte)'I';
                int Two(ReadOnlySpan<byte> from, int i) => i + 2 > from.Length || i < 0 ? 0 : little ? from[i] | (from[i + 1] << 8) : (from[i] << 8) | from[i + 1];
                int first = little ? Two(notes, 4) : Two(notes, 6);
                int count = Two(notes, first);
                for (int i = 0; i < count; i++)
                {
                    int entry = first + 2 + (i * 12);
                    if (Two(notes, entry) == 0x112)
                    {
                        return Two(notes, entry + 8) is > 0 and < 9 and int turn ? turn : 1;
                    }
                }

                return 1;
            }

            at += 2 + Math.Max(2, length);
        }

        return 1;
    }

    private static Raw Turned(Raw raw, int orientation)
    {
        if (orientation == 1)
        {
            return raw;
        }

        bool swaps = orientation >= 5;
        int width = swaps ? raw.Height : raw.Width, height = swaps ? raw.Width : raw.Height;
        byte[] pixels = new byte[raw.Pixels.Length];
        Parallel.For(0, height, y =>
        {
            for (int x = 0; x < width; x++)
            {
                (int u, int v) = orientation switch
                {
                    2 => (raw.Width - 1 - x, y),
                    3 => (raw.Width - 1 - x, raw.Height - 1 - y),
                    4 => (x, raw.Height - 1 - y),
                    5 => (y, x),
                    6 => (y, raw.Height - 1 - x),
                    7 => (raw.Width - 1 - y, raw.Height - 1 - x),
                    _ => (raw.Width - 1 - y, x),
                };
                raw.Pixels.AsSpan(((v * raw.Width) + u) * 4, 4).CopyTo(pixels.AsSpan(((y * width) + x) * 4));
            }
        });
        return new Raw(width, height, pixels);
    }

    /// <summary>The picture laid on a screen of this size, on the ground where it doesn't reach.</summary>
    /// <param name="dot">How many of the screen's pixels each of these is wide.</param>
    private static byte[] Fitted(Raw raw, WallpaperFit fit, ColorF ground, int width, int height, int dot)
    {
        // How many of the picture's pixels go into one here.
        double stepX = (double)raw.Width / width, stepY = (double)raw.Height / height;
        (stepX, stepY) = fit switch
        {
            WallpaperFit.Fill => (Math.Min(stepX, stepY), Math.Min(stepX, stepY)),
            WallpaperFit.Fit => (Math.Max(stepX, stepY), Math.Max(stepX, stepY)),
            WallpaperFit.Stretch => (stepX, stepY),
            _ => (dot, dot),
        };
        bool tiles = fit == WallpaperFit.Tile;
        double left = tiles ? 0 : (raw.Width - (width * stepX)) / 2, top = tiles ? 0 : (raw.Height - (height * stepY)) / 2;
        byte[] pixels = new byte[width * height * 4];
        float groundR = ground.R * 255, groundG = ground.G * 255, groundB = ground.B * 255;
        Parallel.For(0, height, y =>
        {
            for (int x = 0; x < width; x++)
            {
                double fromX = left + (x * stepX), fromY = top + (y * stepY);
                if (tiles)
                {
                    (fromX, fromY) = (fromX % raw.Width, fromY % raw.Height);
                }

                float r = groundR, g = groundG, b = groundB;
                double middleX = fromX + (stepX / 2), middleY = fromY + (stepY / 2);
                if (middleX >= 0 && middleY >= 0 && middleX < raw.Width && middleY < raw.Height)
                {
                    (float red, float green, float blue, float alpha) = stepX > 1 || stepY > 1
                        ? Mean(raw, fromX, fromY, stepX, stepY)
                        : Between(raw, middleX - 0.5, middleY - 0.5);
                    (r, g, b) = (r + ((red - r) * alpha), g + ((green - g) * alpha), b + ((blue - b) * alpha));
                }

                int at = ((y * width) + x) * 4;
                (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = ((byte)(r + 0.5f), (byte)(g + 0.5f), (byte)(b + 0.5f), 255);
            }
        });
        return pixels;
    }

    private static (float R, float G, float B, float Alpha) Mean(Raw raw, double x, double y, double wide, double high)
    {
        int left = Math.Clamp((int)x, 0, raw.Width - 1), right = Math.Clamp((int)Math.Ceiling(x + wide), left + 1, raw.Width);
        int top = Math.Clamp((int)y, 0, raw.Height - 1), bottom = Math.Clamp((int)Math.Ceiling(y + high), top + 1, raw.Height);
        double r = 0, g = 0, b = 0, a = 0, all = 0;
        for (int v = top; v < bottom; v++)
        {
            // A pixel only partly under this one counts for that part.
            double partY = Math.Max(0.001, Math.Min(v + 1, y + high) - Math.Max(v, y));
            for (int u = left; u < right; u++)
            {
                double part = partY * Math.Max(0.001, Math.Min(u + 1, x + wide) - Math.Max(u, x));
                int at = ((v * raw.Width) + u) * 4;
                double weight = part * raw.Pixels[at + 3];
                r += raw.Pixels[at] * weight;
                g += raw.Pixels[at + 1] * weight;
                b += raw.Pixels[at + 2] * weight;
                a += weight;
                all += part;
            }
        }

        double by = Math.Max(a, 1e-9);
        return ((float)(r / by), (float)(g / by), (float)(b / by), (float)(a / (255 * all)));
    }

    private static (float R, float G, float B, float Alpha) Between(Raw raw, double x, double y)
    {
        int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
        float u = (float)(x - left), v = (float)(y - top);
        int x0 = Math.Clamp(left, 0, raw.Width - 1) * 4, x1 = Math.Clamp(left + 1, 0, raw.Width - 1) * 4;
        int y0 = Math.Clamp(top, 0, raw.Height - 1) * raw.Width * 4, y1 = Math.Clamp(top + 1, 0, raw.Height - 1) * raw.Width * 4;
        byte[] from = raw.Pixels;
        float Of(int part) => ((((from[y0 + x0 + part] * (1 - u)) + (from[y0 + x1 + part] * u)) * (1 - v))
            + (((from[y1 + x0 + part] * (1 - u)) + (from[y1 + x1 + part] * u)) * v));
        return (Of(0), Of(1), Of(2), Of(3) / 255);
    }

    /// <summary>In light and dark of the tube's one colour, with the lines it is written in. It stays dim, as the names of
    /// the icons are read over it.</summary>
    private static void Tint(byte[] pixels, int width, int height, Drawings.Paints paints, float scale)
    {
        int line = Math.Max(2, (int)Math.Round(3 * scale));
        Parallel.For(0, height, y =>
        {
            float bright = y % line == 0 ? 0.4f : 0.58f;
            for (int at = y * width * 4, end = at + (width * 4); at < end; at += 4)
            {
                float light = Light(pixels[at], pixels[at + 1], pixels[at + 2]) / 255f;
                Put(pixels, at, paints.Ground.Mix(paints.Ink, light * bright), 255);
            }
        });
    }

    /// <summary>In the theme's few colours. What a dot gets wrong is handed on to its neighbours, three quarters of it, which
    /// keeps the lights light and the darks dark: Bill Atkinson's way.</summary>
    private static void Scatter(byte[] pixels, int width, int height, Skin skin)
    {
        ColorF[] palette = skin.Pictures == PictureStyle.OneBit ? [ColorF.Black, ColorF.White] : skin.GroundPalette;
        bool one = skin.Pictures == PictureStyle.OneBit;
        float[] owed = new float[(width + 4) * 3 * 3];
        int row = (width + 4) * 3;
        ReadOnlySpan<(int X, int Y)> next = [(1, 0), (2, 0), (-1, 1), (0, 1), (1, 1), (0, 2)];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int at = ((y * width) + x) * 4, own = ((y % 3) * row) + ((x + 1) * 3);
                float r = (pixels[at] / 255f) + owed[own], g = (pixels[at + 1] / 255f) + owed[own + 1], b = (pixels[at + 2] / 255f) + owed[own + 2];
                if (one)
                {
                    r = g = b = Light(r, g, b);
                }

                ColorF dot = Nearest(palette, r, g, b);
                Put(pixels, at, dot, 255);
                float wrongR = Math.Clamp(r - dot.R, -1, 1) / 8, wrongG = Math.Clamp(g - dot.G, -1, 1) / 8, wrongB = Math.Clamp(b - dot.B, -1, 1) / 8;
                foreach ((int overX, int overY) in next)
                {
                    int to = (((y + overY) % 3) * row) + ((x + 1 + overX) * 3);
                    owed[to] += wrongR;
                    owed[to + 1] += wrongG;
                    owed[to + 2] += wrongB;
                }
            }

            owed.AsSpan((y % 3) * row, row).Clear();
        }
    }
}
