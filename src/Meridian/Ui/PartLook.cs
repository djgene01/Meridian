namespace Meridian.Ui;

/// <summary>How one part of the shell is painted where a theme says more than the plain colours do: a gradient of any
/// number of colours, lines along its sides, round corners, and what is written on it. A part a theme leaves out looks
/// as it did without it.</summary>
public sealed record PartLook
{
    public ColorF[] Fill { get; init; } = [];

    /// <summary>Where along the way each colour of <see cref="Fill"/> stands, 0 to 1; empty spreads them evenly.</summary>
    public float[] At { get; init; } = [];

    /// <summary>As in CSS: 180 runs from top to bottom, 90 from left to right.</summary>
    public float Angle { get; init; } = 180;

    /// <summary>A line all round, which follows the corners.</summary>
    public ColorF? Edge { get; init; }

    public ColorF? Top { get; init; }

    public ColorF? Bottom { get; init; }

    public ColorF? Left { get; init; }

    public ColorF? Right { get; init; }

    public float Thickness { get; init; } = 1;

    /// <summary>Top left, top right, bottom right, bottom left.</summary>
    public float[] Radius { get; init; } = [];

    public ColorF? Text { get; init; }

    /// <summary>Under the words, a pixel down and to the right.</summary>
    public ColorF? Shadow { get; init; }

    /// <summary>The names a theme may paint.</summary>
    public static readonly string[] Names =
    [
        "bar", "tray", "task", "taskHover", "taskActive", "taskAttention", "title", "close", "closeHover",
        "menuHeader", "menuLeft", "menuRight", "menuFooter", "menuSide", "picture", "allPrograms", "separator",
        "row", "button", "buttonHover", "field", "check", "closePressed", "progress",
    ];

    public ColorF? First => Fill.Length > 0 ? Fill[0] : null;

    /// <summary>For a place whose size isn't known: the first and the last colour alone.</summary>
    public GradientFill? Two => Fill.Length > 1 ? GradientFill.Linear(Fill[0], Fill[^1], Angle) : null;

    public static ColorF[] Of(params uint[] colors) => [.. colors.Select(static c => ColorF.FromRgb(c))];

    public ColorF Sample(float share)
    {
        if (Fill.Length == 0)
        {
            return ColorF.Transparent;
        }

        float Stop(int i) => i < At.Length ? At[i] : Fill.Length == 1 ? 0 : i / (float)(Fill.Length - 1);
        if (share <= Stop(0))
        {
            return Fill[0];
        }

        for (int i = 1; i < Fill.Length; i++)
        {
            float to = Stop(i);
            if (share <= to)
            {
                float from = Stop(i - 1);
                return Fill[i - 1].Mix(Fill[i], to > from ? (share - from) / (to - from) : 1);
            }
        }

        return Fill[^1];
    }

    private static readonly Dictionary<(PartLook, int, int, float), ImageSource> s_painted = new(new ByReference());

    private sealed class ByReference : IEqualityComparer<(PartLook Look, int W, int H, float Scale)>
    {
        public bool Equals((PartLook Look, int W, int H, float Scale) a, (PartLook Look, int W, int H, float Scale) b) =>
            ReferenceEquals(a.Look, b.Look) && a.W == b.W && a.H == b.H && a.Scale == b.Scale;

        public int GetHashCode((PartLook Look, int W, int H, float Scale) of) =>
            HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(of.Look), of.W, of.H, of.Scale);
    }

    /// <summary>The part as a picture of a size in logical pixels.</summary>
    public ImageSource Paint(float width, float height, float scale)
    {
        // Where nothing changes from side to side, one column says it all.
        bool column = Angle == 180 && Edge == null && Left == null && Right == null && Radius.All(static r => r == 0);
        int w = column ? 1 : Math.Clamp((int)MathF.Round(width * scale), 1, 8192), h = Math.Clamp((int)MathF.Round(height * scale), 1, 4096);
        if (s_painted.TryGetValue((this, w, h, scale), out ImageSource? made))
        {
            return made;
        }

        // Widths change as windows come and go; what was made for old ones is let go.
        if (s_painted.Count > 400)
        {
            s_painted.Clear();
        }

        float line = Math.Max(1, MathF.Round(Thickness * scale));
        (float sin, float cos) = MathF.SinCos(Angle * MathF.PI / 180);
        float span = MathF.Abs(w * sin) + MathF.Abs(h * cos);
        byte[] pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                ColorF color = Sample(0.5f + ((((px - (w / 2f)) * sin) - ((py - (h / 2f)) * cos)) / span));
                if (Top is { } top && py < line) { color = ColorF.Over(color, top); }
                if (Bottom is { } bottom && py > h - line) { color = ColorF.Over(color, bottom); }
                if (!column && Left is { } left && px < line) { color = ColorF.Over(color, left); }
                if (!column && Right is { } right && px > w - line) { color = ColorF.Over(color, right); }

                float cover = 1;
                if (!column)
                {
                    int corner = py < h / 2f ? (px < w / 2f ? 0 : 1) : px < w / 2f ? 3 : 2;
                    float r = Math.Min((Radius.Length > corner ? Radius[corner] : 0) * scale, Math.Min(w, h) / 2f);
                    float qx = MathF.Abs(px - (w / 2f)) - ((w / 2f) - r), qy = MathF.Abs(py - (h / 2f)) - ((h / 2f) - r);
                    float outside = MathF.Sqrt(MathF.Pow(MathF.Max(qx, 0), 2) + MathF.Pow(MathF.Max(qy, 0), 2))
                        + MathF.Min(MathF.Max(qx, qy), 0) - r;
                    cover = Math.Clamp(0.5f - outside, 0, 1);
                    if (Edge is { } edge && outside > -line)
                    {
                        color = ColorF.Over(color, edge);
                    }
                }

                int at = ((y * w) + x) * 4;
                pixels[at] = Byte(color.R);
                pixels[at + 1] = Byte(color.G);
                pixels[at + 2] = Byte(color.B);
                pixels[at + 3] = Byte(color.A * cover);
            }
        }

        return s_painted[(this, w, h, scale)] = ImageSource.FromPixels(w, h, pixels);
    }

    private static byte Byte(float share) => (byte)MathF.Round(Math.Clamp(share, 0, 1) * 255);
}
