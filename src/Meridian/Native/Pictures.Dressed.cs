using System.Runtime.CompilerServices;
using CushtyUI.Imaging;
using Meridian.Ui;

namespace Meridian.Native;

/// <summary>Icons as a theme redraws them. The toolkit keeps no pixels to read back, so they are kept beside the picture
/// for as long as it lives.</summary>
public static unsafe partial class Pictures
{
    private sealed record Raw(int Width, int Height, byte[] Pixels)
    {
        public Dictionary<(string Skin, int Size, bool Lit), ImageSource> Dressed { get; } = [];
    }

    private static readonly ConditionalWeakTable<ImageSource, Raw> s_raw = [];

    private static ReadOnlySpan<byte> Bayer => [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    private static ImageSource Kept(int width, int height, byte[] pixels)
    {
        ImageSource source = ImageSource.FromPixels(width, height, pixels);
        s_raw.Add(source, new Raw(width, height, pixels));
        return source;
    }

    /// <summary>The icon in the theme's colours, at the size it is shown; lit where its row or button is.</summary>
    public static ImageSource In(ImageSource icon, Skin skin, float size, bool lit)
    {
        if (skin.Pictures == PictureStyle.AsTheyAre || !s_raw.TryGetValue(icon, out Raw? raw))
        {
            return icon;
        }

        lock (raw.Dressed)
        {
            (string, int, bool) key = (skin.Stamp, (int)size, lit);
            if (!raw.Dressed.TryGetValue(key, out ImageSource? dressed))
            {
                dressed = skin.Pictures == PictureStyle.Tinted ? Tinted(raw, skin, lit) : Dotted(raw, skin, (int)size, lit);
                raw.Dressed[key] = dressed;
            }

            return dressed;
        }
    }

    private static ImageSource Tinted(Raw raw, Skin skin, bool lit)
    {
        byte[] pixels = new byte[raw.Pixels.Length];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            float light = Light(raw.Pixels[i], raw.Pixels[i + 1], raw.Pixels[i + 2]) / 255f;
            Put(pixels, i, skin.Palette[0].Mix(skin.Palette[1], lit ? 0.6f * (1 - light) : 0.25f + (0.75f * light)), raw.Pixels[i + 3]);
        }

        return ImageSource.FromPixels(raw.Width, raw.Height, pixels);
    }

    /// <summary>Drawn again on a grid as coarse as the icon is shown, each dot one of the theme's few colours. The
    /// pattern stands in for the shades between them.</summary>
    private static ImageSource Dotted(Raw raw, Skin skin, int size, bool lit)
    {
        // Each dot is a block of the picture, so that it stays a dot on a screen scaled to something between.
        const int Block = 4;
        byte[] dots = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Average(raw, x, y, size, out float red, out float green, out float blue, out float alpha);
                int at = ((y * size) + x) * 4;
                if (alpha < 0.5f)
                {
                    continue;
                }

                float shift = ((Bayer[((y & 3) * 4) + (x & 3)] + 0.5f) / 16f) - 0.5f;
                ColorF dot;
                if (skin.Pictures == PictureStyle.OneBit)
                {
                    dot = (Light(red, green, blue) / 255f) + (shift * 0.7f) > 0.5f ? ColorF.White : ColorF.Black;
                }
                else
                {
                    dot = Nearest(skin.Palette, (red / 255f) + (shift * 0.35f), (green / 255f) + (shift * 0.35f), (blue / 255f) + (shift * 0.35f));
                }

                Put(dots, at, dot, 255);
            }
        }

        if (skin.Pictures == PictureStyle.OneBit)
        {
            Outline(dots, size, lit);
        }

        int wide = size * Block;
        byte[] pixels = new byte[wide * wide * 4];
        for (int y = 0; y < wide; y++)
        {
            for (int x = 0; x < wide; x++)
            {
                dots.AsSpan(((y / Block * size) + (x / Block)) * 4, 4).CopyTo(pixels.AsSpan(((y * wide) + x) * 4));
            }
        }

        return ImageSource.FromPixels(wide, wide, pixels);
    }

    // White on white has no shape until it has an edge.
    private static void Outline(byte[] dots, int size, bool lit)
    {
        bool Empty(int x, int y) => x < 0 || y < 0 || x >= size || y >= size || dots[(((y * size) + x) * 4) + 3] == 0;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (!Empty(x, y) && (Empty(x - 1, y) || Empty(x + 1, y) || Empty(x, y - 1) || Empty(x, y + 1)))
                {
                    Put(dots, ((y * size) + x) * 4, lit ? ColorF.White : ColorF.Black, 255);
                }
            }
        }
    }

    private static void Average(Raw raw, int x, int y, int size, out float red, out float green, out float blue, out float alpha)
    {
        int left = x * raw.Width / size, right = Math.Max(left + 1, (x + 1) * raw.Width / size);
        int top = y * raw.Height / size, bottom = Math.Max(top + 1, (y + 1) * raw.Height / size);
        float r = 0, g = 0, b = 0, a = 0;
        for (int v = top; v < bottom; v++)
        {
            for (int u = left; u < right; u++)
            {
                int at = ((v * raw.Width) + u) * 4;
                float weight = raw.Pixels[at + 3];
                r += raw.Pixels[at] * weight;
                g += raw.Pixels[at + 1] * weight;
                b += raw.Pixels[at + 2] * weight;
                a += weight;
            }
        }

        float all = Math.Max(a, 1);
        (red, green, blue) = (r / all, g / all, b / all);
        alpha = a / (255f * (right - left) * (bottom - top));
    }

    private static float Light(float red, float green, float blue) => (0.299f * red) + (0.587f * green) + (0.114f * blue);

    private static ColorF Nearest(ColorF[] palette, float red, float green, float blue)
    {
        ColorF best = palette[0];
        float least = float.MaxValue;
        foreach (ColorF color in palette)
        {
            float r = color.R - red, g = color.G - green, b = color.B - blue;
            float far = (r * r * 0.9f) + (g * g * 1.6f) + (b * b * 0.6f);
            if (far < least)
            {
                (best, least) = (color, far);
            }
        }

        return best;
    }

    private static void Put(byte[] pixels, int at, ColorF color, byte alpha)
    {
        pixels[at] = (byte)Math.Clamp(color.R * 255, 0, 255);
        pixels[at + 1] = (byte)Math.Clamp(color.G * 255, 0, 255);
        pixels[at + 2] = (byte)Math.Clamp(color.B * 255, 0, 255);
        pixels[at + 3] = alpha;
    }
}
