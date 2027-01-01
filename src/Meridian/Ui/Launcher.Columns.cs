using CushtyUI.Imaging;
using Microsoft.Win32;

namespace Meridian.Ui;

/// <summary>The two menus of two columns: apps on the left, places on the right.</summary>
public sealed partial class LauncherApp
{
    private bool _allOpen;
    private readonly HashSet<string> _expanded = [];
    private ImageSource? _face;

    private string Account => Shell.IsSample ? "Alex" : Environment.UserName;

    private void ReadFace()
    {
        // Only a picture the person set; where there is none the figure is drawn.
        if (Shell.IsDry)
        {
            return;
        }

        try
        {
            string? sid = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\{sid}");
            if (key?.GetValue("Image96") is string path && File.Exists(path))
            {
                _face = ImageSource.Load(path);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // The drawn figure does.
        }
    }

    private void Face(Theme theme, float size)
    {
        using (Column(id: 93).Size(size).KeepSize().Fill(theme.RaisedSurface).Border(2, Skin.Part("picture")?.Edge ?? ColorF.White).Radius(Skin.Control).Clip().Decorative())
        {
            if (_face != null)
            {
                Image(_face).Size(size).Fit(ImageFit.Cover).Decorative();
            }
            else
            {
                ColorF ink = theme.Accent;
                Box().Absolute(size * 0.33f, size * 0.16f).Size(size * 0.34f).Radius(size * 0.17f).Fill(ink);
                Box().Absolute(size * 0.18f, size * 0.56f).Size(size * 0.64f, size * 0.5f).Radius(size * 0.25f).Fill(ink);
            }
        }
    }

    private void TwoColumnXp(Theme theme)
    {
        Skin skin = Skin;
        PartLook? head = skin.Part("menuHeader"), foot = skin.Part("menuFooter"), left = skin.Part("menuLeft"), right = skin.Part("menuRight");
        ColorF bandText = head?.Text ?? (skin.Caption != null ? skin.CaptionText : theme.Text);
        float wide = Context.Width - (EdgeWide(skin) * 2);
        using (Column().FillWidth().Grow().MinHeight(0))
        {
            using (Row().FillWidth().Height(64).KeepSize().PadX(10).Gap(10).ItemsCenter().Fill(head?.Sample(0.5f) ?? theme.RaisedSurface).Gradient(head == null ? skin.Caption : null))
            {
                if (head != null)
                {
                    Painted(head, wide, 64, 10, 0, 980);
                }

                Face(theme, 48);
                Words(Account, head, bandText, skin.TitleFont, true, 20);
            }

            SearchBox(theme, always: false);
            if (_powerOpen)
            {
                PowerView(theme);
            }
            else if (IsSearching)
            {
                Found(theme);
            }
            else
            {
                using (Row().FillWidth().Grow().MinHeight(0))
                {
                    using (Column().Width(232).KeepSize().FillHeight().Fill(left?.First ?? theme.Surface).Gradient(left?.Two).Pad(6))
                    {
                        using (Column(label: "Apps").FillWidth().Grow().MinHeight(0).ScrollY())
                        {
                            List<MenuNode> pinned = Pinned();
                            foreach (MenuNode node in pinned)
                            {
                                Node(theme, node, 36, icon: 28);
                            }

                            Node(theme, MenuNode.Line, 36);
                            foreach (MenuNode node in Frequent(Math.Max(0, 8 - pinned.Count)))
                            {
                                Node(theme, node, 36, icon: 28);
                            }
                        }

                        Line(theme, 94);
                        ColorF? arrow = skin.Part("allPrograms")?.First;
                        Node(theme, new MenuNode("All Programs") { Mark = Marks.Play, Badge = arrow, Sub = Programs, Centred = true }, 34, icon: 20);
                    }

                    using (Column(label: "Places").Grow().MinWidth(0).FillHeight().Fill(right?.First ?? theme.RaisedSurface).Gradient(right?.Two).Pad(6).ScrollY()
                        .Border(new Edges(1, 0, 0, 0), right?.Left ?? theme.Border))
                    {
                        Node(theme, Folder("Documents", Marks.Document, Environment.SpecialFolder.MyDocuments) with { Strong = true }, 32, icon: 22);
                        Node(theme, new MenuNode("Recent") { Mark = Marks.Folder, Sub = RecentFiles }, 32, icon: 22);
                        Node(theme, Folder("Pictures", Marks.Picture, Environment.SpecialFolder.MyPictures) with { Strong = true }, 32, icon: 22);
                        Node(theme, Folder("Music", Marks.Note, Environment.SpecialFolder.MyMusic) with { Strong = true }, 32, icon: 22);
                        Node(theme, Place("Computer", Marks.Desktop, "shell:MyComputerFolder") with { Strong = true }, 32, icon: 22);
                        Node(theme, MenuNode.Line, 32);
                        Node(theme, Place("Control Panel", Marks.Sliders, "control.exe"), 32, icon: 22);
                        Node(theme, new MenuNode("Settings") { Mark = Marks.Sliders, Sub = SettingsMenu }, 32, icon: 22);
                        Node(theme, new MenuNode("Search") { Mark = Marks.Search, Open = Find }, 32, icon: 22);
                        Node(theme, Command("Run a command", "Run..."), 32, icon: 22);
                    }
                }
            }

            using (Row().FillWidth().Height(44).KeepSize().PadX(8).Gap(8).ItemsCenter().JustifyEnd().Fill(foot?.Sample(0.9f) ?? theme.RaisedSurface).Gradient(foot == null ? skin.Caption : null))
            {
                if (foot != null)
                {
                    Painted(foot, wide, 44, 8, 0, 981);
                }

                FootButton(theme, "Log off", Marks.SignOut, MenuIcons.LogOff, LogOffCommand, foot?.Text ?? bandText);
                FootButton(theme, "Turn off computer", Marks.Power, MenuIcons.TurnOff, PowerCommand, foot?.Text ?? bandText);
            }
        }
    }

    private void FootButton(Theme theme, string name, VectorPath mark, VectorPath square, Command act, ColorF ink)
    {
        using (Row(id: name.Length, label: name).Height(30).PadX(10).Gap(6).ItemsCenter().Key(theme).OnClick(act).Role(Role.Button).RingsFocus().KeepsFocus())
        {
            if (Skin.Pictures == PictureStyle.AsTheyAre)
            {
                Icon(square).Size(22).Decorative();
            }
            else
            {
                Icon(mark).Size(16).TextColor(ink).Decorative();
            }

            Text(name).Small().TextColor(ink);
        }
    }

    [Command]
    private void LogOff() => AskToLeave(Leaving.SignOut);

    private void TwoColumn7(Theme theme)
    {
        ColorF dark = ColorF.Over(theme.Surface, theme.Text.WithAlpha(0.09f));
        using (Row().FillWidth().Grow().MinHeight(0).Pad(6).Gap(6))
        {
            using (Column().Width(Context.TextScale > 1.25f ? 208 : 248).KeepSize().FillHeight().Fill(Skin.Part("menuLeft")?.First ?? theme.Surface).Gradient(Skin.Part("menuLeft")?.Two).Radius(Skin.Control))
            {
                if (IsSearching)
                {
                    Found(theme);
                }
                else
                {
                    using (Column(label: _allOpen ? "All programs" : "Apps").FillWidth().Grow().MinHeight(0).Pad(4).ScrollY())
                    {
                        if (_allOpen)
                        {
                            Tree(theme, Programs(), 0, "");
                        }
                        else
                        {
                            List<MenuNode> pinned = Pinned();
                            foreach (MenuNode node in pinned.Concat(Frequent(Math.Max(0, 10 - pinned.Count))))
                            {
                                Node(theme, node, 34);
                            }
                        }
                    }

                    Line(theme, 95);
                    using (Column().FillWidth().PadX(4))
                    {
                        Node(theme, _allOpen
                            ? new MenuNode("Back") { Mark = Marks.Overview, Open = CloseAll }
                            : new MenuNode("All Programs") { Mark = Marks.Folder, Open = () => _allOpen = true }, 32, icon: 20);
                    }
                }

                SearchBox(theme, always: true);
            }

            using (Column().Grow().MinWidth(0).FillHeight().Fill(Skin.Part("menuRight")?.First ?? dark).Gradient(Skin.Part("menuRight")?.Two).Radius(Skin.Control).Pad(6).Gap(2))
            {
                if (_powerOpen)
                {
                    PowerView(theme);
                }
                else
                {
                    // A window here can't be seen through, so the picture can't stand out over the top edge as it might.
                    // It heads the column instead: in a mount of its own, its name under it, closed off by a line.
                    using (Column().FillWidth().ItemsCenter().PadTop(8).Gap(6).KeepSize())
                    {
                        using (Column(id: 97).Size(76).KeepSize().Center().Fill(theme.Surface).Border(1, theme.Text.WithAlpha(0.22f))
                            .Radius(Skin.Control + 4).Shadow(new BoxShadow(0, 2, 6, ColorF.Black.WithAlpha(0.25f))).Decorative())
                        {
                            Face(theme, 64);
                        }

                        Text(Account).Bold().Ellipsis();
                    }

                    Line(theme, 96);

                    using (Column(label: "Places").FillWidth().Grow().MinHeight(0).ScrollY())
                    {
                        Node(theme, Folder("Documents", Marks.Document, Environment.SpecialFolder.MyDocuments), 30, icon: 20);
                        Node(theme, Folder("Pictures", Marks.Picture, Environment.SpecialFolder.MyPictures), 30, icon: 20);
                        Node(theme, Folder("Music", Marks.Note, Environment.SpecialFolder.MyMusic), 30, icon: 20);
                        Node(theme, new MenuNode("Recent") { Mark = Marks.Folder, Sub = RecentFiles }, 30, icon: 20);
                        Node(theme, Place("Computer", Marks.Desktop, "shell:MyComputerFolder"), 30, icon: 20);
                        Node(theme, MenuNode.Line, 30);
                        Node(theme, Place("Control Panel", Marks.Sliders, "control.exe"), 30, icon: 20);
                        Node(theme, new MenuNode("Settings") { Mark = Marks.Sliders, Sub = SettingsMenu }, 30, icon: 20);
                        Node(theme, Command("Run a command", "Run..."), 30, icon: 20);
                    }

                    using (Row().FillWidth().JustifyEnd().KeepSize())
                    {
                        using (Column().Grow().MinWidth(0))
                        {
                            Node(theme, new MenuNode("Shut down") { Mark = Marks.Power, Open = () => AskToLeave(Leaving.ShutDown) }, 32, icon: 20);
                        }

                        using (Column().Width(36))
                        {
                            Node(theme, new MenuNode("More") { Sub = PowerMenu }, 32, bare: true);
                        }
                    }
                }
            }
        }
    }

    /// <summary>The Programs folders opened and closed where they stand.</summary>
    private void Tree(Theme theme, List<MenuNode> nodes, int depth, string path)
    {
        foreach (MenuNode node in nodes)
        {
            if (node.Sub == null)
            {
                Node(theme, node with { Depth = depth }, 30, icon: 20);
                continue;
            }

            string key = path + "\\" + node.Name;
            bool open = _expanded.Contains(key);
            Node(theme, new MenuNode(node.Name) { Mark = Marks.Folder, Depth = depth, Open = () => Toggle(key) }, 30, icon: 20);
            if (open)
            {
                Tree(theme, node.Sub(), depth + 1, key);
            }
        }
    }

    private void Toggle(string key)
    {
        if (!_expanded.Remove(key))
        {
            _expanded.Add(key);
        }
    }

    private void CloseAll()
    {
        _allOpen = false;
        _at = -1;
        Invalidate();
    }
}
