using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The start button: one of a few drawn here, or a picture of the person's own, over whatever theme is on.</summary>
public sealed partial class SettingsApp
{
    private readonly TextEditor _startWord = new();
    private bool _startWordRead;
    private string? _startProblem;

    private static readonly FileFilter s_png = new("PNG pictures", "png");

    private void StartButtons(Theme theme)
    {
        if (!_startWordRead)
        {
            _startWordRead = true;
            _startWord.SetText(Settings.StartLabel ?? "");
        }

        using (Section("Start button"))
        {
            using (RadioGroup(label: "Start button").FillWidth())
            using (Grid().FillWidth().Columns([Track.Fr(1), Track.Fr(1)]).Gap(8))
            {
                for (int i = 0; i < StartButton.Choices.Length; i++)
                {
                    (string? id, string name, string about) = StartButton.Choices[i];
                    bool picked = id == Settings.StartButton;
                    Inks inks = Skin.HeldInksOr(theme, picked);
                    using (Column(id: i + 1, label: name).FillWidth().Pad(8).Gap(2).Key(theme, picked)
                        .OnClick(PickStartCommand(i)).Role(Role.RadioButton, picked).RingsFocus())
                    {
                        Text(name).TextColor(inks.Text).Ellipsis();
                        Text(about).Caption().TextColor(inks.Muted).Wrap();
                    }
                }
            }

            if (Settings.StartButton == "picture")
            {
                Choice(30, "Three frames in a strip", "Rest, hover and pressed, from top to bottom", Settings.StartPictureStrip);
            }

            if (_startProblem is { } wrong)
            {
                Text(wrong).Small().TextColor(theme.Error).Wrap();
            }

            using (Column().FillWidth().Gap(4))
            {
                Text("Word on the button");
                TextField(_startWord, "As the button has it", label: "Word on the button").FillWidth().OnChange(StartWordCommand).Fielded(Colors);
            }
        }
    }

    [Command]
    private async void PickStart(int which)
    {
        string? choice = StartButton.Choices[which].Id;
        _startProblem = null;
        if (choice == "picture")
        {
            FileDialogResult answer = await ShowFileDialog(new FileDialog
            {
                Kind = FileDialogKind.Open, Title = "Choose a picture for the start button", Filters = [s_png],
                Location = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            });
            if (answer.Path is not { } path)
            {
                return;
            }

            try
            {
                // The person's file is only read; what Meridian shows is a copy of its own.
                var info = new FileInfo(path);
                byte[] bytes = info.Length <= 1_048_576 ? File.ReadAllBytes(path) : throw new FileProblemException("The button's picture is over 1 MB.");
                StartButton.Decode(bytes, Settings.StartPictureStrip ? 3 : 1);
                Directory.CreateDirectory(OwnThemes.Folder);
                File.WriteAllBytes(Path.Combine(OwnThemes.Folder, StartButton.ChosenPicture), bytes);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or FileProblemException)
            {
                _startProblem = error.Message;
                Invalidate();
                return;
            }
        }

        Settings.StartButton = choice;
        ApplyStart();
    }

    [Command]
    private void StartWord()
    {
        string word = _startWord.Value.Trim();
        Settings.StartLabel = word.Length == 0 ? null : word.Length > 24 ? word[..24] : word;
        ApplyStart();
    }

    private void ApplyStart()
    {
        shell.Save();
        shell.Refresh();
        Invalidate();
    }
}
