using CushtyUI.Imaging;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>What is playing, and the songs of the music folder to play.</summary>
public sealed partial class MusicApp(Shell shell) : PanelApp(shell, PanelKind.Music)
{
    private const int FieldId = 1, ListId = 2, FolderId = 3;

    // Two lines, at whatever size Windows asks text to be.
    private float RowHigh => MathF.Round(44 * Math.Max(1, Context.TextScale));

    private readonly TextEditor _query = new();
    private readonly SliderState _volume = new(0, 1, 1, 0.02f);
    private readonly SelectState _folder = new();
    private SliderState _place = new(0, 1, 0, 5);
    private float _placeLength = 1;

    private Song[] _shown = [];
    private SelectOption[] _folders = [];
    private string[] _folderNames = [];
    private int _seen = -1, _active;

    /// <summary>The point of the bar it opens over.</summary>
    public float Centre { get; init; }

    public override PanelSide Side => PanelSide.Centre;

    public override float Width => MathF.Round(460 * Math.Max(1, Shell.TextScale));

    public override float Height => 640;

    protected override void Started(UiContext ui)
    {
        base.Started(ui);
        _volume.Set(Shell.Settings.MusicVolume);
        Focus(FieldId);
    }

    public override void OnClosed(UiContext ui)
    {
        // The volume, which is not written at each step.
        Shell.Save();
        base.OnClosed(ui);
    }

    // ---- What is listed --------------------------------------------------------------------------------------------

    private void Take()
    {
        Library library = Shell.Library;
        if (_seen == library.Version)
        {
            return;
        }

        _seen = library.Version;
        string chosen = _folder.Selected > 0 && _folder.Selected <= _folderNames.Length ? _folderNames[_folder.Selected - 1] : "";
        _folderNames = [.. library.Songs.Select(static song => song.Folder).Where(static name => name.Length > 0).Distinct()];
        _folders = [new SelectOption("All folders"), .. _folderNames.Select(static name => new SelectOption(name))];
        _folder.Selected = Array.IndexOf(_folderNames, chosen) + 1;
        Filter();
    }

    private void Filter()
    {
        string query = _query.Value.Trim();
        string? folder = _folder.Selected > 0 && _folder.Selected <= _folderNames.Length ? _folderNames[_folder.Selected - 1] : null;
        _shown = query.Length == 0 && folder == null
            ? Shell.Library.Songs
            : [.. Shell.Library.Songs.Where(song =>
                (folder == null || song.Folder == folder)
                && (query.Length == 0
                    || song.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    || song.Artist.Contains(query, StringComparison.CurrentCultureIgnoreCase)))];
        _active = Math.Clamp(_active, 0, Math.Max(0, _shown.Length - 1));
    }

    [Command]
    private void Narrow()
    {
        _active = 0;
        Filter();
        if (_shown.Length > 0)
        {
            ScrollToRow(ListId, 0);
        }
    }

    // ---- What is shown ---------------------------------------------------------------------------------------------

    protected override void Body()
    {
        Theme theme = Colors;
        Take();
        using (Column().FillWidth().Grow().MinHeight(0)
            .OnKey(Keys.Escape, LeaveNowCommand))
        {
            NowPlaying(theme);
            Divider();
            Find(theme);
            List(theme);
        }
    }

    private void NowPlaying(Theme theme)
    {
        using (Column(label: "Now playing").FillWidth().KeepSize().PadX(16).PadY(12).Gap(8))
        {
            MediaState? playing = Shell.Playing;
            bool own = Shell.IsOwnMusic;
            if (playing == null)
            {
                Text(Shell.Library.Songs.Length > 0 ? "Nothing is playing. Choose a song below." : "Nothing is playing.").Small().Muted().Wrap();
            }
            else
            {
                using (Row().FillWidth().Gap(12).ItemsCenter())
                {
                    if (playing.Cover is { } cover)
                    {
                        Image(cover).Size(48).Fit(ImageFit.Cover).Radius(Skin.Control).Decorative();
                    }

                    using (Column().Grow().MinWidth(0).Gap(2))
                    {
                        Text(playing.Title).Ellipsis();
                        if (playing.Artist.Length > 0)
                        {
                            Text(playing.Artist).Small().Muted().Ellipsis();
                        }
                    }

                    if (playing.CanPrevious)
                    {
                        MarkButton(Marks.Previous, "Previous", PreviousCommand);
                    }

                    MarkButton(playing.IsPlaying ? Marks.Pause : Marks.Play, playing.IsPlaying ? "Pause" : "Play", PlayPauseCommand);
                    if (playing.CanNext)
                    {
                        MarkButton(Marks.Next, "Next", NextCommand);
                    }
                }
            }

            if (own)
            {
                Controls(theme);
            }

            if (Shell.Player.Trouble is { Length: > 0 } trouble)
            {
                Text(trouble).Small().TextColor(theme.Error).Wrap();
            }
        }
    }

