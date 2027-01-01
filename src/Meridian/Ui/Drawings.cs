using System.Buffers.Binary;

namespace Meridian.Ui;

/// <summary>The wallpapers Meridian draws itself, in the colours of the theme and at the size of the screen.</summary>
public static class Drawings
{
    public const int Plain = 0, Globe = 1, Map = 2, Hills = 3, Ridges = 4, Diamonds = 5, Aurora = 6, Facets = 7;

    public static string[] Names { get; } = ["Plain", "Globe", "World map", "Green hills", "Mountains", "Lattice", "Northern lights", "Planes"];

    public static string[] About { get; } =
    [
        "The theme's own colour or pattern",
        "Turned to your time zone, which the line marks",
        "In dots, with your time zone lit",
        "Grass under a summer sky",
        "Range behind range, and a low sun",
        "A quiet woven pattern",
        "Ribbons of light in a deep sky",
        "Flat planes meeting at an angle",
    ];

    private const int MaskWide = 4096, MaskHigh = 2048;
    private static readonly Lazy<short[][]> s_rings = new(ReadRings);
    private static readonly Lazy<byte[]> s_mask = new(FillMask);

    /// <summary>The colours a drawing is made from.</summary>
    /// <param name="Ground">What it stands on.</param>
    /// <param name="Ink">What is drawn on it.</param>
    /// <param name="Mark">The one thing that stands out.</param>
    /// <param name="Strength">How far the ink goes into the ground: icons are read over all of this.</param>
    public readonly record struct Paints(ColorF Ground, ColorF Ink, ColorF Mark, float Strength);

    /// <summary>RGBA pixels. Slow enough to belong on another thread.</summary>
    /// <param name="scale">How many of the drawing's pixels a logical one is.</param>
    public static byte[] Paint(int which, Paints paints, int width, int height, float scale)
    {
        var canvas = new Canvas(width, height, scale);
        switch (which)
        {
            case Globe:
                DrawGlobe(canvas, paints);
                break;
            case Map:
                DrawMap(canvas, paints);
                break;
            case Hills:
                DrawHills(canvas);
                break;
            case Ridges:
                DrawRidges(canvas, paints);
                break;
            case Diamonds:
                canvas.Each((x, y) =>
                {
                    double u = (x + y) / scale / 28.0, v = (x - y + height) / scale / 28.0;
                    bool odd = ((int)Math.Floor(u) + (int)Math.Floor(v)) % 2 == 0;
                    double edge = Math.Min(u - Math.Floor(u), v - Math.Floor(v));
                    return paints.Ground.Mix(edge < 0.06 ? ColorF.White : ColorF.Black, edge < 0.06 ? 0.09f : odd ? 0.05f : 0);
                });
                break;
            case Aurora:
                canvas.Each((x, y) =>
                {
                    double across = x / (double)width, down = y / (double)height;
                    ColorF sky = paints.Ground.Mix(ColorF.Black, (float)(0.45 * (1 - down)));
                    for (int ribbon = 0; ribbon < 3; ribbon++)
                    {
                        double mid = 0.3 + (ribbon * 0.17) + (0.11 * Math.Sin((across * (3.2 + ribbon)) + (ribbon * 2.1)));
                        double away = (down - mid) / (down < mid ? 0.17 : 0.035);
                        double glow = Math.Exp(-away * away) * (0.34 + (0.12 * Math.Sin((across * 19) + (ribbon * 5))));
                        sky = sky.Mix(ColorF.FromRgb(ribbon == 0 ? 0x5CE0C0u : ribbon == 1 ? 0x58B8FFu : 0x9A8CF0u), (float)Math.Clamp(glow, 0, 1));
                    }

                    return sky;
                });
                break;
            case Facets:
                canvas.Each((x, y) =>
                {
                    double across = x / (double)width, down = y / (double)height;
                    ColorF made = paints.Ground;
                    // Each plane lies above a sloping line and is a shade lighter than what it covers.
                    foreach ((double start, double slope, float light) in (ReadOnlySpan<(double, double, float)>)[(0.95, -0.55, 0.07f), (0.2, 0.62, 0.06f), (1.15, -0.95, 0.05f)])
                    {
                        if (down > start + (slope * across))
                        {
                            made = made.Mix(ColorF.FromRgb(0x4AA0E8), light * (float)(1.6 - down));
                        }
                    }

                    return made;
                });
                break;
            default:
                canvas.Each((_, _) => paints.Ground);
                break;
        }

        return canvas.Pixels;
    }

