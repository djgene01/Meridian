using Meridian.Native;
using Meridian.Services;

namespace Meridian.Ui;

// What is behind the windows: the wallpaper of the theme, and the icons.
public sealed partial class SettingsApp
{
    private static readonly (string Name, int Minutes)[] s_turns =
        [("5 minutes", 5), ("30 minutes", 30), ("1 hour", 60), ("6 hours", 360), ("1 day", 1440)];

    private static readonly (string Name, int Size)[] s_iconSizes = [("Small", 32), ("Medium", 48), ("Large", 72)];

    private static readonly FileFilter s_pictures = new("Pictures", "jpg;jpeg;png;bmp;gif;webp");

    private Wallpaper Paper => shell.Wallpaper;

    /// <summary>Brings a part into view, for the desktop's menus and the search to open.</summary>
    public void ShowAt(string part)
    {
        // A window that was only just asked for has nothing to scroll yet.
        if (_isOpen)
        {
            ScrollIntoView(part);
            Invalidate();
        }
        else
        {
            _opensAt = part;
        }
    }

    private bool _isOpen;
    private string? _opensAt;

    private void DesktopIcons()
    {
        using (Section("Desktop"))
        {
            Choice(9, "Meridian's desktop", "Icons and wallpaper in the theme's style. The Windows desktop stays as it is underneath", Settings.DrawsDesktop);
            if (!Settings.DrawsDesktop)
            {
                return;
            }

            Choice(10, "Icons", "The files, folders and shortcuts on your desktop", Settings.ShowDeskIcons);
            if (Settings.ShowDeskIcons)
            {
                using (Segmented(label: "Size of the icons"))
                {
                    for (int i = 0; i < s_iconSizes.Length; i++)
                    {
                        Segment(s_iconSizes[i].Name, Settings.DeskIconSize == s_iconSizes[i].Size, IconSizeCommand(i), id: i + 1);
                    }
                }
            }
        }
    }

    private void WallpaperChoices(Theme theme)
    {
        if (!Settings.DrawsDesktop)
        {
            return;
        }

        using (Column(id: "wallpaper", label: "Wallpaper").FillWidth().Gap(14))
        {
            using (Column().FillWidth().Gap(4))
            {
                Text("Wallpaper").Heading().HeadingLevel(2);
                Text($"For the {Skin.Name} theme. Every theme keeps its own").Small().Muted().Wrap();
            }

            using (Segmented(label: "Where the wallpaper comes from"))
            {
                Segment("Drawn", Paper.From == WallpaperFrom.Drawn, FromCommand((int)WallpaperFrom.Drawn), id: 1);
                Segment("Picture", Paper.From == WallpaperFrom.Picture, FromCommand((int)WallpaperFrom.Picture), id: 2);
                Segment("Folder", Paper.From == WallpaperFrom.Folder, FromCommand((int)WallpaperFrom.Folder), id: 3);
                Segment("Same as Windows", Paper.From == WallpaperFrom.Windows, FromCommand((int)WallpaperFrom.Windows), id: 4);
            }

            switch (Paper.From)
            {
                case WallpaperFrom.Drawn:
                    DrawingChoices(theme);
                    return;
                case WallpaperFrom.Picture:
                    PictureChoices();
                    break;
                case WallpaperFrom.Folder:
                    FolderChoices();
                    break;
                default:
                    Text("Shows the picture that is set in Windows, and follows when it changes there").Small().Muted().Wrap();
                    break;
            }

            if (shell.WallpaperProblem is { } problem)
            {
                Text(problem).Small().Wrap().Role(Role.Alert);
            }

            if ((Paper.From == WallpaperFrom.Picture && Paper.Picture == null) || (Paper.From == WallpaperFrom.Folder && Paper.Folder == null))
            {
                return;
            }

            using (Segmented(label: "How the picture fills the screen"))
            {
                for (int i = 0; i <= (int)WallpaperFit.Tile; i++)
                {
                    Segment($"{(WallpaperFit)i}", (int)Paper.Fit == i, FitCommand(i), id: i + 1);
                }
            }

            // The other themes have every colour there is.
            if (Skin.Pictures != PictureStyle.AsTheyAre)
            {
                Choice(11, "In the theme's colours", "Draws the picture again with the colours of this theme", shell.WallpaperInColours);
            }
        }
    }

    private void DrawingChoices(Theme theme)
    {
        using (RadioGroup(label: "Drawing").FillWidth())
        using (Grid().FillWidth().Columns([Track.Fr(1), Track.Fr(1), Track.Fr(1)]).Gap(8))
        {
            for (int i = 0; i < Drawings.Names.Length; i++)
            {
                bool picked = i == shell.Drawing;
                Inks inks = Skin.HeldInksOr(theme, picked);
                using (Column(id: i + 1, label: Drawings.Names[i]).FillWidth().Pad(8).Gap(8).Key(theme, picked)
                    .OnClick(DrawCommand(i)).Role(Role.RadioButton, picked).RingsFocus())
                {
                    using (Column().FillWidth().Height(84).Clip().Fill(shell.Ground).Border(1, theme.Border).Decorative())
                    {
                        if (shell.ThumbOf(Skin, theme, i) is { } thumb)
                        {
                            Image(thumb).FillWidth().Height(84).Fit(ImageFit.Cover);
                        }
                        else if (Skin.Ground == null)
                        {
                            Box().FillWidth().Height(84).Gradient(Skin.Backdrop);
                        }
                    }

                    Text(Drawings.Names[i]).Small().TextColor(inks.Text).Ellipsis();
                }
            }
        }
    }