    private void Controls(Theme theme)
    {
        Player player = Shell.Player;
        TimeSpan length = player.Length, at = player.Position;
        float seconds = Math.Max(1, (float)length.TotalSeconds);
        if (seconds != _placeLength)
        {
            (_place, _placeLength) = (new SliderState(0, seconds, 0, 5), seconds);
        }

        if (!_place.Held)
        {
            _place.Set((float)at.TotalSeconds);
        }

        using (Row().FillWidth().Gap(8).ItemsCenter())
        {
            Text(Clock((int)at.TotalSeconds)).Font(Skin.Figures).Small().Muted().MinWidth(40);
            Slider(_place, SeekCommand).Grow().Label("Position in the song");
            Text(Clock((int)Math.Round(length.TotalSeconds))).Font(Skin.Figures).Small().Muted().MinWidth(40).TextAlign(TextAlign.End);
        }

        bool shuffle = Shell.Settings.MusicShuffle;
        Repeat repeat = Shell.Settings.MusicRepeat;
        using (Row().FillWidth().Gap(8).ItemsCenter())
        {
            Toggle(theme, 20, Marks.Shuffle, shuffle ? "Shuffle: on" : "Shuffle: off", shuffle, ToggleShuffleCommand);
            Toggle(theme, 21, repeat == Repeat.One ? Marks.RepeatOne : Marks.Repeat,
                repeat switch { Repeat.All => "Repeat: all", Repeat.One => "Repeat: one", _ => "Repeat: off" }, repeat != Repeat.Off, CycleRepeatCommand);
            using (Column().Size(32).Center().Decorative())
            {
                Icon(player.Volume < 0.005f ? Marks.Silent : player.Volume < 0.5f ? Marks.Quiet : Marks.Loud).Size(18).TextColor(theme.MutedText);
            }

            Slider(_volume, VolumeCommand).Grow().Label("Music volume");
        }

        // The place moves while it plays: once a second, and only while there is something to move.
        if (player.IsPlaying)
        {
            RenderAt(Math.Floor(Now) + 1);
        }
    }

    private void Toggle(Theme theme, int id, VectorPath mark, string name, bool on, Command click)
    {
        Inks inks = Skin.HeldInksOr(theme, on);
        using (Column(id: id, label: name).Size(32).Center().Key(theme, on)
            .OnClick(click).Role(Role.Button).Tooltip(name).RingsFocus())
        {
            Icon(mark).Size(18).TextColor(on ? inks.Accent : theme.MutedText).Decorative();
        }
    }

    private void Find(Theme theme)
    {
        using (Row().FillWidth().Height(52).KeepSize().PadX(16).Gap(12).ItemsCenter().BorderBottom(1, theme.Border))
        {
            Icon(Marks.Search).Size(18).TextColor(theme.MutedText).Decorative();
            Skin skin = Skin;
            using (Row().Grow().MinWidth(0).Height(32).PadX(skin.IsChiselled ? 8 : 0).ItemsCenter()
                .Fill(skin.IsChiselled ? theme.Field : ColorF.Transparent).Edge(skin, Relief.Sunken)
                .OnKey(Keys.Enter, PlayActiveCommand).OnKey(Keys.Escape, LeaveNowCommand))
            {
                TextField(_query, "Search songs", id: FieldId, label: "Search songs")
                    .Grow().Lead().Fill(ColorF.Transparent).Border(0, ColorF.Transparent).Pad(0).FocusRing(false).OnChange(NarrowCommand)
                    // Bound on the field itself, which otherwise keeps these.
                    .OnKey(Keys.Down, StepCommand(1)).OnKey(Keys.Up, StepCommand(-1))
                    .OnKey(Keys.PageDown, StepCommand(8)).OnKey(Keys.PageUp, StepCommand(-8));
            }

            if (_folderNames.Length > 0)
            {
                Select(_folder, _folders, NarrowCommand, id: FolderId, label: "Folder").Fielded(Colors).Width(MathF.Round(140 * Math.Max(1, Context.TextScale)));
            }

            MarkButton(Marks.Folder, "Choose a folder", ChooseCommand);
        }
    }