    // Noon passes over this line at twelve by the computer's clock, summer time left aside.
    private static double OwnMeridian => TimeZoneInfo.Local.BaseUtcOffset.TotalHours * 15;

    private static void DrawGlobe(Canvas on, Paints paints)
    {
        double radius = on.Height * 0.6, centreX = on.Width - (radius * 1.02), centreY = on.Height * 0.52;
        // Seen a little from the west, so that the line curves and isn't a plain stroke down the middle.
        double turn = Rad(OwnMeridian - 24), tilt = Rad(6);
        ColorF sea = paints.Ground.Mix(paints.Ink, 0.035f * paints.Strength);
        ColorF land = paints.Ground.Mix(paints.Ink, 0.13f * paints.Strength);
        ColorF coast = paints.Ground.Mix(paints.Ink, 0.34f * paints.Strength);
        (double sinTilt, double cosTilt) = Math.SinCos(tilt);
        on.Each((x, y) =>
        {
            double right = (x + 0.5 - centreX) / radius, up = (centreY - y - 0.5) / radius;
            double square = (right * right) + (up * up);
            if (square >= 1)
            {
                return paints.Ground;
            }

            double near = Math.Sqrt(1 - square);
            double latitude = Math.Asin((up * cosTilt) + (near * sinTilt));
            double longitude = turn + Math.Atan2(right, (near * cosTilt) - (up * sinTilt));
            // The edge falls between pixels.
            float inside = Math.Clamp((float)((1 - Math.Sqrt(square)) * radius), 0, 1);
            return paints.Ground.Mix(sea.Mix(land, Land(Deg(longitude), Deg(latitude))), inside);
        });

        (double X, double Y, bool Seen) At(double longitude, double latitude)
        {
            (double sinLat, double cosLat) = Math.SinCos(Rad(latitude));
            (double sinLon, double cosLon) = Math.SinCos(Rad(longitude) - turn);
            double up = (sinLat * cosTilt) - (cosLat * cosLon * sinTilt);
            double near = (sinLat * sinTilt) + (cosLat * cosLon * cosTilt);
            return (centreX + (radius * cosLat * sinLon), centreY - (radius * up), near > 0);
        }

        var lines = new Strokes(on);
        foreach (short[] ring in s_rings.Value)
        {
            for (int i = 0; i + 3 < ring.Length; i += 2)
            {
                // The seam at the date line is where the map was cut, not a coast.
                if (Math.Abs(ring[i]) == 18000 && Math.Abs(ring[i + 2]) == 18000)
                {
                    continue;
                }

                var from = At(ring[i] / 100.0, ring[i + 1] / 100.0);
                var to = At(ring[i + 2] / 100.0, ring[i + 3] / 100.0);
                if (from.Seen && to.Seen)
                {
                    lines.Line(from.X, from.Y, to.X, to.Y, 1);
                }
            }
        }

        for (int i = 0; i < 720; i++)
        {
            (double sin, double cos) = Math.SinCos(Rad(i / 2.0));
            (double nextSin, double nextCos) = Math.SinCos(Rad((i + 1) / 2.0));
            lines.Line(centreX + (radius * cos), centreY + (radius * sin), centreX + (radius * nextCos), centreY + (radius * nextSin), 1);
        }

        lines.Blend(coast);
        var meridian = new Strokes(on);
        for (int latitude = -90; latitude < 90; latitude++)
        {
            var from = At(OwnMeridian, latitude);
            var to = At(OwnMeridian, latitude + 1);
            if (from.Seen && to.Seen)
            {
                meridian.Line(from.X, from.Y, to.X, to.Y, 2);
            }
        }

        meridian.Blend(paints.Mark);
    }

