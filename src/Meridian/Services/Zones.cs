namespace Meridian.Services;

/// <summary>A part of the screen a window can fill, as fractions of what the bar leaves free.</summary>
public readonly record struct Zone(string Name, float Left, float Top, float Right, float Bottom);

public static class Zones
{
    private const float Third = 1 / 3f;

    /// <summary>The first is the whole screen, which is a window maximised rather than one as large.</summary>
    public static readonly Zone[] All =
    [
        new("Whole screen", 0, 0, 1, 1),
        new("Left half", 0, 0, 0.5f, 1),
        new("Right half", 0.5f, 0, 1, 1),
        new("Left third", 0, 0, Third, 1),
        new("Middle third", Third, 0, 2 * Third, 1),
        new("Right third", 2 * Third, 0, 1, 1),
        new("Left two thirds", 0, 0, 2 * Third, 1),
        new("Right two thirds", Third, 0, 1, 1),
        new("Top left quarter", 0, 0, 0.5f, 0.5f),
        new("Top right quarter", 0.5f, 0, 1, 0.5f),
        new("Bottom left quarter", 0, 0.5f, 0.5f, 1),
        new("Bottom right quarter", 0.5f, 0.5f, 1, 1),
    ];
}
