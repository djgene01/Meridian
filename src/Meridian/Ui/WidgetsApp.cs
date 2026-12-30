using CushtyUI.Motion;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>Draws widgets in the theme's own way, and does what their controls ask.</summary>
public abstract partial class WidgetsApp : SkinnedApp
{
    /// <summary>A value of a widget is another one now.</summary>
    protected abstract void Changed(Widget widget);

    protected abstract void AskAgain(Widget widget);

    /// <summary>A widget's card, for the caller to say where it stands and how it moves.</summary>
    protected Container Card(long id, Widget widget, float wide, float high)
    {
        Skin skin = Skin;
        Container card = Column(id: id, label: widget.Name).Size(wide, high).Clip().Fill(Colors.Surface).Radius(skin.Card).Pad(EdgeWide(skin)).Role(Role.Group);
        return skin.IsChiselled ? card.Edge(skin, Relief.Raised) : card.Border(skin.Frame, skin.FrameColor ?? Colors.Border);
    }

    protected void Inside(Widget widget, float wide)
    {
        Theme theme = Colors;
        bool named = widget.File.ShowName != false;
        if (named)
        {
            Title(widget.Name, wide);
        }

        bool stripped = named && Skin.Caption == null;
        using (Column(id: 1).FillWidth().Grow().MinHeight(0).ScrollY().Scrollbars().Pad(new Edges(14, stripped ? 8 : 12, 14, 12)).Gap(10))
        {
            foreach (WidgetPart part in widget.View)
            {
                Draw(theme, widget, part, 0, false);
            }

            if (widget.Problem is { } wrong)
            {
                Text(wrong).Caption().TextColor(theme.Error).Wrap();
            }
        }

        if (widget.Sources.Length > 0)
        {
            From(theme, widget);
        }
    }

    // The theme's own title strip where it has one, which is also what says a widget can be held there.
    private void Title(string name, float wide)
    {
        Skin skin = Skin;
        if (skin.Caption is not { } fill)
        {
            using (Row(id: 2).FillWidth().PadX(14).PadTop(10).PadBottom(2).KeepSize())
            {
                Text(name).Small().TextColor(Colors.MutedText).Ellipsis().Decorative();
            }

            return;
        }

        Container strip = Row(id: 2).FillWidth().Height(CaptionHigh).KeepSize().ItemsCenter().Decorative();
        using (skin.CaptionIsCentred ? strip.JustifyCenter().BorderBottom(1, Colors.Border) : strip.PadX(8).Gradient(fill))
        {
            if (skin.CaptionIsCentred)
            {
                Box().Absolute(4, 5).Size(wide - (EdgeWide(skin) * 2) - 8, 14).Gradient(fill).HitTest(false);
                using (Row().Height(CaptionHigh - 2).PadX(10).ItemsCenter().Fill(Colors.Surface))
                {
                    Text(name).Small().TextColor(skin.CaptionText).Ellipsis();
                }
            }
            else
            {
                Text(name).Small().Bold().TextColor(skin.CaptionText).Ellipsis();
            }
        }
    }

    /// <summary>Where the numbers are from and when they came, or why there are none.</summary>
    private void From(Theme theme, Widget widget)
    {
        WidgetSource[] sources = widget.Sources;
        WidgetSource? wrong = Array.Find(sources, static source => source.Problem != null);
        using (Row(id: 3).FillWidth().KeepSize().PadX(14).PadBottom(10).Gap(8).ItemsCenter())
        {
            if (wrong != null)
            {
                using (Column().Grow().MinWidth(0))
                {
                    Text(wrong.Problem!).Caption().TextColor(theme.Error).Wrap();
                    if (wrong.At is { } last)
                    {
                        Text($"Shown is what came at {last.ToLocalTime():t}").Caption().TextColor(theme.MutedText).Wrap();
                    }
                }

                Push("Try again", AgainCommand(widget));
                return;
            }

            string hosts = string.Join(", ", sources.Select(static source => source.Host).Distinct());
            bool isWaiting = Array.Exists(sources, static source => source.IsBusy && source.Answer == null);
            DateTime? at = sources.Max(static source => source.At);
            if (!isWaiting && at is { } came)
            {
                Text($"From {hosts}, {came.ToLocalTime():t}").Caption().TextColor(theme.MutedText).Ellipsis().MinWidth(0);
            }
            else
            {
                Text($"{(isWaiting ? "Asking" : "From")} {hosts}").Caption().TextColor(theme.MutedText).Ellipsis().MinWidth(0);
            }
        }
    }

