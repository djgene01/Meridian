using Meridian.Ui;

namespace Meridian.Services;

/// <summary>A theme file's "startButton".</summary>
public sealed class ThemeStartButton
{
    public string? Label { get; set; }

    public string? Font { get; set; }

    public bool? Bold { get; set; }

    public bool? Italic { get; set; }

    public int? TextSize { get; set; }

    public string? TextShadow { get; set; }

    /// <summary>none, meridian, compass, sun or leaf.</summary>
    public string? Icon { get; set; }

    public int? IconSize { get; set; }

    public string? IconColor { get; set; }

    /// <summary>square, rounded, outer-round or circle.</summary>
    public string? Shape { get; set; }

    public int? Width { get; set; }

    public int? Height { get; set; }

    public ThemeStartLook? Rest { get; set; }

    public ThemeStartLook? Hover { get; set; }

    public ThemeStartLook? Open { get; set; }

    public string? Picture { get; set; }

    public int? Frames { get; set; }
}

/// <summary>One state of a drawn start button.</summary>
public sealed class ThemeStartLook
{
    public string[]? Fill { get; set; }

    public string? Text { get; set; }

    public string? Edge { get; set; }
}

public static partial class OwnThemes
{
    public static readonly string[] Menus = ["meridian", "classic95", "classic98", "xp", "seven", "tiles"];
    public static readonly string[] Shapes = ["square", "rounded", "outer-round", "circle"];
    public static readonly string[] StartIcons = ["meridian", "compass", "sun", "leaf", "none"];

    private static StartStyle MenuOf(string? menu) => (StartStyle)(One(menu, "startMenu", Menus) ?? 0);

    private static StartButton StartOf(ThemeFile file, ColorF barGround, List<string> notes)
    {
        string? word = Words(file.StartLabel, "startLabel", 12);
        if (file.StartButton is not { } asked)
        {
            return new() { Label = word };
        }

        string? label = Words(asked.Label, "startButton.label", 24) ?? word;
        float size = Within(asked.TextSize, "startButton.textSize", 10, 24) ?? 14;
        bool bold = asked.Bold ?? true;

        // Large bold words are read at a lower contrast than small ones.
        float need = bold && size >= 18 ? 3 : 4.5f;
        StartLook? rest = LookOf(asked.Rest, "startButton.rest", barGround, need, notes);
        StartLook? hover = LookOf(asked.Hover, "startButton.hover", barGround, need, notes);
        StartLook? open = LookOf(asked.Open, "startButton.open", barGround, need, notes);
        var shape = (StartShape)(One(asked.Shape, "startButton.shape", Shapes) ?? (int)StartShape.Rounded);
        if (rest == null && (hover != null || open != null || (asked.Picture == null && shape is StartShape.Circle or StartShape.OuterRound)))
        {
            throw new FileProblemException("\"startButton\" needs \"rest\" with a \"fill\" for that shape, or for \"hover\" and \"open\" to start from.");
        }

        if (asked.Picture != null && !StartButton.IsPictureName(asked.Picture))
        {
            throw new FileProblemException($"\"startButton.picture\" is \"{Short(asked.Picture)}\"; it is the plain name of a PNG in the themes folder, such as \"night-start.png\".");
        }

        if (asked.Frames is not (null or 1 or 3))
        {
            throw new FileProblemException("\"startButton.frames\" is 1, or 3 for a strip of rest, hover and pressed.");
        }

        return new StartButton
        {
            Label = label,
            Font = Font(asked.Font, "startButton.font"),
            Bold = bold,
            Italic = asked.Italic ?? false,
            TextSize = asked.TextSize,
            TextShadow = Color(asked.TextShadow, "startButton.textShadow"),
            Icon = One(asked.Icon, "startButton.icon", StartIcons) is { } icon ? Enum.Parse<StartIcon>(StartIcons[icon], ignoreCase: true) : default,
            IconSize = Within(asked.IconSize, "startButton.iconSize", 12, 40) ?? 20,
            IconColor = Color(asked.IconColor, "startButton.iconColor"),
            Shape = shape,
            Width = Within(asked.Width, "startButton.width", 24, 240),
            Height = Within(asked.Height, "startButton.height", 24, 64),
            Rest = rest,
            Hover = hover,
            Open = open,
            Picture = asked.Picture,
            Frames = asked.Frames ?? 1,
        };
    }

    private static StartLook? LookOf(ThemeStartLook? asked, string what, ColorF barGround, float need, List<string> notes)
    {
        if (asked == null)
        {
            return null;
        }

        if (asked.Fill is not { Length: >= 1 and <= 6 })
        {
            throw new FileProblemException($"\"{what}.fill\" is a list of 1 to 6 colours from top to bottom.");
        }

        ColorF[] fill = [.. asked.Fill.Select(one => Color(one, what + ".fill") ?? throw Missing(what + ".fill"))];
        float Worst(ColorF ink) => fill.Min(ground => ink.Contrast(ground));
        ColorF best = Worst(ColorF.White) >= Worst(ColorF.Black) ? ColorF.White : ColorF.Black;
        ColorF ink = Color(asked.Text, what + ".text") ?? best;
        if (Worst(ink) < need)
        {
            if (Worst(best) < need)
            {
                throw new FileProblemException($"No colour can be read on all of \"{what}.fill\". Make its colours all dark or all light: the words need a contrast of {need.ToString(System.Globalization.CultureInfo.InvariantCulture)} on each.");
            }

            if (asked.Text != null)
            {
                notes.Add($"{what}.text was {Hex(ink)}, too close to its fill to read easily, so it is shown as {Hex(best)}.");
            }

            ink = best;
        }

        return new StartLook(fill, ink, Color(asked.Edge, what + ".edge"));
    }

    private static ThemeStartButton? DescribeStart(StartButton button)
    {
        // A button with nothing but a word is what "startLabel" alone says.
        if (button with { Label = null } == new StartButton())
        {
            return null;
        }

        static ThemeStartLook? Look(StartLook? look) => look == null ? null
            : new() { Fill = [.. look.Fill.Select(Hex)], Text = Hex(look.Text), Edge = look.Edge is { } edge ? Hex(edge) : null };

        return new ThemeStartButton
        {
            Label = button.Label, Font = button.Font, Bold = button.Bold, Italic = button.Italic, TextSize = (int?)button.TextSize,
            TextShadow = button.TextShadow is { } shadow ? Hex(shadow) : null, Icon = StartIcons[(int)button.Icon], IconSize = (int)button.IconSize,
            IconColor = button.IconColor is { } tint ? Hex(tint) : null, Shape = Shapes[(int)button.Shape], Width = (int?)button.Width,
            Height = (int?)button.Height, Rest = Look(button.Rest), Hover = Look(button.Hover), Open = Look(button.Open),
            Picture = button.Picture, Frames = button.Picture == null ? null : button.Frames,
        };
    }
}
