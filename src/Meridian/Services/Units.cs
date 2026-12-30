using System.Globalization;

namespace Meridian.Services;

/// <summary>Turns "5 km in miles" typed in the launcher into the answer.</summary>
public static class Units
{
    private enum Kind { Length, Mass, Temperature, Volume, Area, Speed, Data, Time, Energy }

    /// <summary>A unit, how many of its kind's base unit it is, and for temperatures where its zero lies.</summary>
    private sealed record Unit(Kind Kind, string Sign, double Size, double Zero, string[] Names);

    private static Unit Of(Kind kind, string sign, double size, params string[] names) => new(kind, sign, size, 0, names);

    private static readonly Unit[] s_units =
    [
        Of(Kind.Length, "mm", 0.001, "mm", "millimetre", "millimeter"),
        Of(Kind.Length, "cm", 0.01, "cm", "centimetre", "centimeter"),
        Of(Kind.Length, "m", 1, "m", "metre", "meter"),
        Of(Kind.Length, "km", 1000, "km", "kilometre", "kilometer"),
        Of(Kind.Length, "in", 0.0254, "in", "inch", "inches", "\""),
        Of(Kind.Length, "ft", 0.3048, "ft", "foot", "feet", "'"),
        Of(Kind.Length, "yd", 0.9144, "yd", "yard"),
        Of(Kind.Length, "miles", 1609.344, "mi", "mile"),
        Of(Kind.Length, "nautical miles", 1852, "nmi", "nautical mile"),
        Of(Kind.Mass, "mg", 0.000001, "mg", "milligram"),
        Of(Kind.Mass, "g", 0.001, "g", "gram"),
        Of(Kind.Mass, "kg", 1, "kg", "kilo", "kilogram"),
        Of(Kind.Mass, "tonnes", 1000, "t", "tonne"),
        Of(Kind.Mass, "oz", 0.028349523125, "oz", "ounce"),
        Of(Kind.Mass, "lb", 0.45359237, "lb", "pound"),
        Of(Kind.Mass, "stone", 6.35029318, "st", "stone"),
        new(Kind.Temperature, "°C", 1, 273.15, ["c", "°c", "celsius"]),
        new(Kind.Temperature, "°F", 5 / 9.0, 459.67, ["f", "°f", "fahrenheit"]),
        new(Kind.Temperature, "K", 1, 0, ["k", "kelvin"]),
        Of(Kind.Volume, "ml", 0.001, "ml", "millilitre", "milliliter"),
        Of(Kind.Volume, "l", 1, "l", "litre", "liter"),
        Of(Kind.Volume, "m³", 1000, "m3", "m³", "cubic metre", "cubic meter"),
        Of(Kind.Volume, "teaspoons", 0.00492892159375, "tsp", "teaspoon"),
        Of(Kind.Volume, "tablespoons", 0.01478676478125, "tbsp", "tablespoon"),
        Of(Kind.Volume, "US cups", 0.2365882365, "cup", "us cup"),
        Of(Kind.Volume, "US fl oz", 0.0295735295625, "fl oz", "floz", "fluid ounce"),
        Of(Kind.Volume, "US pints", 0.473176473, "us pint"),
        Of(Kind.Volume, "UK pints", 0.56826125, "pt", "pint", "uk pint"),
        Of(Kind.Volume, "US gallons", 3.785411784, "gal", "gallon", "us gallon"),
        Of(Kind.Volume, "UK gallons", 4.54609, "uk gallon", "imperial gallon"),
        Of(Kind.Area, "m²", 1, "m2", "m²", "sqm", "square metre", "square meter"),
        Of(Kind.Area, "km²", 1_000_000, "km2", "km²", "square kilometre", "square kilometer"),
        Of(Kind.Area, "ft²", 0.09290304, "ft2", "ft²", "sqft", "sq ft", "square foot", "square feet"),
        Of(Kind.Area, "hectares", 10_000, "ha", "hectare"),
        Of(Kind.Area, "acres", 4046.8564224, "acre"),
        Of(Kind.Speed, "km/h", 1 / 3.6, "km/h", "kmh", "kph"),
        Of(Kind.Speed, "mph", 0.44704, "mph"),
        Of(Kind.Speed, "m/s", 1, "m/s"),
        Of(Kind.Speed, "knots", 1852 / 3600.0, "kn", "knot"),
        Of(Kind.Data, "bytes", 1, "b", "byte"),
        Of(Kind.Data, "KB", 1e3, "kb", "kilobyte"),
        Of(Kind.Data, "MB", 1e6, "mb", "megabyte"),
        Of(Kind.Data, "GB", 1e9, "gb", "gigabyte"),
        Of(Kind.Data, "TB", 1e12, "tb", "terabyte"),
        Of(Kind.Data, "KiB", 1024, "kib"),
        Of(Kind.Data, "MiB", 1024.0 * 1024, "mib"),
        Of(Kind.Data, "GiB", 1024.0 * 1024 * 1024, "gib"),
        Of(Kind.Data, "TiB", 1024.0 * 1024 * 1024 * 1024, "tib"),
        Of(Kind.Time, "seconds", 1, "s", "sec", "second"),
        Of(Kind.Time, "minutes", 60, "min", "minute"),
        Of(Kind.Time, "hours", 3600, "h", "hr", "hour"),
        Of(Kind.Time, "days", 86_400, "d", "day"),
        Of(Kind.Time, "weeks", 604_800, "week"),
        Of(Kind.Energy, "kJ", 1, "kj", "kilojoule"),
        Of(Kind.Energy, "kcal", 4.184, "kcal", "calorie"),
        Of(Kind.Energy, "kWh", 3600, "kwh"),
    ];

