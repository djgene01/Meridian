using CushtyUI.Imaging;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>One field that both runs a command and searches the ones run before. Enter runs what is in the field, never
/// a row that only matches it.</summary>
public sealed partial class RunApp(Shell shell) : PanelApp(shell, PanelKind.Run)
{
    private const int FieldId = 1, ListId = 2;
    private const float RowHigh = 52, HeadHigh = 31;
    private readonly TextEditor _field = new();
    // Kept while the panel is open, the last on top.
    private readonly Stack<RunEntry> _removed = new();
    private readonly List<RunEntry> _shown = [];
    private int[] _heads = [];
    private int _pinned, _seen = -1, _menuFor, _scrollTo = -1;
    // What was typed. The field also holds the command chosen with the arrows, which must not narrow the list.
    private string _filter = "";
    private RunEntry? _chosen;
    private string? _problem;
    private bool _starting, _menuAtButton;

    public override PanelSide Side => PanelSide.Start;

    public override float Width => 640;

    public override float Height => 600;

    // Two lines of words, at the size Windows asks text to be.
    private float Grown => Math.Max(1, Shell.TextScale);

    protected override void Started(UiContext ui)
    {
        base.Started(ui);
        // Up and Down are for the list below, not for the caret.
        _field.Suggesting = true;
        // A file that was in use when the shell started may be free by now.
        if (!Shell.Runs.IsLoaded)
        {
            ThreadPool.QueueUserWorkItem(_ => Shell.Runs.Load());
        }

        Focus(FieldId);
    }

    // ---- What is shown ---------------------------------------------------------------------------------------------

    private void Fill()
    {
        _seen = Shell.Runs.Version;
        RunEntry[] all = Shell.Runs.All();
        string[] words = _filter.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        _shown.Clear();
        _shown.AddRange(all.Where(e => e.Pin > 0 && RunHistory.Matches(e.Command, words)).OrderBy(e => e.Pin));
        _pinned = _shown.Count;
        foreach (RunEntry entry in all)
        {
            if (entry.Pin == 0 && RunHistory.Matches(entry.Command, words))
            {
                _shown.Add(entry);
            }
        }

        _heads = _pinned == 0 ? _shown.Count == 0 ? [] : [0]
            : _pinned == _shown.Count ? [0]
            : [0, _pinned];
        if (_chosen != null && !_shown.Contains(_chosen))
        {
            _chosen = null;
        }
    }

    protected override void Body()
    {
        Theme theme = Colors;
        Skin skin = Skin;
        if (_seen != Shell.Runs.Version)
        {
            Fill();
        }

        using (Column().FillWidth().Grow().MinHeight(0))
        {
            using (Column().FillWidth().KeepSize().PadX(16).PadY(12).Gap(8).BorderBottom(1, theme.Border)
                .OnKey(Keys.Down, StepCommand(1)).OnKey(Keys.Up, StepCommand(-1))
                .OnKey(Keys.PageDown, StepCommand(8)).OnKey(Keys.PageUp, StepCommand(-8))
                .OnKey(Keys.Enter, EnterCommand(false)).OnKey(Keys.Enter, KeyModifiers.Ctrl, EnterCommand(true))
                .OnKey(Keys.P, KeyModifiers.Ctrl, PinChosenCommand)
                // Bound here too: a field keeps Escape to itself unless what it is in asks for it.
                .OnKey(Keys.Escape, LeaveNowCommand))
            {
                using (Row().FillWidth().Height(38).PadX(10).Gap(10).ItemsCenter().Fill(theme.Field).Border(1, theme.FieldBorder)
                    .Radius(skin.Control).Edge(skin, Relief.Sunken)
                    .OnKey(Keys.Up, KeyModifiers.Alt, MoveChosenCommand(-1)).OnKey(Keys.Down, KeyModifiers.Alt, MoveChosenCommand(1)))
                {
                    Icon(Marks.Run).Size(18).TextColor(theme.MutedText).Decorative();
                    TextField(_field, "Type a command, or words to find one", id: FieldId, label: "Command")
                        .Grow().Font(FontId.Monospace).Fill(ColorF.Transparent).Border(0, ColorF.Transparent).Pad(0).OnChange(TypedCommand)
                        // On the field itself: one that only has them from around it uses them for its caret.
                        .OnKey(Keys.Down, StepCommand(1)).OnKey(Keys.Up, StepCommand(-1));
                }

                if (_problem != null)
                {
                    Text(_problem).Small().Wrap().Role(Role.Alert);
                }

                using (Row().FillWidth().Gap(8).WrapItems())
                {
                    Button("Run", EnterCommand(false), ButtonKind.Primary).Pushed(Colors);
                    Push("Run as administrator", EnterCommand(true));
                    Push("Browse", BrowseCommand);
                }
            }

            List(theme);
            Foot(theme);
        }
    }