    private static void DrawMap(Canvas on, Paints paints)
    {
        // Whole pixels, so that every dot comes out the same.
        const int North = 80, South = -57;
        int step = Math.Max(3, (int)Math.Round(8 * on.Scale)), dot = Math.Max(2, step / 2);
        int columns = (int)(on.Width * 0.94) / step;
        double degrees = 360.0 / columns;
        int rows = (int)((North - South) / degrees);
        int left = (on.Width - (columns * step)) / 2, top = (on.Height - (rows * step)) / 2;
        ColorF sea = paints.Ground.Mix(paints.Ink, 0.05f * paints.Strength), land = paints.Ground.Mix(paints.Ink, 0.3f * paints.Strength);
        ColorF seaLit = paints.Ground.Mix(paints.Ink, 0.12f * paints.Strength), landLit = paints.Ground.Mix(paints.Mark, 0.85f);
        on.Each((x, y) =>
        {
            int column = Math.DivRem(x - left, step, out int inX), row = Math.DivRem(y - top, step, out int inY);
            if (x < left || y < top || column >= columns || row >= rows || inX >= dot || inY >= dot)
            {
                return paints.Ground;
            }

            double longitude = -180 + ((column + 0.5) * degrees), latitude = North - ((row + 0.5) * degrees);
            bool isLand = Land(longitude, latitude) > 0.5f, isOwn = Math.Abs(longitude - OwnMeridian) <= 7.5;
            return isLand ? (isOwn ? landLit : land) : (isOwn ? seaLit : sea);
        });
    }