    private static readonly string[] s_between = [" in ", " to ", " as ", " = "];

    public static bool TryConvert(string text, out string answer)
    {
        answer = "";
        string asked = text.Trim().ToLowerInvariant();
        int digits = 0;
        while (digits < asked.Length && (char.IsDigit(asked[digits]) || asked[digits] is '.' or ',' || (digits == 0 && asked[0] == '-')))
        {
            digits++;
        }

        if (digits == 0 || !Calculator.TryNumber(asked[..digits], out double amount))
        {
            return false;
        }

        // Every place it can be split is tried: "3 in in cm" has two.
        string rest = asked[digits..];
        foreach (string word in s_between)
        {
            for (int at = rest.IndexOf(word, StringComparison.Ordinal); at >= 0; at = rest.IndexOf(word, at + 1, StringComparison.Ordinal))
            {
                if (Find(rest[..at]) is { } from && Find(rest[(at + word.Length)..]) is { } to && from.Kind == to.Kind)
                {
                    double value = (((amount + from.Zero) * from.Size) / to.Size) - to.Zero;
                    answer = $"{Rounded(value)} {to.Sign}";
                    return true;
                }
            }
        }

        return false;
    }

    private static Unit? Find(string name)
    {
        name = name.Trim();
        foreach (Unit unit in s_units)
        {
            foreach (string known in unit.Names)
            {
                if (name == known || (known.Length > 2 && name.Length == known.Length + 1 && name[^1] == 's' && name.StartsWith(known, StringComparison.Ordinal)))
                {
                    return unit;
                }
            }
        }

        // "lbs" and "hrs" are written, though their short forms have no plural.
        return name is "lbs" or "hrs" or "mins" or "secs" or "kgs" or "kms" ? Find(name[..^1]) : null;
    }

    /// <summary>To six figures, or to the last whole one of a larger number.</summary>
    private static string Rounded(double value)
    {
        if (value == 0 || Math.Abs(value) >= 1e15)
        {
            return value.ToString("G6", CultureInfo.CurrentCulture);
        }

        int places = 5 - (int)Math.Floor(Math.Log10(Math.Abs(value)));
        return places > 12
            ? value.ToString("G6", CultureInfo.CurrentCulture)
            : Math.Round(value, Math.Clamp(places, 0, 12)).ToString("#,0.############", CultureInfo.CurrentCulture);
    }
}
