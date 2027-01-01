using CushtyUI.Diagnostics;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The outline of the start button. OuterRound is flush with the bar's corner and as high as the bar.</summary>
public enum StartShape { Square, Rounded, OuterRound, Circle }

public enum StartIcon { Meridian, Compass, Sun, Leaf, None }

/// <summary>One state of a drawn button: colours from top to bottom, a line round them, and what is written on them.</summary>
public sealed record StartLook(ColorF[] Fill, ColorF Text, ColorF? Edge = null);

/// <summary>What the start button looks like. Without looks it is a plain button of the bar.</summary>
public sealed record StartButton
{
    public string? Label { get; init; }
    public string? Font { get; init; }
    public bool Bold { get; init; } = true;
    public bool Italic { get; init; }
    public float? TextSize { get; init; }
    public ColorF? TextShadow { get; init; }
    public StartIcon Icon { get; init; }
    public float IconSize { get; init; } = 20;
    public ColorF? IconColor { get; init; }
    public StartShape Shape { get; init; } = StartShape.Rounded;
    public float? Width { get; init; }
    public float? Height { get; init; }
    public StartLook? Rest { get; init; }
    public StartLook? Hover { get; init; }
    public StartLook? Open { get; init; }

    /// <summary>A PNG's plain name in the themes folder, which is shown in place of the drawn button.</summary>
    public string? Picture { get; init; }

    /// <summary>1, or 3 for a strip of rest, hover and pressed from top to bottom. Said, never guessed.</summary>
    public int Frames { get; init; } = 1;

    public static readonly (string? Id, string Name, string About)[] Choices =
    [
        (null, "Theme's own", "Each theme has its own"),
        ("mark", "Mark", "Only Meridian's globe"),
        ("word", "Mark and word", "A rounded button with its name"),
        ("disc", "Disc", "A round button in the accent"),
        ("leaf", "Leaning", "Flush in the corner, the word leaning"),
        ("picture", "Choose a picture", "A PNG of your own"),
    ];

    public const string ChosenPicture = "start-chosen.png";

    /// <summary>The theme's button with what the person chose over it.</summary>
    public static StartButton Chosen(Skin skin, Theme bar, string? choice, string? label, bool strip)
    {
        // The toolkit draws words faint when they go against their window (dark words in a dark one), so the accent is
        // made darker or lighter until words like the bar's own can be read on it.
        bool isDark = bar.Surface.Contrast(ColorF.White) > bar.Surface.Contrast(ColorF.Black);
        ColorF on = isDark ? ColorF.White : ColorF.Black, away = isDark ? ColorF.Black : ColorF.White;
        ColorF accent = bar.Accent;
        for (int i = 0; i < 20 && accent.Contrast(on) < 6; i++)
        {
            accent = accent.Mix(away, 0.1f);
        }

        StartLook Filled(float shift) => new([accent.Mix(on, shift + 0.05f), accent.Mix(away, 0.05f - shift)], on);
        StartButton made = choice switch
        {
            "mark" => new(),
            "word" => new() { Label = "Start" },
            "disc" => new() { Shape = StartShape.Circle, Rest = Filled(0), Hover = Filled(0.07f), Open = Filled(-0.08f) },
            "leaf" => new()
            {
                Label = "Start", Italic = true, TextSize = 18, Icon = StartIcon.Leaf, Shape = StartShape.OuterRound,
                Rest = Filled(0), Hover = Filled(0.07f), Open = Filled(-0.08f),
            },
            "picture" => skin.Start with { Picture = ChosenPicture, Frames = strip ? 3 : 1 },
            _ => skin.Start,
        };
        return string.IsNullOrWhiteSpace(label) ? made : made with { Label = label.Trim() };
    }

    public static VectorPath? Mark(StartIcon icon) => icon switch
    {
        StartIcon.Meridian => Marks.Meridian,
        StartIcon.Compass => s_compass,
        StartIcon.Sun => s_sun,
        StartIcon.Leaf => s_leaf,
        _ => null,
    };