    // ---- Parts -----------------------------------------------------------------------------------------------------

    private void Draw(Theme theme, Widget widget, WidgetPart part, int item, bool inRow)
    {
        NameReader names = widget.Scope(part, item);
        WidgetPartFile file = part.File;
        if (part.When != null && !Formula.IsTrue(widget.Work(part.When, names)))
        {
            return;
        }

        PartOf at = part.At(widget, item);
        int id = part.Index + 10;
        float gap = Math.Clamp(file.Gap ?? 8, 0, 40);
        switch (part.Kind)
        {
            case PartKind.Text:
                Words(theme, widget, part, names, inRow);
                break;
            case PartKind.Row:
                bool hasFields = Array.Exists(part.Children, static child => child.Holds != null);
                Container row = Row(id: id).FillWidth().Gap(gap);
                using (Shared(hasFields ? row.ItemsEnd() : row.ItemsCenter(), file, inRow))
                {
                    foreach (WidgetPart child in part.Children)
                    {
                        Draw(theme, widget, child, item, true);
                    }
                }

                break;
            case PartKind.Column:
                using (Shared(Column(id: id).Gap(gap), file, inRow))
                {
                    foreach (WidgetPart child in part.Children)
                    {
                        Draw(theme, widget, child, item, false);
                    }
                }

                break;
            case PartKind.List:
                Lines(theme, widget, part, gap, inRow);
                break;
            case PartKind.Divider:
                Box(id: id).FillWidth().Height(1).Fill(theme.Border).Decorative();
                break;
            case PartKind.Space:
                Box(id: id).Size(inRow ? gap : 1, inRow ? 1 : gap).Decorative();
                break;
            case PartKind.Button:
                string label = Formula.Show(widget.Work(part.Text, names));
                bool isMain = file.Primary == true && !Skin.IsChiselled;
                Element button = isMain ? Button(label, PushedCommand(at), ButtonKind.Primary) : Push(label, PushedCommand(at));
                if (file.Share is { } share)
                {
                    button.Share((float)share).MinWidth(0);
                }

                break;
            default:
                using (Shared(Column(id: id).Gap(4), file, inRow))
                {
                    Control(theme, widget, part, names, at);
                }

                break;
        }
    }

    private static Container Shared(Container box, WidgetPartFile file, bool inRow) =>
        inRow ? box.Share((float)Math.Clamp(file.Share ?? 1, 0.05, 20)).MinWidth(0) : box.FillWidth();

    private void Words(Theme theme, Widget widget, WidgetPart part, NameReader names, bool inRow)
    {
        WidgetPartFile file = part.File;
        var said = Text(Formula.Show(widget.Work(part.Text, names)));
        said = file.Size switch
        {
            "caption" => said.Caption(),
            "small" => said.Small(),
            "lead" => said.Lead(),
            "heading" => said.Heading(),
            "title" => said.Title(),
            "display" => said.Display(),
            _ => said,
        };
        if (file.Bold is { } bold)
        {
            said.Bold(bold);
        }

        if (file.Color is { } color)
        {
            said.TextColor(color switch
            {
                "muted" => theme.MutedText,
                "accent" => theme.Accent.ReadableOn(theme.Surface, 4.5f),
                "error" => theme.Error,
                "success" => theme.Success,
                "warning" => theme.Warning,
                _ => theme.Text,
            });
        }

        said.TextAlign(file.Align switch { "center" => TextAlign.Center, "end" => TextAlign.End, _ => TextAlign.Start }).Wrap().MinWidth(0);
        if (!inRow)
        {
            said.FillWidth();
        }
        else if (file.Share is { } share)
        {
            said.Share((float)share);
        }
    }

