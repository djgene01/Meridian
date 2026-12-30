using System.Text.Json;
using System.Text.Json.Serialization;
using CushtyUI.Motion;
using Meridian.Native;

namespace Meridian.Services;

/// <summary>Where a widget's data comes from: an address that answers with JSON.</summary>
public sealed class WidgetSourceFile
{
    public string Name { get; set; } = "";

    public string Url { get; set; } = "";

    public int? EveryMinutes { get; set; }
}

/// <summary>One thing in a widget, or a row, column or list of them.</summary>
public sealed class WidgetPartFile
{
    public string Type { get; set; } = "";

    public string? Text { get; set; }

    public string? Size { get; set; }

    public bool? Bold { get; set; }

    public string? Color { get; set; }

    public string? Align { get; set; }

    public string? Value { get; set; }

    public string? Label { get; set; }

    public string? Placeholder { get; set; }

    public double? Min { get; set; }

    public double? Max { get; set; }

    public double? Step { get; set; }

    public int? Decimals { get; set; }

    /// <summary>A list written out, or a formula for one.</summary>
    public JsonElement? Options { get; set; }

    public string? OptionLabel { get; set; }

    public Dictionary<string, string>? Set { get; set; }

    public string? Open { get; set; }

    public bool? Refresh { get; set; }

    public bool? Primary { get; set; }

    public string? When { get; set; }

    public string? Each { get; set; }

    public int? Most { get; set; }

    public double? Share { get; set; }

    public int? Gap { get; set; }

    public int? Height { get; set; }

    public List<WidgetPartFile>? Children { get; set; }
}

/// <summary>A widget as a person or an agent writes it. It is a description and not a program: Meridian draws it in the
/// theme's own way, fetches its data and works out its formulas.</summary>
public sealed class WidgetFile
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public int? Width { get; set; }

    public int? Height { get; set; }

    public bool? ShowName { get; set; }

    public Dictionary<string, JsonElement>? Values { get; set; }

    public List<WidgetSourceFile>? Sources { get; set; }

    public List<WidgetPartFile> View { get; set; } = [];
}