    private static readonly VectorPath s_compass = VectorPath.Parse("M12 2l3 10-3 10-3-10zM2 12l5-1.5v3zM22 12l-5-1.5v3z");
    private static readonly VectorPath s_sun = VectorPath.Parse(
        "M12 7a5 5 0 1 1 0 10 5 5 0 0 1 0-10zM11 1h2v4h-2zM11 19h2v4h-2zM1 11h4v2H1zM19 11h4v2h-4zM4 5.4L5.4 4l2.8 2.8-1.4 1.4zM15.8 17.2l1.4-1.4 2.8 2.8-1.4 1.4zM4 18.6l2.8-2.8 1.4 1.4L5.4 20zM15.8 6.8L18.6 4 20 5.4l-2.8 2.8z");
    private static readonly VectorPath s_leaf = VectorPath.Parse("M21 3C10 3 4 8 4 15c0 1.5.4 2.8 1 4l-2 2 1.4 1.4 2.1-2.1C8 21 9.5 21.5 11 21.5 18 21.5 21 14 21 3z");

    // ---- The drawn face --------------------------------------------------------------------------------------------

    private static readonly Dictionary<string, ImageSource> s_faces = [];

    /// <summary>The button's ground in one state, drawn at the screen's own pixels so that every shape is sharp.</summary>
    public static ImageSource Face(StartLook look, StartShape shape, float width, float height, float radius, float scale)
    {
        int w = Math.Max(1, (int)MathF.Round(width * scale)), h = Math.Max(1, (int)MathF.Round(height * scale));
        string key = $"{shape}{w}x{h}r{radius}s{scale}:{string.Join(',', look.Fill)}:{look.Edge}";
        if (s_faces.TryGetValue(key, out ImageSource? made))
        {
            return made;
        }

        float right = shape switch
        {
            StartShape.Square => 0,
            StartShape.Circle => Math.Min(w, h) / 2f,
            StartShape.OuterRound => h * 0.38f,
            _ => Math.Min(radius * scale, h / 2f),
        };
        float left = shape == StartShape.OuterRound ? 0 : right;
        float line = look.Edge == null ? 0 : Math.Max(1, MathF.Round(scale));
        byte[] pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            ColorF fill = At(look.Fill, (y + 0.5f) / h);
            for (int x = 0; x < w; x++)
            {
                // How far outside the outline the middle of the pixel is; negative inside.
                float r = x + 0.5f < w / 2f ? left : right;
                float dx = Math.Abs(x + 0.5f - (w / 2f)) - ((w / 2f) - r);
                float dy = Math.Abs(y + 0.5f - (h / 2f)) - ((h / 2f) - r);
                float outside = MathF.Sqrt((MathF.Max(dx, 0) * MathF.Max(dx, 0)) + (MathF.Max(dy, 0) * MathF.Max(dy, 0))) + MathF.Min(MathF.Max(dx, dy), 0) - r;
                float cover = Math.Clamp(0.5f - outside, 0, 1);
                ColorF ink = look.Edge is { } edge && outside > -line ? edge : fill;
                int at = ((y * w) + x) * 4;
                pixels[at] = Byte(ink.R);
                pixels[at + 1] = Byte(ink.G);
                pixels[at + 2] = Byte(ink.B);
                pixels[at + 3] = Byte(ink.A * cover);
            }
        }