    private void Lines(Theme theme, Widget widget, WidgetPart part, float gap, bool inRow)
    {
        if (widget.Work(part.Value) is not List<object?> lines)
        {
            return;
        }

        using (Shared(Column(id: part.Index + 10, label: part.File.Label).Gap(gap), part.File, inRow))
        {
            if (lines.Count == 0)
            {
                Text("Nothing in this list now").Small().TextColor(theme.MutedText);
            }

            int count = Math.Min(lines.Count, part.Most);
            for (int i = 0; i < count; i++)
            {
                using (Column(id: i + 1).FillWidth().Gap(4))
                {
                    foreach (WidgetPart child in part.Children)
                    {
                        Draw(theme, widget, child, i, false);
                    }
                }
            }
        }
    }

    private void Control(Theme theme, Widget widget, WidgetPart part, NameReader names, PartOf at)
    {
        WidgetPartFile file = part.File;
        string label = file.Label!;
        object? value = part.Holds != null ? widget.Values[part.Holds] : null;
        if (part.Kind == PartKind.Switch)
        {
            Tick(theme, label, Formula.IsTrue(value), FlippedCommand(at));
            return;
        }

        string? beside = part.Kind == PartKind.Slider ? Formula.Show(value) : null;
        if (part.Kind != PartKind.Chart)
        {
            using (Row(id: 1).FillWidth().Gap(8).Decorative())
            {
                Text(label).Caption().TextColor(theme.MutedText).Ellipsis().Grow().MinWidth(0);
                if (beside != null)
                {
                    Text(beside).Caption();
                }
            }
        }

        switch (part.Kind)
        {
            case PartKind.Number:
                NumberState number = part.Number!;
                if (Formula.Number(value) is { } figure && Math.Abs(number.Value - figure) > 1e-9)
                {
                    number.Set(figure);
                }

                NumberField(number, NumberedCommand(at), id: 2, label: label).FillWidth().MinWidth(0);
                break;
            case PartKind.Input:
                string typed = value == null ? "" : Formula.Show(value);
                if (part.Editor!.Value != typed)
                {
                    part.Editor.SetText(typed);
                }

                TextField(part.Editor, file.Placeholder, id: 2, label: label).FillWidth().MinWidth(0).OnChange(TypedCommand(at));
                break;
            case PartKind.Choice:
                Offer(widget, part, value);
                Select(part.Choice!, part.Shown, ChosenCommand(at), id: 2, label: label).FillWidth().MinWidth(0);
                break;
            case PartKind.Slider:
                if (Formula.Number(value) is { } knob && Math.Abs(part.Slider!.Value - knob) > 1e-4)
                {
                    part.Slider.Set((float)knob);
                }

                Slider(part.Slider!, SlidCommand(at), id: 2, label: label).FillWidth();
                break;
            case PartKind.Progress:
                float full = (float)Math.Clamp(Formula.Number(widget.Work(part.Value, names)) ?? 0, 0, 1);
                Progress(full, theme.Accent).FillWidth().Label(label);
                break;
            case PartKind.Chart:
                Line(theme, widget, part, names, label);
                break;
        }
    }

    // A sliding switch belongs to this century: before it, a box was ticked.
    private void Tick(Theme theme, string label, bool on, Command flip)
    {
        if (!Skin.IsPeriod)
        {
            using (Row(id: 1).FillWidth().Gap(8).ItemsCenter())
            {
                Text(label).Small().Grow().MinWidth(0).Wrap().Decorative();
                Switch(on, flip).Label(label);
            }

            return;
        }

        using (Row(id: 1, label: label).FillWidth().Gap(8).MinHeight(24).ItemsCenter().OnClick(flip).Role(Role.Checkbox, on).RingsFocus())
        {
            Container square = Column().Size(16, 16).Center().Fill(theme.Field).Decorative();
            using (Skin.IsChiselled ? square.Edge(Skin, Relief.Sunken) : square.Border(1, theme.Text))
            {
                if (on)
                {
                    Icon(Marks.Check).Size(14).TextColor(theme.Text);
                }
            }

            Text(label).Small().MinWidth(0).Wrap().Decorative();
        }
    }

    private static void Offer(Widget widget, WidgetPart part, object? value)
    {
        List<object?> offered = part.Options != null
            ? [.. (widget.Work(part.Options) as List<object?> ?? []).Where(static one => one is string or double).Take(500)]
            : [.. part.Written];
        // What is chosen is always in the list, also before its data has come.
        int at = offered.FindIndex(one => Equals(one, value));
        if (at < 0)
        {
            offered.Insert(0, value);
            at = 0;
        }

        string shownFor = string.Join('\n', offered.Select(one => Label(widget, part, one)));
        if (shownFor != part.ShownFor)
        {
            part.ShownFor = shownFor;
            part.Offered = [.. offered];
            part.Shown = [.. offered.Select(one => new SelectOption(Label(widget, part, one)))];
        }

        part.Choice!.Selected = at;
    }