    // Meadow's own view: a low sun on the right, three folds of farmland falling to one side, a stream winding up
    // between them and a stand of round trees on the left.
    private static void DrawHills(Canvas on)
    {
        ColorF high = Rgb(0x2F6FC4), low = Rgb(0xCBE3F4), white = Rgb(0xF8FBFD), sun = Rgb(0xFFF3B8);
        ColorF lit = Rgb(0x8CBE3E), deep = Rgb(0x3A7324), far = Rgb(0x74A458), crop = Rgb(0xC9B94E);
        ColorF water = Rgb(0x6FAFE0), trunk = Rgb(0x4A3A22), leaf = Rgb(0x2C5E22), shine = Rgb(0x5C9438);
        double wide = on.Width, tall = on.Height, ratio = wide / tall;
        (double X, double Y, double R)[] trees = [(0.09, 0.69, 0.050), (0.135, 0.71, 0.038), (0.175, 0.735, 0.028), (0.045, 0.715, 0.034)];
        on.Each((x, y) =>
        {
            double across = x / wide, down = y / tall;
            foreach ((double tx, double ty, double r) in trees)
            {
                double dx = (across - tx) * ratio, dy = down - ty;
                if ((dx * dx) + (dy * dy) < r * r)
                {
                    return leaf.Mix(shine, (float)Math.Clamp(((dx - dy) / r * 0.7) + ((Fractal(across * 160, down * 90, 2, 3) - 0.5) * 1.6), 0, 1));
                }

                if (Math.Abs(dx) < r * 0.13 && dy > 0 && dy < r * 1.7)
                {
                    return trunk;
                }
            }

            double front = 0.70 + (0.17 * across) - (0.035 * Math.Sin(across * 7.5));
            double middle = 0.69 - (0.11 * across) + (0.045 * Math.Sin((across * 9) + 1.2));
            double back = 0.57 + (0.03 * Math.Sin((across * 13) + 2)) + (0.02 * Math.Sin(across * 29));
            if (down > front)
            {
                double depth = (down - front) / (1 - front);
                double course = 0.58 + (0.11 * Math.Sin(depth * 7.5) * (1 - (depth * 0.5))) - (depth * 0.12);
                if (Math.Abs(across - course) < 0.004 + (depth * depth * 0.05))
                {
                    return water.Mix(white, (float)Math.Clamp((Fractal(across * 40, down * 220, 2, 13) - 0.55) * 2, 0, 0.7));
                }

                double grass = Fractal(across * ratio * 90, down * 260 / (0.35 + depth), 3, 5);
                return deep.Mix(lit, (float)Math.Clamp(0.82 - (depth * 0.5) - (across * 0.18) + ((grass - 0.5) * 0.3), 0, 1));
            }

            if (down > middle)
            {
                // Fields run down the slope in strips, some of them ripe.
                int strip = (int)Math.Floor((across * 11) + ((down - middle) * 9));
                ColorF ground = (strip % 4) switch { 0 => crop, 2 => deep.Mix(lit, 0.45f), _ => deep.Mix(lit, 0.75f) };
                return ground.Mix(deep, (float)Math.Clamp(((down - middle) * 1.4) + ((Fractal(across * ratio * 60, down * 120, 2, 9) - 0.5) * 0.3), 0, 0.7));
            }

            if (down > back)
            {
                return far.Mix(low, 0.28f).Mix(deep, (float)Math.Clamp((down - back) * 1.6, 0, 0.5));
            }

            ColorF sky = high.Mix(low, (float)Math.Pow(Math.Clamp(down / 0.6, 0, 1), 1.1));
            double away = Math.Sqrt(Math.Pow((across - 0.8) * ratio, 2) + Math.Pow(down - 0.2, 2));
            sky = sky.Mix(sun, (float)Math.Clamp(1 - ((away - 0.055) * 7), 0, 1));
            // A few heaped clouds lie low over the far ridge, and the top of the sky is clear.
            double cloud = Fractal(across * ratio * 4.5, down * 11, 6, 37);
            double thick = Math.Clamp((cloud - 0.55) * 6, 0, 1) * Math.Clamp(1 - (Math.Abs(down - 0.42) * 7), 0, 1);
            return sky.Mix(white, (float)(thick * 0.95));
        });
    }

    private static void DrawRidges(Canvas on, Paints paints)
    {
        const int Ranges = 5;
        double wide = on.Width, tall = on.Height, ratio = wide / tall;
        // Haze lightens the ranges that are further off.
        float strength = paints.Strength;
        ColorF haze = paints.Ground.Mix(paints.Ink, 0.4f * strength);
        ColorF near = paints.Ground.Mix(IsLight(paints.Ground) ? paints.Ink : ColorF.Black, 0.72f);
        double[][] tops = new double[Ranges][];
        for (int range = 0; range < Ranges; range++)
        {
            double[] line = tops[range] = new double[on.Width];
            double basis = 0.5 + (range * 0.095), height = 0.3 - (range * 0.035), often = 2.2 + (range * 0.55);
            for (int x = 0; x < line.Length; x++)
            {
                line[x] = basis + 0.12 - (height * Peaks((x / wide * ratio * often) + (range * 17.3), range + 31));
            }
        }

        double sunX = wide * 0.7, sunY = tall * 0.36, sunRadius = tall * 0.075;
        on.Each((x, y) =>
        {
            double down = y / tall;
            for (int range = Ranges - 1; range >= 0; range--)
            {
                double over = (down - tops[range][x]) * tall;
                if (over > 0)
                {
                    float depth = range / (Ranges - 1f);
                    ColorF rock = haze.Mix(near, 0.2f + (0.8f * depth));
                    // Mist lies in the valley behind the next range.
                    float mist = (float)Math.Clamp(over / tall * 2.4, 0, 0.42) * (1 - depth);
                    return rock.Mix(haze, mist);
                }
            }

            ColorF sky = paints.Ground.Mix(haze, (float)Math.Clamp(down / 0.62, 0, 1));
            double away = sunRadius - Math.Sqrt(((x - sunX) * (x - sunX)) + ((y - sunY) * (y - sunY)));
            return sky.Mix(paints.Mark, (float)Math.Clamp(away, 0, 1));
        });
    }