    private void List(Theme theme)
    {
        if (_shown.Count == 0)
        {
            using (Column().FillWidth().Grow().MinHeight(0).Pad(20))
            {
                Text(!Shell.Runs.IsLoaded ? "Reading the saved commands."
                    : _filter.Trim().Length == 0 ? "Commands you run here are kept, so you can find them again."
                    : "No saved command matches. Enter runs what is typed.").Small().Muted().Wrap();
            }

            return;
        }

        float high = MathF.Round(RowHigh * Grown), head = MathF.Round(HeadHigh * Grown);
        using (Container list = Column(id: ListId, role: Role.List, label: "Saved commands")
            .FillWidth().Grow().MinHeight(0).Pad(8).Bars(Colors).Virtualize(_shown.Count, high)
            .VirtualHeaders(_heads, _heads.Length, head))
        {
            foreach (int row in list.RowsOnScreen)
            {
                EntryRow(theme, row, high, head);
            }
        }

        if (_scrollTo >= 0)
        {
            ScrollToRow(ListId, _scrollTo);
            _scrollTo = -1;
        }
    }

    private void EntryRow(Theme theme, int row, float high, float head)
    {
        RunEntry entry = _shown[row];
        bool lit = entry == _chosen;
        Inks inks = Skin.RowInksOr(theme, lit);
        string command = entry.Command;
        using (Column(id: entry.Id).FillWidth())
        {
            if (Array.BinarySearch(_heads, row) >= 0)
            {
                Text(row < _pinned ? "Pinned" : "All commands").Small().Muted().Height(head).PadX(12).PadTop(8).HeadingLevel(2);
            }

            using (Row(label: command).FillWidth().Height(high).PadX(12).Gap(8).ItemsCenter().ListRow(theme, lit)
                .OnClick(RunRowCommand(entry.Id)).OnContextMenu(MenuCommand(entry.Id)).KeepsFocus().Role(Role.Option, lit)
                .Tooltip(command))
            {
                using (Column().Grow().MinWidth(0).Gap(2))
                {
                    Text(command).Font(FontId.Monospace).TextColor(inks.Text).Ellipsis(EllipsisAt.Middle);
                    About(entry, inks);
                }

                RowButton(1, Marks.Pin, entry.Pin > 0 ? "Unpin" : "Pin", command, PinRowCommand(entry.Id), entry.Pin > 0, inks);
                Element more = RowButton(2, Marks.More, "More", command, MoreCommand(entry.Id), false, inks);
                if (_menuFor == entry.Id && _menuAtButton)
                {
                    using (Within(more))
                    using (Menu(PopupPlacement.BelowEnd).OnDismiss(DropMenuCommand))
                    {
                        Items(entry, row);
                    }
                }
            }

            if (_menuFor == entry.Id && !_menuAtButton)
            {
                using (ContextMenu().OnDismiss(DropMenuCommand))
                {
                    Items(entry, row);
                }
            }
        }
    }