    private static string Label(Widget widget, WidgetPart part, object? option) =>
        option == null ? "Choose" : part.OptionLabel == null ? Formula.Show(option)
        : Formula.Show(widget.Work(part.OptionLabel, name => name == "option" ? option : widget.Read(name)) ?? option);

    private void Line(Theme theme, Widget widget, WidgetPart part, NameReader names, string label)
    {
        float[] points = [.. (widget.Work(part.Value, names) as List<object?> ?? []).Select(Formula.Number).OfType<double>().Select(static x => (float)x).TakeLast(400)];
        if (points.Length < 2)
        {
            Text(label).Caption().TextColor(theme.MutedText).Wrap();
            Text("There are no figures to draw yet").Small().TextColor(theme.MutedText);
            return;
        }

        float least = points.Min(), most = points.Max();
        if (part.Series == null || part.Series.Capacity != points.Length || !part.Series.Values.SequenceEqual(points))
        {
            part.Series = new PlotSeries(points.Length);
            float room = most > least ? (most - least) * 0.08f : Math.Max(1, Math.Abs(most) * 0.05f);
            part.Series.SetRange(least - room, most + room);
            part.Series.Set(points);
        }

        Text(label).Caption().TextColor(theme.MutedText).Wrap();
        int places = most - least >= 100 ? 0 : most - least >= 1 ? 2 : 4;
        string low = least.ToString("N" + places, System.Globalization.CultureInfo.CurrentCulture), high = most.ToString("N" + places, System.Globalization.CultureInfo.CurrentCulture);
        using (Row(id: 2).FillWidth().Gap(8))
        {
            Plot(part.Series, 1.5f, fade: false).Grow().MinWidth(0).Height(Math.Clamp(part.File.Height ?? 64, 24, 400)).TextColor(theme.Accent)
                .Label($"{label}: from {low} to {high}");
            using (Column().FillHeight().Justify(Justify.SpaceBetween).Decorative())
            {
                Text(high).Caption().TextColor(theme.MutedText);
                Text(low).Caption().TextColor(theme.MutedText);
            }
        }
    }

    // ---- What the controls do --------------------------------------------------------------------------------------

    private void Change(PartOf at, object? to)
    {
        if (at.Widget.Change(at.Part.Holds!, to))
        {
            Changed(at.Widget);
        }
    }

    [Command]
    private void Numbered(PartOf at) => Change(at, at.Part.Number!.Value);

    [Command]
    private void Typed(PartOf at) => Change(at, at.Part.Editor!.Value);

    [Command]
    private void Slid(PartOf at) => Change(at, Math.Round((double)at.Part.Slider!.Value, 4));

    [Command]
    private void Flipped(PartOf at) => Change(at, !Formula.IsTrue(at.Widget.Values[at.Part.Holds!]));

    [Command]
    private void Chosen(PartOf at)
    {
        if (at.Part.Choice!.Selected is var one && one >= 0 && one < at.Part.Offered.Length)
        {
            Change(at, at.Part.Offered[one]);
        }
    }

    [Command]
    private void Pushed(PartOf at)
    {
        Widget widget = at.Widget;
        NameReader names = widget.Scope(at.Part, at.Item);
        // All from what was there before, so two values can change places.
        (string Name, object? To)[] sets = [.. at.Part.Set.Select(set => (set.Name, widget.Work(set.To, names)))];
        bool changed = false;
        foreach ((string name, object? to) in sets)
        {
            changed |= widget.Change(name, to);
        }

        if (changed)
        {
            Changed(widget);
        }

        if (at.Part.File.Refresh == true)
        {
            AskAgain(widget);
        }

        if (widget.Work(at.Part.Open, names) is string address && Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps)
        {
            OpenUrl(uri.AbsoluteUri);
        }
    }

    [Command]
    private void Again(Widget widget) => AskAgain(widget);
}