    public static bool IsLight(ColorF color) => (0.299f * color.R) + (0.587f * color.G) + (0.114f * color.B) > 0.55f;

    // Sharp at the top and wide at the foot, as mountains are and waves aren't.
    private static double Peaks(double at, int seed)
    {
        double sum = 0, size = 0.55;
        for (int octave = 0; octave < 7; octave++)
        {
            double noise = Noise(at, 0.5, seed + octave);
            sum += size * (octave < 3 ? 1 - Math.Abs((noise * 2) - 1) : noise);
            at *= 2.07;
            size *= 0.47;
        }

        return sum;
    }

    private static double Fractal(double x, double y, int octaves, int seed)
    {
        double sum = 0, size = 0.5, all = 0;
        for (int octave = 0; octave < octaves; octave++)
        {
            sum += size * Noise(x, y, seed + octave);
            all += size;
            (x, y, size) = ((x * 2.03) + 3.1, (y * 2.03) + 1.7, size * 0.5);
        }

        return sum / all;
    }

    private static double Noise(double x, double y, int seed)
    {
        int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
        double u = x - left, v = y - top;
        u = u * u * (3 - (2 * u));
        v = v * v * (3 - (2 * v));
        double above = Chance(left, top, seed) + (u * (Chance(left + 1, top, seed) - Chance(left, top, seed)));
        double below = Chance(left, top + 1, seed) + (u * (Chance(left + 1, top + 1, seed) - Chance(left, top + 1, seed)));
        return above + (v * (below - above));
    }

    private static double Chance(int x, int y, int seed)
    {
        uint hash = ((uint)x * 374761393) + ((uint)y * 668265263) + ((uint)seed * 2246822519);
        hash = (hash ^ (hash >> 13)) * 1274126177;
        return (hash ^ (hash >> 16)) / (double)uint.MaxValue;
    }

    /// <summary>How much of the spot is land, from 0 to 1.</summary>
    private static float Land(double longitude, double latitude)
    {
        double x = ((longitude + 180) / 360 * MaskWide) - 0.5, y = Math.Clamp((90 - latitude) / 180 * MaskHigh, 0.5, MaskHigh - 1.5) - 0.5;
        int left = (int)Math.Floor(x), top = Math.Max(0, (int)Math.Floor(y));
        float u = (float)(x - left), v = (float)Math.Clamp(y - top, 0, 1);
        byte[] mask = s_mask.Value;
        float Of(int column, int row) => mask[(row * MaskWide) + (((column % MaskWide) + MaskWide) % MaskWide)];
        float above = Of(left, top) + (u * (Of(left + 1, top) - Of(left, top)));
        float below = Of(left, top + 1) + (u * (Of(left + 1, top + 1) - Of(left, top + 1)));
        return Math.Clamp(((above + (v * (below - above)) - 0.5f) * 2) + 0.5f, 0, 1);
    }

    private static short[][] ReadRings()
    {
        using Stream stream = typeof(Drawings).Assembly.GetManifestResourceStream("land")!;
        byte[] data = new byte[stream.Length];
        stream.ReadExactly(data);
        List<short[]> rings = [];
        for (int at = 0; at < data.Length;)
        {
            short[] ring = new short[BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(at)) * 2];
            at += 2;
            for (int i = 0; i < ring.Length; i++, at += 2)
            {
                ring[i] = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(at));
            }