    private void List(Theme theme)
    {
        Library library = Shell.Library;
        if (_shown.Length == 0)
        {
            using (Column().FillWidth().Grow().Pad(16).Gap(8).ItemsStart())
            {
                string said = library.State switch
                {
                    LibraryState.Scanning => "Looking for music.",
                    LibraryState.Missing => $"The folder {library.Root} isn't there.",
                    _ => library.Songs.Length == 0 ? $"There's no music in {library.Root}" : "No song matches.",
                };
                Text(said).Small().Muted().Wrap();
                if (library.State == LibraryState.Missing || (library.State == LibraryState.Ready && library.Songs.Length == 0))
                {
                    Push("Choose a folder", ChooseCommand).Id(4);
                }
            }

            return;
        }

        using (Container list = Column(id: ListId, role: Role.List, label: "Songs")
            .Grow().MinHeight(0).FillWidth().Pad(8).Bars(Colors).Virtualize(_shown.Length, RowHigh))
        {
            foreach (int row in list.RowsOnScreen)
            {
                SongRow(theme, row);
            }
        }
    }

    private void SongRow(Theme theme, int row)
    {
        Song song = _shown[row];
        bool lit = row == _active;
        bool current = Shell.IsOwnMusic && Shell.Player.Current?.Path == song.Path;
        Inks inks = Skin.RowInksOr(theme, lit);
        string under = song.Artist.Length > 0 && song.Folder.Length > 0 ? $"{song.Artist}, {song.Folder}" : song.Artist.Length > 0 ? song.Artist : song.Folder;
        string named = current ? $"{song.Title}, playing now" : song.Title;
        using (Row(id: 1000 + row, label: named).FillWidth().Height(RowHigh).PadX(8).Gap(8).ItemsCenter()
            .ListRow(theme, lit).OnClick(PlayRowCommand(row)).KeepsFocus().Role(Role.Option, lit))
        {
            using (Column().Size(14).Center().Decorative())
            {
                if (current)
                {
                    Icon(Marks.Note).Size(14).TextColor(inks.Accent);
                }
            }

            using (Column().Grow().MinWidth(0))
            {
                Text(song.Title).TextColor(inks.Text).Ellipsis();
                if (under.Length > 0)
                {
                    Text(under).Caption().TextColor(inks.Muted).Ellipsis();
                }
            }

            if (song.Seconds > 0)
            {
                Text(Clock(song.Seconds)).Font(Skin.Figures).Small().TextColor(inks.Muted);
            }
        }
    }

    private static string Clock(int seconds) => seconds >= 3600
        ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
        : $"{seconds / 60}:{seconds % 60:00}";

    // ---- What is done ----------------------------------------------------------------------------------------------

    [Command]
    private void Step(int by)
    {
        if (_shown.Length > 0)
        {
            _active = Math.Clamp(_active + by, 0, _shown.Length - 1);
            ScrollToRow(ListId, _active);
        }
    }

    [Command]
    private void PlayActive() => PlayRow(_active);

    [Command]
    private void PlayRow(int row)
    {
        if (row < _shown.Length && !Meridian.Shell.IsSample)
        {
            _active = row;
            Shell.Player.Play(_shown, row);
        }
    }

    [Command]
    private void PlayPause() => Shell.Send(MediaAct.PlayPause);

    [Command]
    private void Next() => Shell.Send(MediaAct.Next);

    [Command]
    private void Previous() => Shell.Send(MediaAct.Previous);

    [Command]
    private void Seek() => Shell.Player.Seek(TimeSpan.FromSeconds(_place.Value));

    [Command]
    private void Volume() => Shell.SetMusicVolume(_volume.Value);

    [Command]
    private void ToggleShuffle() => Shell.SetShuffle(!Shell.Settings.MusicShuffle);

    [Command]
    private void CycleRepeat() => Shell.SetRepeat((Repeat)(((int)Shell.Settings.MusicRepeat + 1) % 3));

    [Command]
    private async void Choose()
    {
        IsAsking = true;
        try
        {
            FileDialogResult answer = await ShowFileDialog(new FileDialog
            {
                Kind = FileDialogKind.Folder,
                Title = "Choose a folder of music",
                Location = Directory.Exists(Shell.MusicFolder) ? Shell.MusicFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            });
            if (answer.Path is { } path)
            {
                Shell.SetMusicFolder(path);
            }
        }
        finally
        {
            IsAsking = false;
        }
    }
}