/// <summary>Where a widget stands: which screen, and how far from its corner in logical pixels.</summary>
public sealed record WidgetPlace(string Screen, int X, int Y);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip, MaxDepth = 24)]
[JsonSerializable(typeof(WidgetFile))]
[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
internal sealed partial class WidgetJson : JsonSerializerContext
{
    private static WidgetJson? s_plain;

    /// <summary>For writing: what a person or an agent reads has its quotes, pluses and letters as they are.</summary>
    public static WidgetJson Plain => s_plain ??= new(new JsonSerializerOptions(Default.Options) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}

public enum PartKind
{
    Text,
    Row,
    Column,
    List,
    Number,
    Input,
    Choice,
    Switch,
    Slider,
    Button,
    Progress,
    Chart,
    Divider,
    Space,
}

/// <summary>A part of a widget, and which line of its list it is in.</summary>
public sealed record PartOf(Widget Widget, WidgetPart Part, int Item);

/// <summary>A part made ready to draw, with what its control holds.</summary>
public sealed class WidgetPart
{
    public required PartKind Kind { get; init; }

    public required WidgetPartFile File { get; init; }

    public int Index { get; init; }

    public WidgetPart[] Children { get; set; } = [];

    public Formula? Text { get; set; }

    public Formula? Value { get; set; }

    public Formula? When { get; set; }

    public Formula? Options { get; set; }

    public Formula? OptionLabel { get; set; }

    public Formula? Open { get; set; }

    public (string Name, Formula To)[] Set { get; set; } = [];

    /// <summary>The value a control changes.</summary>
    public string? Holds { get; set; }

    public NumberState? Number { get; set; }

    public TextEditor? Editor { get; set; }

    public SelectState? Choice { get; set; }

    public SliderState? Slider { get; set; }

    public PlotSeries? Series { get; set; }

    private readonly List<PartOf> _lines = [];

    /// <summary>The part in one line of its list, the same object each time.</summary>
    public PartOf At(Widget widget, int item)
    {
        while (_lines.Count <= item)
        {
            _lines.Add(new PartOf(widget, this, _lines.Count));
        }

        return _lines[item];
    }

    /// <summary>The list it is in, whose lines it is drawn for.</summary>
    public WidgetPart? In { get; set; }

    public int Most => Math.Clamp(File.Most ?? 20, 1, 60);

    /// <summary>The options as the file lists them.</summary>
    public object?[] Written { get; set; } = [];

    public object?[] Offered { get; set; } = [];

    public SelectOption[] Shown { get; set; } = [];

    public string? ShownFor { get; set; }
}

/// <summary>A widget in use.</summary>
public sealed class Widget
{
    public const int Most = 40, MostParts = 120;
    private readonly Dictionary<string, object?> _first = [];
    private readonly List<WidgetPart> _parts = [];

    public WidgetFile File { get; }

    public string Id => File.Id;

    public string Name => File.Name;

    public int Wide { get; }

    public int High { get; }

    public WidgetPart[] View { get; }

    public WidgetSource[] Sources { get; }

    public Dictionary<string, object?> Values { get; } = [];

    /// <summary>What went wrong while it was drawn.</summary>
    public string? Problem { get; private set; }

    /// <summary>How often a clock in it moves on, in seconds; 0 when it has none.</summary>
    public int Beat { get; }

    public bool ReadsSystem { get; }

    public bool IsLive => Beat > 0 || ReadsSystem;

    /// <summary>What it showed when it was last looked at, to draw it again only when that is something else.</summary>
    public string? LastShown { get; set; }

    /// <summary>Its number in this run, which stays the same when its file changes.</summary>
    public int Number { get; set; }

    /// <summary>The screen it is on, and how far from its corner.</summary>
    public MonitorSpot? Spot { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public PointerDrag Lift { get; } = new();

    /// <summary>Reads the computer for the widgets that show it.</summary>
    public static Func<object?>? Readings { get; set; }

    public WidgetPart PartAt(int index) => _parts[index];

    public static string Folder { get; } = Path.Combine(Settings.Folder, "widgets");

    public static string FileOf(string id) => Path.Combine(Folder, id + ".json");

    private static string ValuesOf(string id) => Path.Combine(Folder, "values", id + ".json");

    public static WidgetFile Parse(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, WidgetJson.Default.WidgetFile) ?? throw new FileProblemException("The widget is empty.");
        }
        catch (JsonException error)
        {
            throw new FileProblemException($"The widget can't be read: {error.Message}");
        }
    }

    public static string Write(WidgetFile file) => JsonSerializer.Serialize(file, WidgetJson.Plain.WidgetFile);

    /// <summary>Every widget in the folder with its text; one that can't be used is left out, and written down.</summary>
    public static List<(string Text, Widget Widget)> Read()
    {
        List<(string, Widget)> read = [];
        if (!Directory.Exists(Folder))
        {
            return read;
        }

        foreach (string path in Directory.EnumerateFiles(Folder, "*.json").Order(StringComparer.OrdinalIgnoreCase).Take(Most))
        {
            try
            {
                string text = System.IO.File.ReadAllText(path);
                var widget = new Widget(Parse(text));
                if (widget.Id != Path.GetFileNameWithoutExtension(path))
                {
                    throw new FileProblemException($"{Path.GetFileName(path)} has to be named after its id, which is \"{widget.Id}\".");
                }

                widget.ReadValues();
                read.Add((text, widget));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or FileProblemException)
            {
                Log.Write("Widget " + Path.GetFileName(path), error);
            }
        }

        return read;
    }

    public Widget(WidgetFile file)
    {
        File = file;
        if (!OwnThemes.IsId(file.Id))
        {
            throw new FileProblemException("\"id\" has to be 1 to 40 lower-case letters, digits and hyphens, such as \"currency-converter\".");
        }

        file.Name = OwnThemes.Words(file.Name, "name", 40) ?? throw new FileProblemException("\"name\" is missing: the widget's title, such as \"Currency converter\".");
        Wide = Within(file.Width ?? 280, "width", 160, 640);
        High = Within(file.Height ?? 200, "height", 72, 720);
        foreach ((string name, JsonElement first) in file.Values ?? [])
        {
            CheckName(name);
            if (first.ValueKind is not (JsonValueKind.Number or JsonValueKind.String or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null))
            {
                throw new FileProblemException($"\"values.{name}\" has to be a number, a text, true or false.");
            }

            _first[name] = Values[name] = Formula.From(first);
        }

        List<WidgetSourceFile> sources = file.Sources ?? [];
        if (sources.Count > 6 || Values.Count > 40)
        {
            throw new FileProblemException("A widget has at most 6 sources and 40 values.");
        }

        HashSet<string> known = [.. Values.Keys, "system"];
        foreach (WidgetSourceFile source in sources)
        {
            CheckName(source.Name);
            if (!known.Add(source.Name))
            {
                throw new FileProblemException($"The name \"{source.Name}\" is used twice.");
            }
        }

        // An address may use what the person fills in, but not what another source answered.
        HashSet<string> own = [.. Values.Keys];
        Sources = [.. sources.Select(source => new WidgetSource(source, Known(Formula.Words(source.Url), own, "a source's url")))];
        if (file.View.Count == 0)
        {
            throw new FileProblemException("\"view\" is empty: it lists what the widget shows, such as [{\"type\":\"text\",\"text\":\"Hello\"}].");
        }

        View = [.. file.View.Select(part => Make(part, known, null, 0))];
        int beat = 0;
        foreach (WidgetPart part in _parts)
        {
            foreach (Formula formula in Formulas(part))
            {
                ReadsSystem |= formula.Names.Contains("system");
                if (formula.Calls.Contains("time"))
                {
                    beat = 1;
                }
            }
        }

        Beat = beat;
        if (View.Length > 0)
        {
            // Once through, so that what is wrong is said now and not on the desktop.
            foreach (WidgetPart part in _parts.Where(static part => part.File.Each == null))
            {
                foreach (Formula formula in Formulas(part))
                {
                    formula.Run(Read);
                }
            }
        }
    }

    private static IEnumerable<Formula> Formulas(WidgetPart part) =>
        ((Formula?[])[part.Text, part.Value, part.When, part.Options, part.Open, .. part.Set.Select(static set => set.To)]).OfType<Formula>();

    // ---- Checking --------------------------------------------------------------------------------------------------

    private static void CheckName(string name)
    {
        if (name.Length is 0 or > 40 || !name.All(static c => char.IsAsciiLetterOrDigit(c) || c == '_') || char.IsAsciiDigit(name[0])
            || name is "system" or "item" or "index" or "option" or "now" or "true" or "false" or "null")
        {
            throw new FileProblemException($"\"{OwnThemes.Short(name)}\" can't be a name: use letters, digits and _, not starting with a digit, and not system, item, index, option or now.");
        }
    }

    private static int Within(int value, string what, int least, int most) =>
        value >= least && value <= most ? value : throw new FileProblemException($"\"{what}\" is {value}; it goes from {least} to {most}.");

    private static Formula Known(Formula formula, HashSet<string> known, string where)
    {
        foreach (string name in formula.Names)
        {
            if (!known.Contains(name))
            {
                throw new FileProblemException($"{where} uses \"{name}\", which isn't there. It can use: {string.Join(", ", known.Order())}.");
            }
        }

        return formula;
    }

    private WidgetPart Make(WidgetPartFile file, HashSet<string> known, WidgetPart? list, int deep)
    {
        if (deep > 8 || _parts.Count >= MostParts)
        {
            throw new FileProblemException($"A widget has at most {MostParts} parts, 8 deep.");
        }

        if (!Enum.TryParse(file.Type, true, out PartKind kind) || char.IsAsciiDigit(file.Type[0]))
        {
            throw new FileProblemException($"There is no part of type \"{OwnThemes.Short(file.Type)}\". There are: {string.Join(", ", Enum.GetNames<PartKind>()).ToLowerInvariant()}.");
        }

        string where = $"A {file.Type.ToLowerInvariant()}";
        var part = new WidgetPart { Kind = kind, File = file, Index = _parts.Count, In = list };
        _parts.Add(part);
        One(file.Size, "size", ["caption", "small", "body", "lead", "heading", "title", "display"]);
        One(file.Color, "color", ["text", "muted", "accent", "error", "success", "warning"]);
        One(file.Align, "align", ["start", "center", "end"]);
        part.When = Of(file.When);
        if (kind is PartKind.Row or PartKind.Column or PartKind.List)
        {
            if (file.Children is not { Count: > 0 })
            {
                throw new FileProblemException($"{where} needs \"children\".");
            }

            HashSet<string> inside = known;
            if (kind == PartKind.List)
            {
                if (list != null)
                {
                    throw new FileProblemException("A list can't be in another list; join its lines into a text with join().");
                }

                part.Value = Of(file.Each) ?? throw new FileProblemException("A list needs \"each\": a formula for a list, such as \"first(news.items, 5)\". Its children use item and index.");
                inside = [.. known, "item", "index"];
                list = part;
            }

            part.Children = [.. file.Children.Select(child => Make(child, inside, list, deep + 1))];
            return part;
        }

        if (file.Children != null)
        {
            throw new FileProblemException($"{where} has no children; put it in a row or a column with them.");
        }

        bool isControl = kind is PartKind.Number or PartKind.Input or PartKind.Choice or PartKind.Switch or PartKind.Slider;
        if (isControl)
        {
            if (list != null)
            {
                throw new FileProblemException($"{where} can't be in a list; only text, button, progress, row, column and divider can.");
            }

            if (file.Value == null || !Values.ContainsKey(file.Value))
            {
                throw new FileProblemException($"{where} needs \"value\": the name of one of \"values\", which it shows and changes{(Values.Count == 0 ? "" : $" ({string.Join(", ", Values.Keys)})")}.");
            }

            if (string.IsNullOrWhiteSpace(file.Label))
            {
                throw new FileProblemException($"{where} needs a \"label\": what it is for, such as \"Amount\".");
            }

            part.Holds = file.Value;
        }

        switch (kind)
        {
            case PartKind.Text:
                part.Text = Known(Formula.Words(file.Text ?? throw new FileProblemException("A text needs \"text\", with formulas in braces.")), known, where);
                break;
            case PartKind.Number:
                part.Number = new NumberState(value: 0, min: file.Min ?? -1e12, max: file.Max ?? 1e12, step: file.Step ?? 1, decimals: Within(file.Decimals ?? 2, "decimals", 0, 8));
                break;
            case PartKind.Slider:
                if (file.Min is not { } least || file.Max is not { } most || least >= most)
                {
                    throw new FileProblemException("A slider needs \"min\" and \"max\".");
                }

                part.Slider = new SliderState(value: (float)least, min: (float)least, max: (float)most, step: (float)(file.Step ?? 0));
                break;
            case PartKind.Input:
                part.Editor = new TextEditor { MaxLength = 400 };
                break;
            case PartKind.Choice:
                part.Choice = new SelectState();
                if (file.Options is { ValueKind: JsonValueKind.Array } written)
                {
                    object? offers = Formula.From(written);
                    part.Written = [.. ((List<object?>)offers!).Where(static one => one is string or double)];
                }
                else if (file.Options is { ValueKind: JsonValueKind.String } formula)
                {
                    part.Options = Of(formula.GetString());
                }

                if (part.Options == null && part.Written.Length == 0)
                {
                    throw new FileProblemException("A choice needs \"options\": a list such as [\"USD\", \"EUR\"], or a formula for one, such as \"keys(rates.rates)\".");
                }

                part.OptionLabel = file.OptionLabel == null ? null : Known(Formula.Of(file.OptionLabel), [.. known, "option"], "optionLabel");
                break;
            case PartKind.Button:
                part.Text = Known(Formula.Words(OwnThemes.Words(file.Label, "label", 80) ?? throw new FileProblemException("A button needs a \"label\".")), known, where);
                part.Set = [.. (file.Set ?? []).Select(set => Values.ContainsKey(set.Key)
                    ? (set.Key, Of(set.Value)!)
                    : throw new FileProblemException($"A button sets \"{set.Key}\", which isn't one of \"values\"."))];
                part.Open = file.Open == null ? null : Known(Formula.Words(file.Open), known, where);
                if (part.Set.Length == 0 && part.Open == null && file.Refresh != true)
                {
                    throw new FileProblemException("A button needs something to do: \"set\" (values to formulas), \"open\" (an https address) or \"refresh\": true.");
                }

                break;
            case PartKind.Progress:
                part.Value = Of(file.Value) ?? throw new FileProblemException("A progress needs \"value\": a formula from 0 to 1.");
                break;
            case PartKind.Chart:
                part.Value = Of(file.Value) ?? throw new FileProblemException("A chart needs \"value\": a formula for a list of numbers.");
                break;
        }

        if (kind is PartKind.Progress or PartKind.Chart && string.IsNullOrWhiteSpace(file.Label))
        {
            throw new FileProblemException($"{where} needs a \"label\": the question it answers, such as \"Rand per dollar, last 30 days\".");
        }

        return part;

        Formula? Of(string? text) => text == null ? null : Known(Formula.Of(text), known, where);

        static void One(string? value, string what, string[] of)
        {
            if (value != null && !of.Contains(value))
            {
                throw new FileProblemException($"\"{what}\" is \"{OwnThemes.Short(value)}\"; it is one of {string.Join(", ", of)}.");
            }
        }
    }

    // ---- Running ---------------------------------------------------------------------------------------------------

    /// <summary>What a name stands for: a value, a source's answer, or a reading of the computer.</summary>
    public object? Read(string name)
    {
        if (Values.TryGetValue(name, out object? value))
        {
            return value;
        }

        return name == "system" ? Readings?.Invoke() : Array.Find(Sources, source => source.Name == name)?.Answer;
    }

    /// <summary>The names a part can read: in a list, also the line it is drawn for.</summary>
    public NameReader Scope(WidgetPart part, int item) => part.In is not { } list ? Read : name => name switch
    {
        "item" => Work(list.Value) is List<object?> lines && item < lines.Count ? lines[item] : null,
        "index" => (double)item,
        _ => Read(name),
    };

    /// <summary>Everything it shows now, in words.</summary>
    public string Digest()
    {
        Problem = null;
        var said = new System.Text.StringBuilder();
        foreach (WidgetPart part in View)
        {
            Tell(said, part, 0);
        }

        return said.ToString();
    }

    private void Tell(System.Text.StringBuilder said, WidgetPart part, int item)
    {
        NameReader names = Scope(part, item);
        if (said.Length > 20000 || (part.When != null && !Formula.IsTrue(Work(part.When, names))))
        {
            return;
        }

        if (part.Kind == PartKind.List)
        {
            int count = Work(part.Value) is List<object?> lines ? Math.Min(lines.Count, part.Most) : 0;
            for (int i = 0; i < count; i++)
            {
                foreach (WidgetPart child in part.Children)
                {
                    Tell(said, child, i);
                }
            }

            return;
        }

        foreach (WidgetPart child in part.Children)
        {
            Tell(said, child, item);
        }

        if (part.Text != null || part.Value != null || part.Holds != null)
        {
            string shows = Formula.Show(part.Text != null ? Work(part.Text, names) : part.Holds != null ? Values[part.Holds] : Work(part.Value, names));
            said.Append(part.File.Type).Append(": ").Append(part.Kind is PartKind.Text or PartKind.Button ? "" : part.File.Label + " = ").Append(shows).Append('\n');
        }
    }

    /// <summary>Takes over what was filled in, where that still fits.</summary>
    public void Keep(Widget last)
    {
        foreach ((string name, object? value) in last.Values)
        {
            if (value != null && _first.TryGetValue(name, out object? first) && (first == null || first.GetType() == value.GetType()) && !Equals(value, last._first.GetValueOrDefault(name)))
            {
                Values[name] = value;
            }
        }
    }

    /// <summary>Works something out for a part; what goes wrong is kept, and shown in place of nothing.</summary>
    public object? Work(Formula? formula, NameReader? names = null)
    {
        try
        {
            return formula?.Run(names ?? Read);
        }
        catch (Exception error) when (error is FileProblemException or InvalidOperationException or ArgumentException or OverflowException)
        {
            Problem = error.Message;
            return null;
        }
    }

    /// <summary>Sets a value; numbers stay numbers. Says whether it is another one.</summary>
    public bool Change(string name, object? to)
    {
        object? last = Values[name];
        if (last is null ? to is null : last.Equals(to))
        {
            return false;
        }

        Values[name] = to is string or double or bool ? to : null;
        return true;
    }

    private void ReadValues()
    {
        try
        {
            string path = ValuesOf(Id);
            if (!System.IO.File.Exists(path)
                || JsonSerializer.Deserialize(System.IO.File.ReadAllText(path), WidgetJson.Default.DictionaryStringJsonElement) is not { } kept)
            {
                return;
            }

            foreach ((string name, JsonElement json) in kept)
            {
                // One that has become another kind of thing starts again from what the file says.
                if (_first.TryGetValue(name, out object? first) && Formula.From(json) is { } value && (first == null || first.GetType() == value.GetType()))
                {
                    Values[name] = value;
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Write("Widget values", error);
        }
    }

    public string ValuesText()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach ((string name, object? value) in Values)
            {
                switch (value)
                {
                    case string words:
                        writer.WriteString(name, words);
                        break;
                    case double number:
                        writer.WriteNumber(name, number);
                        break;
                    case bool yes:
                        writer.WriteBoolean(name, yes);
                        break;
                }
            }

            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    public static void SaveValues(string id, string text) => OwnThemes.WriteWhole(ValuesOf(id), text);
}