    private void About(RunEntry entry, Inks inks)
    {
        using (Row().FillWidth().Gap(12).MinWidth(0))
        {
            Text(When(entry.Last)).Caption().TextColor(inks.Muted).Ellipsis().MinWidth(0);
            if (entry.Times > 1)
            {
                Text($"{entry.Times} times").Caption().TextColor(inks.Muted).KeepSize();
            }

            if (entry.Failed)
            {
                Text("Didn't run").Caption().Bold().TextColor(inks.Text).KeepSize();
            }
        }
    }

    private static string When(DateTime at)
    {
        DateTime now = DateTime.Now;
        TimeSpan ago = now - at;
        return ago < TimeSpan.FromMinutes(1) && ago > TimeSpan.FromMinutes(-1) ? "Just now"
            : at.Date == now.Date ? $"Today, {at:t}"
            : at.Date == now.Date.AddDays(-1) ? $"Yesterday, {at:t}"
            : $"{at:d MMM yyyy}";
    }

    private Element RowButton(int id, VectorPath mark, string name, string command, Command click, bool on, Inks inks)
    {
        Theme theme = Colors;
        Container button;
        // A pinned one's mark sits in a filled box, so it doesn't rest on colour.
        using (button = Column(id: id).Size(30).KeepSize().Center().Key(theme, on).OnClick(click).KeepsFocus()
            .Role(Role.Button).Label($"{name} {command}").RingsFocus())
        {
            Icon(mark).Size(16).TextColor(on ? Skin.HeldInksOr(theme, true).Text : inks.Text).Decorative();
        }

        return button;
    }

    private void Items(RunEntry entry, int row)
    {
        MenuItem("Run", RunRowCommand(entry.Id)).MinHeight(24);
        MenuItem("Run as administrator", ElevateRowCommand(entry.Id)).MinHeight(24);
        MenuItem("Copy", CopyCommand(entry.Id)).MinHeight(24);
        MenuItem(entry.Pin > 0 ? "Unpin" : "Pin", PinRowCommand(entry.Id), new KeyChord(Keys.P, KeyModifiers.Ctrl)).MinHeight(24);
        if (entry.Pin > 0 && row > 0)
        {
            MenuItem("Move up", MoveRowCommand(entry.Id, -1), new KeyChord(Keys.Up, KeyModifiers.Alt)).MinHeight(24);
        }

        if (entry.Pin > 0 && row < _pinned - 1)
        {
            MenuItem("Move down", MoveRowCommand(entry.Id, 1), new KeyChord(Keys.Down, KeyModifiers.Alt)).MinHeight(24);
        }

        MenuItem("Remove", RemoveCommand(entry.Id)).MinHeight(24);
    }

    private void Foot(Theme theme)
    {
        using (Column().FillWidth().KeepSize().PadX(16).PadY(8).Gap(6).BorderTop(1, theme.Border))
        {
            if (_removed.Count > 0)
            {
                using (Row().FillWidth().Gap(12).ItemsCenter())
                {
                    Text("Removed.").Small().Grow().MinWidth(0);
                    Push("Undo", UndoCommand);
                }
            }

            Text("Enter runs what is typed. Ctrl+Enter runs as administrator, Ctrl+P pins.").Caption().Muted().Wrap();
            Text("Commands are kept on this computer in plain text.").Caption().Muted().Wrap();
        }
    }

    // ---- What is done ----------------------------------------------------------------------------------------------

    [Command]
    private void Typed()
    {
        _filter = _field.Value;
        _chosen = null;
        _problem = null;
        _menuFor = 0;
        Fill();
        if (_shown.Count > 0)
        {
            _scrollTo = 0;
        }
    }

    [Command]
    private void Step(int by)
    {
        if (_shown.Count == 0)
        {
            return;
        }

        int at = _chosen == null ? -1 : _shown.IndexOf(_chosen);
        int to = Math.Min(at + by, _shown.Count - 1);
        if (to < 0)
        {
            // Above the first row is what was typed.
            _chosen = null;
            _field.SetText(_filter);
            return;
        }

        _chosen = _shown[to];
        _field.SetText(_chosen.Command);
        _problem = null;
        _scrollTo = to;
    }

