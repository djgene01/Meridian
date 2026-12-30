using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Meridian.Services;

/// <summary>Where a formula finds the names it uses.</summary>
public delegate object? NameReader(string name);

/// <summary>A small language for what a widget shows: numbers, words, lists and the answers of a web service, with
/// functions that only work things out. It can't reach files, programs or the internet, and it always comes to an end.
/// What isn't known yet is null, and so is whatever is worked out from it.</summary>
public sealed class Formula
{
    private const int Longest = 600, Deepest = 40, MostWords = 4000;
    private readonly Func<NameReader, object?> _run;

    private Formula(Func<NameReader, object?> run, HashSet<string> names, HashSet<string> calls) => (_run, Names, Calls) = (run, names, calls);

    /// <summary>The names it reads.</summary>
    public IReadOnlySet<string> Names { get; }

    public IReadOnlySet<string> Calls { get; }

    public object? Run(NameReader names) => _run(names);

    /// <summary>Reads a formula, such as <c>amount * rates.rates[to]</c>.</summary>
    public static Formula Of(string text)
    {
        var reader = new Reader(text);
        return new Formula(reader.Whole(), reader.Names, reader.Calls);
    }

    /// <summary>Reads words with formulas in braces, such as <c>{format(total, 2)} {to}</c>. Two braces are one.</summary>
    public static Formula Words(string text)
    {
        List<Func<NameReader, object?>> parts = [];
        HashSet<string> names = [], calls = [];
        var plain = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '{' or '}' && i + 1 < text.Length && text[i + 1] == c)
            {
                plain.Append(c);
                i++;
            }
            else if (c == '{')
            {
                int end = End(text, i + 1);
                Plain();
                var reader = new Reader(text[(i + 1)..end]);
                parts.Add(reader.Whole());
                names.UnionWith(reader.Names);
                calls.UnionWith(reader.Calls);
                i = end;
            }
            else
            {
                plain.Append(c);
            }
        }

        Plain();
        return new Formula(scope =>
        {
            var words = new StringBuilder();
            foreach (Func<NameReader, object?> part in parts)
            {
                words.Append(Show(part(scope)));
            }

            return Cut(words.ToString());
        }, names, calls);

        void Plain()
        {
            if (plain.Length > 0)
            {
                string said = plain.ToString();
                parts.Add(_ => said);
                plain.Clear();
            }
        }
    }

    private static int End(string text, int from)
    {
        char quote = '\0';
        for (int i = from; i < text.Length; i++)
        {
            char c = text[i];
            if (quote != '\0')
            {
                quote = c == quote ? '\0' : quote;
            }
            else if (c is '"' or '\'')
            {
                quote = c;
            }
            else if (c == '}')
            {
                return i;
            }
        }

        throw new FileProblemException($"\"{OwnThemes.Short(text)}\" has a {{ with no }} after it. Write {{{{ for a brace that is only a brace.");
    }

    // ---- Values ----------------------------------------------------------------------------------------------------

    /// <summary>What isn't known shows as a dash.</summary>
    public static string Show(object? value) => value switch
    {
        null => "–",
        string words => words,
        bool yes => yes ? "yes" : "no",
        double number => double.IsFinite(number) ? Math.Round(number, 10).ToString("0.##########", CultureInfo.CurrentCulture) : "–",
        List<object?> list => string.Join(", ", list.Take(50).Select(Show)),
        Dictionary<string, object?> map => $"{map.Count} fields",
        _ => "",
    };

    public static bool IsTrue(object? value) => value switch
    {
        null => false,
        bool yes => yes,
        double number => number != 0 && !double.IsNaN(number),
        string words => words.Length > 0,
        List<object?> list => list.Count > 0,
        _ => true,
    };

    public static double? Number(object? value) => value switch
    {
        double number when double.IsFinite(number) => number,
        bool yes => yes ? 1 : 0,
        string words when double.TryParse(words, NumberStyles.Float, CultureInfo.InvariantCulture, out double read) && double.IsFinite(read) => read,
        _ => null,
    };

    public static object? From(JsonElement json) => json.ValueKind switch
    {
        JsonValueKind.Number => json.GetDouble(),
        JsonValueKind.String => json.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Array => json.EnumerateArray().Select(From).ToList(),
        JsonValueKind.Object => FromObject(json),
        _ => null,
    };

    private static Dictionary<string, object?> FromObject(JsonElement json)
    {
        Dictionary<string, object?> map = [];
        foreach (JsonProperty field in json.EnumerateObject())
        {
            map[field.Name] = From(field.Value);
        }

        return map;
    }

    private static string Cut(string words) => words.Length <= MostWords ? words : words[..MostWords];

    private static bool Same(object? a, object? b) =>
        a is string || b is string ? a != null && b != null && string.Equals(Show(a), Show(b), StringComparison.Ordinal)
        : a == null || b == null ? a == b
        : Number(a) is { } x && Number(b) is { } y ? x == y : ReferenceEquals(a, b);

    private static int? Order(object? a, object? b) =>
        a is string first && b is string second ? string.Compare(first, second, StringComparison.CurrentCultureIgnoreCase)
        : Number(a) is { } x && Number(b) is { } y ? x.CompareTo(y) : null;

    private static object? Inside(object? of, object? key) => (of, key) switch
    {
        (Dictionary<string, object?> map, not null) => map.GetValueOrDefault(key as string ?? Show(key)),
        (List<object?> list, not null) when Number(key) is { } at => At(list, at),
        (List<object?> list, "length") => (double)list.Count,
        (string words, "length") => (double)words.Length,
        (string words, not null) when Number(key) is { } at && at >= 0 && at < words.Length => words[(int)at].ToString(),
        _ => null,
    };

    private static object? At(List<object?> list, double at)
    {
        int index = at < 0 ? (int)Math.Max(at, -1e6) + list.Count : (int)Math.Min(at, 1e6);
        return index >= 0 && index < list.Count ? list[index] : null;
    }

    // ---- Functions -------------------------------------------------------------------------------------------------

    private readonly record struct Function(int Least, int Most, string Form, Func<object?[], object?> Run);

    private static readonly Dictionary<string, Function> s_functions = new(StringComparer.Ordinal)
    {
        ["round"] = new(1, 2, "round(number, decimals)", static a => Num(a[0], x => Math.Round(x, Places(a, 1, 0), MidpointRounding.AwayFromZero))),
        ["floor"] = new(1, 1, "floor(number)", static a => Num(a[0], Math.Floor)),
        ["ceil"] = new(1, 1, "ceil(number)", static a => Num(a[0], Math.Ceiling)),
        ["abs"] = new(1, 1, "abs(number)", static a => Num(a[0], Math.Abs)),
        ["sqrt"] = new(1, 1, "sqrt(number)", static a => Num(a[0], Math.Sqrt)),
        ["ln"] = new(1, 1, "ln(number)", static a => Num(a[0], Math.Log)),
        ["log"] = new(1, 1, "log(number), to base 10", static a => Num(a[0], Math.Log10)),
        ["exp"] = new(1, 1, "exp(number)", static a => Num(a[0], Math.Exp)),
        ["sin"] = new(1, 1, "sin(radians)", static a => Num(a[0], Math.Sin)),
        ["cos"] = new(1, 1, "cos(radians)", static a => Num(a[0], Math.Cos)),
        ["tan"] = new(1, 1, "tan(radians)", static a => Num(a[0], Math.Tan)),
        ["min"] = new(1, 20, "min(a, b, ...) or min(list)", static a => Numbers(a) is { Count: > 0 } n ? n.Min() : null),
        ["max"] = new(1, 20, "max(a, b, ...) or max(list)", static a => Numbers(a) is { Count: > 0 } n ? n.Max() : null),
        ["sum"] = new(1, 20, "sum(list)", static a => Numbers(a) is { Count: > 0 } n ? n.Sum() : null),
        ["average"] = new(1, 20, "average(list)", static a => Numbers(a) is { Count: > 0 } n ? n.Average() : null),
        ["number"] = new(1, 1, "number(text)", static a => Number(a[0])),
        ["text"] = new(1, 1, "text(value)", static a => Show(a[0])),
        ["format"] = new(1, 2, "format(number, decimals)", static a => Number(a[0]) is { } x ? x.ToString("N" + Places(a, 1, 2), CultureInfo.CurrentCulture) : null),
        ["percent"] = new(1, 2, "percent(fraction, decimals)", static a => Number(a[0]) is { } x ? (x * 100).ToString("N" + Places(a, 1, 0), CultureInfo.CurrentCulture) + "%" : null),
        ["upper"] = new(1, 1, "upper(text)", static a => (a[0] as string)?.ToUpper(CultureInfo.CurrentCulture)),
        ["lower"] = new(1, 1, "lower(text)", static a => (a[0] as string)?.ToLower(CultureInfo.CurrentCulture)),
        ["trim"] = new(1, 1, "trim(text)", static a => (a[0] as string)?.Trim()),
        ["replace"] = new(3, 3, "replace(text, what, by)", static a => a is [string text, string { Length: > 0 } what, string by] ? Cut(text.Replace(what, by, StringComparison.Ordinal)) : a[0]),
        ["split"] = new(2, 2, "split(text, by)", static a => a is [string text, string { Length: > 0 } by] ? text.Split(by).Select(static part => (object?)part).ToList() : null),
        ["join"] = new(2, 2, "join(list, between)", static a => a is [List<object?> list, string between] ? Cut(string.Join(between, list.Take(500).Select(Show))) : null),
        ["length"] = new(1, 1, "length(list or text)", static a => a[0] switch { string words => words.Length, List<object?> list => list.Count, Dictionary<string, object?> map => (double)map.Count, _ => null }),
        ["keys"] = new(1, 1, "keys(object)", static a => (a[0] as Dictionary<string, object?>)?.Keys.Select(static key => (object?)key).ToList()),
        ["values"] = new(1, 1, "values(object)", static a => (a[0] as Dictionary<string, object?>)?.Values.ToList()),
        ["pluck"] = new(2, 2, "pluck(list, \"field\")", static a => (a[0] as List<object?>)?.Select(item => Inside(item, a[1])).ToList()),
        ["first"] = new(1, 2, "first(list, how many)", static a => a[0] is List<object?> list ? a.Length == 1 ? list.FirstOrDefault() : list.Take(Count(a[1])).ToList() : null),
        ["last"] = new(1, 2, "last(list, how many)", static a => a[0] is List<object?> list ? a.Length == 1 ? list.LastOrDefault() : list.TakeLast(Count(a[1])).ToList() : null),
        ["slice"] = new(3, 3, "slice(list or text, from, how many)", static a => a[0] switch
        {
            List<object?> list => list.Skip(Count(a[1])).Take(Count(a[2])).ToList(),
            string words => new string([.. words.Skip(Count(a[1])).Take(Count(a[2]))]),
            _ => null,
        }),
        ["reverse"] = new(1, 1, "reverse(list)", static a => a[0] is List<object?> list ? Enumerable.Reverse(list).ToList() : null),
        ["sort"] = new(1, 2, "sort(list) or sort(list, \"field\")", static a => a[0] is List<object?> list ? list.Order(Comparer<object?>.Create((x, y) =>
            Order(a.Length == 1 ? x : Inside(x, a[1]), a.Length == 1 ? y : Inside(y, a[1])) ?? 0)).ToList() : null),
        ["concat"] = new(2, 10, "concat(list, list)", static a => a.SelectMany(static part => part as List<object?> ?? [part]).ToList()),
        ["list"] = new(0, 40, "list(a, b, ...)", static a => a.ToList()),
        ["contains"] = new(2, 2, "contains(list or text, what)", static a => a[0] switch
        {
            string words => words.Contains(Show(a[1]), StringComparison.CurrentCultureIgnoreCase),
            List<object?> list => list.Any(item => Same(item, a[1])),
            Dictionary<string, object?> map => map.ContainsKey(Show(a[1])),
            _ => null,
        }),
        ["time"] = new(1, 3, "time(\"HH:mm\", \"Asia/Tokyo\") for now, or time(\"d MMM\", null, seconds)", static a => Clock(a[0], a.Length > 1 ? a[1] : null, a.Length > 2 ? a[2] : Now())),
        ["seconds"] = new(1, 1, "seconds(\"2027-01-31T18:00\")", static a =>
            a[0] is string words && DateTimeOffset.TryParse(words, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTimeOffset at) ? (double)at.ToUnixTimeSeconds() : null),
        ["days_until"] = new(1, 1, "days_until(\"2027-01-31\")", static a =>
            a[0] is string words && DateTime.TryParse(words, CultureInfo.InvariantCulture, out DateTime day) ? (day.Date - DateTime.Today).TotalDays : null),
    };

    /// <summary>Every function there is, as it is written.</summary>
    public static IEnumerable<string> Functions => s_functions.Values.Select(static function => function.Form);

    private static double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;

    private static object? Num(object? value, Func<double, double> of) => Number(value) is { } x && of(x) is var y && double.IsFinite(y) ? y : null;

    private static int Places(object?[] a, int at, int usual) => a.Length > at && Number(a[at]) is { } places ? (int)Math.Clamp(places, 0, 10) : usual;

    private static int Count(object? value) => (int)Math.Clamp(Number(value) ?? 0, 0, 100000);

    private static List<double> Numbers(object?[] a) => [.. a.SelectMany(static part => part as List<object?> ?? [part]).Select(Number).OfType<double>()];

    private static string? Clock(object? pattern, object? zone, object? at)
    {
        if (pattern is not string { Length: > 0 and < 60 } form || Number(at) is not { } seconds || Math.Abs(seconds) > 2e11)
        {
            return null;
        }

        try
        {
            DateTimeOffset when = DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000));
            when = zone is string { Length: > 0 } id ? TimeZoneInfo.ConvertTimeBySystemTimeZoneId(when, id) : when.ToLocalTime();
            // One letter alone is the name of a whole form in .NET, which isn't what "H" is written for.
            return when.ToString(form.Length == 1 ? "%" + form : form, CultureInfo.CurrentCulture);
        }
        catch (Exception error) when (error is TimeZoneNotFoundException or InvalidTimeZoneException or FormatException)
        {
            throw new FileProblemException(error is FormatException
                ? $"time can't use the pattern \"{form}\". Write it as \"HH:mm\" or \"ddd d MMM\"."
                : $"There is no time zone \"{OwnThemes.Short((string)zone!)}\". Write it as \"Asia/Tokyo\" or \"Europe/London\".");
        }
    }

    // ---- Reading ---------------------------------------------------------------------------------------------------

    private sealed class Reader(string text)
    {
        private int _at, _deep;

        public HashSet<string> Names { get; } = [];

        public HashSet<string> Calls { get; } = [];

        public Func<NameReader, object?> Whole()
        {
            if (text.Length > Longest)
            {
                throw new FileProblemException($"A formula has at most {Longest} characters.");
            }

            Func<NameReader, object?> whole = Choice();
            Skip();
            return _at == text.Length ? whole : throw Wrong(text[_at] == '=' ? "Compare with ==" : $"\"{text[_at]}\" isn't expected there");
        }

        private FileProblemException Wrong(string what) => new($"The formula \"{OwnThemes.Short(text)}\" can't be read: {what} (at character {_at + 1}).");

        private void Skip()
        {
            while (_at < text.Length && char.IsWhiteSpace(text[_at]))
            {
                _at++;
            }
        }

        private bool Take(string sign)
        {
            Skip();
            if (string.CompareOrdinal(text, _at, sign, 0, sign.Length) != 0)
            {
                return false;
            }

            _at += sign.Length;
            return true;
        }

        private void Need(string sign)
        {
            if (!Take(sign))
            {
                throw Wrong($"{sign} is missing");
            }
        }

        // cond ? a : b
        private Func<NameReader, object?> Choice()
        {
            if (++_deep > Deepest)
            {
                throw Wrong("it has too many brackets inside each other");
            }

            Func<NameReader, object?> first = Either();
            if (Take("?"))
            {
                Func<NameReader, object?> yes = Choice();
                Need(":");
                Func<NameReader, object?> no = Choice(), when = first;
                first = names => IsTrue(when(names)) ? yes(names) : no(names);
            }

            _deep--;
            return first;
        }

        private Func<NameReader, object?> Either()
        {
            Func<NameReader, object?> left = Both();
            while (Take("||"))
            {
                Func<NameReader, object?> a = left, b = Both();
                left = names => a(names) is var x && IsTrue(x) ? x : b(names);
            }

            return left;
        }

        private Func<NameReader, object?> Both()
        {
            Func<NameReader, object?> left = Compared();
            while (Take("&&"))
            {
                Func<NameReader, object?> a = left, b = Compared();
                left = names => a(names) is var x && !IsTrue(x) ? x : b(names);
            }

            return left;
        }

        private Func<NameReader, object?> Compared()
        {
            Func<NameReader, object?> a = Sum();
            if (Take("=="))
            {
                Func<NameReader, object?> b = Sum();
                return names => Same(a(names), b(names));
            }

            if (Take("!="))
            {
                Func<NameReader, object?> b = Sum();
                return names => !Same(a(names), b(names));
            }

            if (Take("<="))
            {
                Func<NameReader, object?> b = Sum();
                return names => Order(a(names), b(names)) is { } order ? order <= 0 : null;
            }

            if (Take(">="))
            {
                Func<NameReader, object?> b = Sum();
                return names => Order(a(names), b(names)) is { } order ? order >= 0 : null;
            }

            if (Take("<"))
            {
                Func<NameReader, object?> b = Sum();
                return names => Order(a(names), b(names)) is { } order ? order < 0 : null;
            }

            if (Take(">"))
            {
                Func<NameReader, object?> b = Sum();
                return names => Order(a(names), b(names)) is { } order ? order > 0 : null;
            }

            return a;
        }

        private Func<NameReader, object?> Sum()
        {
            Func<NameReader, object?> left = Product();
            while (true)
            {
                Func<NameReader, object?> a = left;
                if (Take("+"))
                {
                    Func<NameReader, object?> b = Product();
                    left = names => (a(names), b(names)) switch
                    {
                        (string x, var y) => Cut(x + Show(y)),
                        (var x, string y) => Cut(Show(x) + y),
                        var (x, y) => Two(x, y, static (p, q) => p + q),
                    };
                }
                else if (Take("-"))
                {
                    Func<NameReader, object?> b = Product();
                    left = names => Two(a(names), b(names), static (p, q) => p - q);
                }
                else
                {
                    return left;
                }
            }
        }

        private Func<NameReader, object?> Product()
        {
            Func<NameReader, object?> left = Signed();
            while (true)
            {
                Func<NameReader, object?> a = left;
                if (Take("*"))
                {
                    Func<NameReader, object?> b = Signed();
                    left = names => Two(a(names), b(names), static (p, q) => p * q);
                }
                else if (Take("/"))
                {
                    Func<NameReader, object?> b = Signed();
                    left = names => Two(a(names), b(names), static (p, q) => p / q);
                }
                else if (Take("%"))
                {
                    Func<NameReader, object?> b = Signed();
                    // As a clock counts: -1 % 12 is 11.
                    left = names => Two(a(names), b(names), static (p, q) => p - (q * Math.Floor(p / q)));
                }
                else
                {
                    return left;
                }
            }
        }

        private static object? Two(object? a, object? b, Func<double, double, double> of) =>
            Number(a) is { } x && Number(b) is { } y && of(x, y) is var z && double.IsFinite(z) ? z : null;

        private Func<NameReader, object?> Signed()
        {
            if (++_deep > Deepest)
            {
                throw Wrong("it has too many signs in a row");
            }

            Func<NameReader, object?> value;
            Skip();
            if (Take("-"))
            {
                Func<NameReader, object?> of = Signed();
                value = names => Num(of(names), static x => -x);
            }
            else if (_at + 1 < text.Length && text[_at] == '!' && text[_at + 1] != '=' && Take("!"))
            {
                Func<NameReader, object?> of = Signed();
                value = names => !IsTrue(of(names));
            }
            else
            {
                value = Followed();
                if (Take("^"))
                {
                    Func<NameReader, object?> a = value, b = Signed();
                    value = names => Two(a(names), b(names), Math.Pow);
                }
            }

            _deep--;
            return value;
        }

        // value.field[at]
        private Func<NameReader, object?> Followed()
        {
            Func<NameReader, object?> value = One();
            while (true)
            {
                Func<NameReader, object?> of = value;
                if (Take("."))
                {
                    string field = Name() ?? throw Wrong("a field's name is missing after the dot; write one with other signs in it as [\"my-field\"]");
                    value = names => Inside(of(names), field);
                }
                else if (Take("["))
                {
                    Func<NameReader, object?> key = Choice();
                    Need("]");
                    value = names => Inside(of(names), key(names));
                }
                else
                {
                    return value;
                }
            }
        }

        private string? Name()
        {
            Skip();
            int from = _at;
            while (_at < text.Length && (char.IsAsciiLetterOrDigit(text[_at]) || text[_at] == '_'))
            {
                _at++;
            }

            return _at > from ? text[from.._at] : null;
        }

        private Func<NameReader, object?> One()
        {
            Skip();
            if (_at >= text.Length)
            {
                throw Wrong("it ends too soon");
            }

            char c = text[_at];
            if (Take("("))
            {
                Func<NameReader, object?> inside = Choice();
                Need(")");
                return inside;
            }

            if (c is '"' or '\'')
            {
                int end = text.IndexOf(c, _at + 1);
                if (end < 0)
                {
                    throw Wrong("a quote isn't closed");
                }

                string words = text[(_at + 1)..end];
                _at = end + 1;
                return _ => words;
            }

            if (char.IsAsciiDigit(c) || (c == '.' && _at + 1 < text.Length && char.IsAsciiDigit(text[_at + 1])))
            {
                int from = _at;
                while (_at < text.Length && (char.IsAsciiDigit(text[_at]) || text[_at] == '.'))
                {
                    _at++;
                }

                if (!double.TryParse(text.AsSpan(from, _at - from), NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
                {
                    throw Wrong("that isn't a number");
                }

                object boxed = number;
                return _ => boxed;
            }

            string name = Name() ?? throw Wrong($"\"{c}\" isn't expected there");
            switch (name)
            {
                case "true":
                    return static _ => true;
                case "false":
                    return static _ => false;
                case "null":
                    return static _ => null;
                case "now":
                    Calls.Add("time");
                    return static _ => Now();
            }

            if (!Take("("))
            {
                Names.Add(name);
                return names => names(name);
            }

            if (!s_functions.TryGetValue(name, out Function function))
            {
                throw Wrong($"there is no function {name}. There are: {string.Join(", ", s_functions.Keys)}");
            }

            List<Func<NameReader, object?>> given = [];
            if (!Take(")"))
            {
                do
                {
                    given.Add(Choice());
                }
                while (Take(","));
                Need(")");
            }

            if (given.Count < function.Least || given.Count > function.Most)
            {
                throw Wrong($"it is written {function.Form}");
            }

            Calls.Add(name);
            Func<NameReader, object?>[] all = [.. given];
            return names => function.Run(Array.ConvertAll(all, one => one(names)));
        }
    }
}