        return s_faces[key] = ImageSource.FromPixels(w, h, pixels);
    }

    private static byte Byte(float share) => (byte)MathF.Round(Math.Clamp(share, 0, 1) * 255);

    private static ColorF At(ColorF[] stops, float share)
    {
        if (stops.Length == 1)
        {
            return stops[0];
        }

        float along = share * (stops.Length - 1);
        int from = Math.Min((int)along, stops.Length - 2);
        return stops[from].Mix(stops[from + 1], along - from);
    }

    // ---- A picture -------------------------------------------------------------------------------------------------

    private const int MostBytes = 1_048_576, MostSide = 1024;

    private static readonly Dictionary<string, (DateTime Written, RgbaImage? Image)> s_read = [];

    public static bool IsPictureName(string name) =>
        name.Length is > 4 and <= 64 && name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && name == Path.GetFileName(name)
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !name.StartsWith('.');

    /// <summary>Reads a picture that may be a button's, saying what is wrong with one that may not.</summary>
    public static RgbaImage Decode(byte[] bytes, int frames)
    {
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (bytes.Length > MostBytes)
        {
            throw new FileProblemException("The button's picture is over 1 MB.");
        }

        if (bytes.Length < 24 || !bytes.AsSpan(0, 8).SequenceEqual(png))
        {
            throw new FileProblemException("The button's picture isn't a PNG.");
        }

        // The sizes are looked at before anything is decoded.
        int wide = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16));
        int high = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
        if (wide is < 1 or > MostSide || high is < 1 or > MostSide)
        {
            throw new FileProblemException($"The button's picture is {wide} by {high}; the most is {MostSide} by {MostSide}.");
        }

        if (high % frames != 0)
        {
            throw new FileProblemException($"A strip of {frames} frames needs a height that divides by {frames}; this one is {high}.");
        }

        try
        {
            using var read = new MemoryStream(bytes);
            return Png.Read(read);
        }
        catch (Exception error)
        {
            throw new FileProblemException("The button's picture can't be read: " + error.Message);
        }
    }

    /// <summary>The picture from the themes folder; null, and written down once, when it is missing or can't be used.</summary>
    public static RgbaImage? Load(string name, int frames)
    {
        if (!IsPictureName(name))
        {
            return null;
        }

        string file = Path.Combine(OwnThemes.Folder, name), key = frames + "|" + file;
        DateTime written = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : default;
        if (s_read.TryGetValue(key, out var kept) && kept.Written == written)
        {
            return kept.Image;
        }

        RgbaImage? image = null;
        try
        {
            var info = new FileInfo(file);
            if (!info.Exists || info.Length > MostBytes)
            {
                throw new FileProblemException(info.Exists ? "The button's picture is over 1 MB." : "The button's picture isn't there.");
            }

            image = Decode(File.ReadAllBytes(file), frames);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FileProblemException)
        {
            Log.Write("Start button " + name, error);
        }

        s_read[key] = (written, image);
        return image;
    }

    /// <summary>One frame at exactly the size it is shown at, each pixel the mean of what it stands for.</summary>
    public static ImageSource Frame(string name, RgbaImage of, int frames, int frame, float width, float height, float scale)
    {
        int w = Math.Max(1, (int)MathF.Round(width * scale)), h = Math.Max(1, (int)MathF.Round(height * scale));
        string key = $"{name}{of.GetHashCode()}/{frames}/{frame}:{w}x{h}";
        if (s_faces.TryGetValue(key, out ImageSource? made))
        {
            return made;
        }

        int tall = of.Height / frames, top = tall * frame;
        double stepX = (double)of.Width / w, stepY = (double)tall / h;
        byte[] pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double r = 0, g = 0, b = 0, a = 0, all = 0;
                double x0 = x * stepX, x1 = x0 + stepX, y0 = y * stepY, y1 = y0 + stepY;
                for (int v = (int)y0; v < y1 && v < tall; v++)
                {
                    double up = Math.Min(v + 1, y1) - Math.Max(v, y0);
                    for (int u = (int)x0; u < x1 && u < of.Width; u++)
                    {
                        double share = up * (Math.Min(u + 1, x1) - Math.Max(u, x0));
                        Span<byte> pixel = of.Pixel(u, top + v);
                        double seen = share * pixel[3];
                        (r, g, b, a, all) = (r + (pixel[0] * seen), g + (pixel[1] * seen), b + (pixel[2] * seen), a + seen, all + share);
                    }
                }

                int at = ((y * w) + x) * 4;
                if (a > 0)
                {
                    (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = ((byte)Math.Round(r / a), (byte)Math.Round(g / a), (byte)Math.Round(b / a), (byte)Math.Round(a / all));
                }
            }
        }

        return s_faces[key] = ImageSource.FromPixels(w, h, pixels);
    }
}