    [Command]
    private void Enter(bool elevated) => Start(_field.Value, elevated);

    private void Start(string text, bool elevated)
    {
        string command = text.Trim();
        if (_starting || command.Length == 0)
        {
            return;
        }

        _starting = true;
        _problem = null;
        // The elevation prompt takes the keyboard, which must not close this before the answer is known.
        IsAsking = true;
        Shell.StartRun(command, elevated, outcome =>
        {
            _starting = false;
            IsAsking = false;
            if (!Window.IsOpen)
            {
                return;
            }

            if (outcome.Started)
            {
                Shell.ClosePanel();
                return;
            }

            _problem = outcome.Problem;
            if (!Context.IsHeadless)
            {
                WindowList.ForceForeground(Window.Native.Window);
            }

            Focus(FieldId);
            Invalidate();
        });
    }

    private RunEntry? Of(int id) => _shown.Find(e => e.Id == id);

    [Command]
    private void RunRow(int id) => RunEntryOf(id, false);

    [Command]
    private void ElevateRow(int id) => RunEntryOf(id, true);

    private void RunEntryOf(int id, bool elevated)
    {
        _menuFor = 0;
        if (Of(id) is { } entry)
        {
            _chosen = entry;
            _field.SetText(entry.Command);
            Start(entry.Command, elevated);
        }
    }

    [Command]
    private void Copy(int id)
    {
        if (Of(id) is { } entry)
        {
            _problem = SetClipboard(entry.Command) ? null : "The clipboard is in use. Try again.";
        }

        Done();
    }

    [Command]
    private void PinChosen()
    {
        // With nothing chosen, a saved command typed out in full is the one meant.
        if ((_chosen ?? Shell.Runs.Find(_field.Value)) is { } entry)
        {
            Shell.Runs.SetPinned(entry.Command, entry.Pin == 0);
            Follow();
        }
    }

    [Command]
    private void PinRow(int id)
    {
        if (Of(id) is { } entry)
        {
            Shell.Runs.SetPinned(entry.Command, entry.Pin == 0);
        }

        Done();
    }

    [Command]
    private void MoveChosen(int by)
    {
        if (_chosen is { Pin: > 0 } entry)
        {
            Shell.Runs.MovePin(entry.Command, by);
            Follow();
        }
    }

    [Command]
    private void MoveRow(int id, int by)
    {
        if (Of(id) is { } entry)
        {
            Shell.Runs.MovePin(entry.Command, by);
        }

        Done();
    }

    // The chosen row has moved: stay with it.
    private void Follow()
    {
        Fill();
        if (_chosen != null)
        {
            _scrollTo = _shown.IndexOf(_chosen);
        }
    }

    [Command]
    private void Remove(int id)
    {
        if (Of(id) is { } entry && Shell.Runs.Remove(entry.Command) is { } gone)
        {
            _removed.Push(gone);
        }

        Done();
    }

    [Command]
    private void Undo()
    {
        if (_removed.TryPop(out RunEntry? entry))
        {
            Shell.Runs.Restore(entry);
        }

        Focus(FieldId);
    }

    private void Done()
    {
        _menuFor = 0;
        Focus(FieldId);
    }

    [Command]
    private void Menu(int id) => (_menuFor, _menuAtButton) = (id, false);

    [Command]
    private void More(int id) => (_menuFor, _menuAtButton) = _menuFor == id ? (0, false) : (id, true);

    [Command]
    private void DropMenu() => _menuFor = 0;

    [Command]
    private async void Browse()
    {
        IsAsking = true;
        FileDialogResult answer = await ShowFileDialog(new FileDialog
        {
            Kind = FileDialogKind.Open, Title = "Browse", Location = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        });
        IsAsking = false;
        if (answer.Path is { } path)
        {
            _field.SetText($"\"{path}\"");
            _chosen = null;
            _problem = null;
        }

        Focus(FieldId);
    }
}