            rings.Add(ring);
        }

        return [.. rings];
    }

    // Each row is crossed by the coasts at some points: between the first and the second is land, and so on.
    private static byte[] FillMask()
    {
        short[][] rings = s_rings.Value;
        byte[] mask = new byte[MaskWide * MaskHigh];
        Parallel.For(0, MaskHigh, row =>
        {
            double latitude = 9000 - ((row + 0.5) * 18000 / MaskHigh);
            List<double> crossings = [];
            foreach (short[] ring in rings)
            {
                for (int i = 0; i + 3 < ring.Length; i += 2)
                {
                    int from = ring[i + 1], to = ring[i + 3];
                    if ((from <= latitude) != (to <= latitude))
                    {
                        crossings.Add(ring[i] + ((latitude - from) / (to - from) * (ring[i + 2] - ring[i])));
                    }
                }
            }

            crossings.Sort();
            for (int i = 0; i + 1 < crossings.Count; i += 2)
            {
                int left = (int)Math.Round((crossings[i] + 18000) / 36000 * MaskWide), right = (int)Math.Round((crossings[i + 1] + 18000) / 36000 * MaskWide);
                mask.AsSpan((row * MaskWide) + left, Math.Clamp(right, left, MaskWide) - left).Fill(1);
            }
        });
        return mask;
    }

    private static double Rad(double degrees) => degrees * Math.PI / 180;

    private static double Deg(double radians) => radians * 180 / Math.PI;

    private static ColorF Rgb(uint value) => ColorF.FromRgb(value);

    private sealed class Canvas(int width, int height, float scale)
    {
        public int Width { get; } = width;

        public int Height { get; } = height;

        public float Scale { get; } = scale;

        public byte[] Pixels { get; } = new byte[width * height * 4];

        public void Each(Func<int, int, ColorF> color) => Parallel.For(0, Height, y =>
        {
            for (int x = 0; x < Width; x++)
            {
                Put(((y * Width) + x) * 4, color(x, y), 1);
            }
        });

        public void Put(int at, ColorF color, float cover)
        {
            Pixels[at] = Over(Pixels[at], color.R, cover);
            Pixels[at + 1] = Over(Pixels[at + 1], color.G, cover);
            Pixels[at + 2] = Over(Pixels[at + 2], color.B, cover);
            Pixels[at + 3] = 255;
        }

        private static byte Over(byte old, float now, float cover) => (byte)Math.Clamp(old + (cover * ((now * 255) - old)) + 0.5f, 0, 255);
    }

    /// <summary>Lines with soft edges. Where two meet they don't add up, as each pixel keeps the most any line covers.</summary>
    private sealed class Strokes(Canvas on)
    {
        private readonly float[] _cover = new float[on.Width * on.Height];

        public void Line(double fromX, double fromY, double toX, double toY, double thick)
        {
            double half = Math.Max(1, thick * on.Scale) / 2, reach = half + 1;
            int left = Math.Max(0, (int)(Math.Min(fromX, toX) - reach)), right = Math.Min(on.Width - 1, (int)(Math.Max(fromX, toX) + reach));
            int top = Math.Max(0, (int)(Math.Min(fromY, toY) - reach)), bottom = Math.Min(on.Height - 1, (int)(Math.Max(fromY, toY) + reach));
            double alongX = toX - fromX, alongY = toY - fromY, length = Math.Max(1e-9, (alongX * alongX) + (alongY * alongY));
            for (int y = top; y <= bottom; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    double part = Math.Clamp((((x + 0.5 - fromX) * alongX) + ((y + 0.5 - fromY) * alongY)) / length, 0, 1);
                    double offX = x + 0.5 - fromX - (part * alongX), offY = y + 0.5 - fromY - (part * alongY);
                    float cover = (float)Math.Clamp(half + 0.5 - Math.Sqrt((offX * offX) + (offY * offY)), 0, 1);
                    ref float kept = ref _cover[(y * on.Width) + x];
                    kept = Math.Max(kept, cover);
                }
            }
        }

        public void Blend(ColorF color)
        {
            for (int i = 0; i < _cover.Length; i++)
            {
                if (_cover[i] > 0)
                {
                    on.Put(i * 4, color, _cover[i]);
                }
            }
        }
    }
}
