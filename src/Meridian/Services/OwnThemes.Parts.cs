using System.Globalization;
using Meridian.Ui;

namespace Meridian.Services;

/// <summary>One entry of a theme file's "parts".</summary>
public sealed class ThemeLook
{
    public string[]? Fill { get; set; }

    public int? Angle { get; set; }

    public string? Edge { get; set; }

    public string? Top { get; set; }

    public string? Bottom { get; set; }

    public string? Left { get; set; }

    public string? Right { get; set; }

    public int? Thickness { get; set; }

    public int[]? Radius { get; set; }

    public string? Text { get; set; }

    public string? Shadow { get; set; }
}

public static partial class OwnThemes
{
    // Words on painted parts are short and mostly bold, so they are held to the contrast asked of large text.
    private const float PartContrast = 3;

    private static Dictionary<string, PartLook> PartsOf(Dictionary<string, ThemeLook>? asked, List<string> notes)
    {
        Dictionary<string, PartLook> parts = new(StringComparer.Ordinal);
        foreach ((string name, ThemeLook look) in asked ?? [])
        {
            if (!PartLook.Names.Contains(name))
            {
                throw new FileProblemException($"\"parts\" has no part \"{Short(name)}\"; they are {string.Join(", ", PartLook.Names)}.");
            }

            parts[name] = PartOf(look ?? throw new FileProblemException($"\"parts.{name}\" is empty."), "parts." + name, notes);
        }

        return parts;
    }

    private static PartLook PartOf(ThemeLook asked, string what, List<string> notes)
    {
        List<ColorF> fill = [];
        List<float> at = [];
        foreach (string stop in asked.Fill ?? [])
        {
            string[] said = (stop ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            float place = -1;
            if (said.Length == 2 && said[1].EndsWith('%') && float.TryParse(said[1][..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out float percent)
                && percent is >= 0 and <= 100)
            {
                place = percent / 100;
            }
            else if (said.Length != 1)
            {
                throw new FileProblemException($"\"{what}.fill\" has \"{Short(stop ?? "")}\"; a colour is \"#rrggbb\", or \"#rrggbb 40%\" to say where it stands.");
            }

            fill.Add(Color(said[0], what + ".fill")!.Value);
            if (place >= 0)
            {
                at.Add(place);
            }
        }

        if (fill.Count > 12 || (at.Count > 0 && (at.Count != fill.Count || !at.SequenceEqual(at.Order()))))
        {
            throw new FileProblemException($"\"{what}.fill\" takes at most 12 colours; give every one its place, in rising order, or none of them.");
        }

        if (asked.Radius is { } radius && (radius.Length is not (1 or 4) || radius.Any(static r => r is < 0 or > 40)))
        {
            throw new FileProblemException($"\"{what}.radius\" is one number for all corners or four (top left, top right, bottom right, bottom left), each 0 to 40.");
        }

        var look = new PartLook
        {
            Fill = [.. fill],
            At = [.. at],
            Angle = Within(asked.Angle, what + ".angle", 0, 359) ?? 180,
            Edge = Color(asked.Edge, what + ".edge"),
            Top = Color(asked.Top, what + ".top"),
            Bottom = Color(asked.Bottom, what + ".bottom"),
            Left = Color(asked.Left, what + ".left"),
            Right = Color(asked.Right, what + ".right"),
            Thickness = Within(asked.Thickness, what + ".thickness", 1, 4) ?? 1,
            Radius = asked.Radius is { } r ? r.Length == 1 ? [r[0], r[0], r[0], r[0]] : [.. r.Select(static v => (float)v)] : [],
            Text = Color(asked.Text, what + ".text"),
            Shadow = Color(asked.Shadow, what + ".shadow"),
        };
        if (look.Text is { } ink && look.Fill.Length > 0)
        {
            // Judged against the colour most of the part has: a gloss line shouldn't decide it.
            ColorF mean = new(0, 0, 0, 1);
            float r2 = 0, g = 0, b = 0;
            for (int i = 0; i < 16; i++)
            {
                ColorF sample = look.Sample((i + 0.5f) / 16);
                (r2, g, b) = (r2 + sample.R, g + sample.G, b + sample.B);
            }

            mean = new ColorF(r2 / 16, g / 16, b / 16, 1);
            if (ink.Contrast(mean) < PartContrast)
            {
                ColorF shown = ink.ReadableOn(mean, PartContrast + 0.05f);
                notes.Add($"{what}.text was {Hex(ink)}, too close to its fill to read (it needs a contrast of {PartContrast}), so it is shown as {Hex(shown)}.");
                look = look with { Text = shown };
            }
        }

        return look;
    }

    private static Dictionary<string, ThemeLook>? DescribeParts(Skin skin) => skin.Parts.Count == 0 ? null : skin.Parts.ToDictionary(
        static part => part.Key,
        static part => new ThemeLook
        {
            Fill = part.Value.Fill.Length == 0 ? null
                : [.. part.Value.Fill.Select((color, i) => i < part.Value.At.Length ? string.Create(CultureInfo.InvariantCulture, $"{Hex(color)} {part.Value.At[i] * 100:0.#}%") : Hex(color))],
            Angle = part.Value.Angle == 180 ? null : (int)part.Value.Angle,
            Edge = part.Value.Edge is { } edge ? Hex(edge) : null,
            Top = part.Value.Top is { } top ? Hex(top) : null,
            Bottom = part.Value.Bottom is { } bottom ? Hex(bottom) : null,
            Left = part.Value.Left is { } left ? Hex(left) : null,
            Right = part.Value.Right is { } right ? Hex(right) : null,
            Thickness = part.Value.Thickness == 1 ? null : (int)part.Value.Thickness,
            Radius = part.Value.Radius.Length == 0 ? null : [.. part.Value.Radius.Select(static r => (int)r)],
            Text = part.Value.Text is { } text ? Hex(text) : null,
            Shadow = part.Value.Shadow is { } shadow ? Hex(shadow) : null,
        });
}
