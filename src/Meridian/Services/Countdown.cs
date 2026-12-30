using System.Globalization;

namespace Meridian.Services;

/// <summary>A timer that runs. It ends by the computer's clock, so one that slept meanwhile is not late.</summary>
public sealed record Countdown(long Id, string Name, TimeSpan Length, DateTime EndsUtc)
{
    public TimeSpan Left
    {
        get
        {
            TimeSpan left = EndsUtc - DateTime.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>Counted to the second above, so that a new one shows its whole length and the last shows 0:01.</summary>
    public string Shown
    {
        get
        {
            var left = TimeSpan.FromSeconds(Math.Ceiling(Left.TotalSeconds));
            return left.TotalHours >= 1 ? $"{(int)left.TotalHours}:{left.Minutes:00}:{left.Seconds:00}" : $"{left.Minutes}:{left.Seconds:00}";
        }
    }

    /// <summary>"10 min", "1 h 30 min", "45 s".</summary>
    public static string Say(TimeSpan length)
    {
        var parts = new List<string>(3);
        if (length.TotalHours >= 1)
        {
            parts.Add($"{(int)length.TotalHours} h");
        }

        if (length.Minutes > 0)
        {
            parts.Add($"{length.Minutes} min");
        }

        if (length.Seconds > 0)
        {
            parts.Add($"{length.Seconds} s");
        }

        return string.Join(' ', parts);
    }

    /// <summary>Reads "timer 10", "timer 1h 30m bread", "5 min timer" or "timer 2:30". A bare number is minutes, and the
    /// words left over are its name.</summary>
    public static bool TryRead(string text, out TimeSpan length, out string name)
    {
        length = TimeSpan.Zero;
        name = "";
        string asked = text.Trim();
        const string Word = "timer";
        if (asked.StartsWith(Word + " ", StringComparison.OrdinalIgnoreCase))
        {
            asked = asked[Word.Length..];
        }
        else if (asked.EndsWith(" " + Word, StringComparison.OrdinalIgnoreCase))
        {
            asked = asked[..^Word.Length];
        }
        else
        {
            return false;
        }

        var words = new List<string>();
        string[] parts = asked.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        double seconds = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (words.Count == 0 && TryClock(part, out double clock))
            {
                seconds += clock;
                continue;
            }

            int digits = 0;
            while (digits < part.Length && (char.IsDigit(part[digits]) || part[digits] is '.' or ','))
            {
                digits++;
            }

            if (words.Count > 0 || digits == 0 || !Calculator.TryNumber(part[..digits], out double amount))
            {
                if (words.Count > 0 || part is not ("for" or "of" or "and"))
                {
                    words.Add(part);
                }

                continue;
            }

            double each = SecondsIn(part[digits..]);
            if (digits == part.Length)
            {
                each = i + 1 < parts.Length ? SecondsIn(parts[i + 1]) : 0;
                if (each > 0)
                {
                    i++;
                }
                else
                {
                    each = 60;
                }
            }
            else if (each == 0)
            {
                words.Add(part);
                continue;
            }

            seconds += amount * each;
        }

        name = string.Join(' ', words);
        // Up to a day: beyond that it is a date for a calendar.
        if (seconds is < 1 or > 86_400)
        {
            return false;
        }

        length = TimeSpan.FromSeconds(Math.Round(seconds));
        return true;
    }

    private static double SecondsIn(string unit) => unit.ToLowerInvariant() switch
    {
        "s" or "sec" or "secs" or "second" or "seconds" => 1,
        "m" or "min" or "mins" or "minute" or "minutes" => 60,
        "h" or "hr" or "hrs" or "hour" or "hours" => 3600,
        _ => 0,
    };

    private static bool TryClock(string text, out double seconds)
    {
        seconds = 0;
        string[] parts = text.Split(':');
        if (parts.Length is < 2 or > 3)
        {
            return false;
        }

        foreach (string part in parts)
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
            {
                return false;
            }

            seconds = (seconds * 60) + value;
        }

        return true;
    }
}