    private void PictureChoices()
    {
        Chosen(1, "Picture", Paper.Picture, "None chosen yet", "Choose a picture", PictureCommand(-1));
        MonitorSpot[] screens = shell.DeskScreens;
        if (screens.Length < 2 || Paper.Picture == null)
        {
            return;
        }

        for (int i = 0; i < screens.Length; i++)
        {
            string? own = Paper.Screens.GetValueOrDefault(screens[i].Device);
            Chosen(10 + i, ScreenName(screens, i), own, "The same picture", own == null ? "Choose another" : "Use the same",
                own == null ? PictureCommand(i) : SameCommand(i));
        }
    }

    private void FolderChoices()
    {
        Chosen(2, "Folder", Paper.Folder, "None chosen yet", "Choose a folder", FolderCommand);
        if (Paper.Folder == null)
        {
            return;
        }

        Text("A new picture every");
        using (Segmented(label: "A new picture every"))
        {
            for (int i = 0; i < s_turns.Length; i++)
            {
                Segment(s_turns[i].Name, Paper.Minutes == s_turns[i].Minutes, TurnCommand(i), id: i + 1);
            }
        }

        using (Row())
        {
            Push("Next picture now", NextCommand);
        }
    }

    private void Chosen(int id, string name, string? path, string without, string button, Command click)
    {
        using (Row(id: id).FillWidth().Gap(16).ItemsCenter())
        {
            using (Column().Grow().MinWidth(0).Gap(2))
            {
                Text(name);
                Element about = Text(path == null ? without : Path.GetFileName(path) is { Length: > 0 } file ? file : path).Small().Muted().Ellipsis();
                if (path != null)
                {
                    about.Tooltip(path);
                }
            }

            Push(button, click);
        }
    }

    // By where it stands, as the person in front of it knows it.
    private static string ScreenName(MonitorSpot[] screens, int which)
    {
        MonitorSpot one = screens[which], main = screens[0];
        if (which == 0)
        {
            return "Main screen";
        }

        int across = (one.Bounds.Left + one.Bounds.Right - main.Bounds.Left - main.Bounds.Right) / 2;
        int down = (one.Bounds.Top + one.Bounds.Bottom - main.Bounds.Top - main.Bounds.Bottom) / 2;
        string side = Math.Abs(across) >= Math.Abs(down) ? (across < 0 ? "Screen on the left" : "Screen on the right") : (down < 0 ? "Screen above" : "Screen below");
        return $"{side}, {one.Bounds.Width} x {one.Bounds.Height}";
    }

    [Command]
    private void IconSize(int which) => shell.SetDeskIcons(s_iconSizes[which].Size, true);

    [Command]
    private void From(int from) => shell.SetWallpaper(own => own.From = (WallpaperFrom)from);

    [Command]
    private void Draw(int which) => shell.SetWallpaper(own => own.Drawing = which);

    [Command]
    private void Fit(int fit) => shell.SetWallpaper(own => own.Fit = (WallpaperFit)fit);

    [Command]
    private void Turn(int which) => shell.SetWallpaper(own => own.Minutes = s_turns[which].Minutes);

    [Command]
    private void Next() => shell.NextWallpaper();

    [Command]
    private void Same(int screen)
    {
        if (screen < shell.DeskScreens.Length)
        {
            shell.SetWallpaper(own => own.Screens.Remove(shell.DeskScreens[screen].Device));
        }
    }

    // The screen it is for, or -1 for all of them.
    [Command]
    private async void Picture(int screen)
    {
        MonitorSpot? only = screen >= 0 && screen < shell.DeskScreens.Length ? shell.DeskScreens[screen] : null;
        FileDialogResult answer = await ShowFileDialog(new FileDialog
        {
            Kind = FileDialogKind.Open, Title = "Choose a wallpaper", Filters = [s_pictures],
            Location = Path.GetDirectoryName(Paper.Picture) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        });
        if (answer.Path is { } path)
        {
            shell.SetPicture(path, only);
        }
    }

    [Command]
    private async void Folder()
    {
        FileDialogResult answer = await ShowFileDialog(new FileDialog
        {
            Kind = FileDialogKind.Folder, Title = "Choose a folder of pictures",
            Location = Paper.Folder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        });
        if (answer.Path is { } path)
        {
            shell.SetWallpaper(own => own.Folder = path);
        }
    }
}
