using System.Text.Json;
using Meridian.Ui;

namespace Meridian.Services;

public static partial class OwnThemes
{
    // A file says less than a built-in theme has: gradients, bevels, inks. So whatever the file says just as get_theme
    // wrote it is the built-in's own, and only what was changed is made anew from the file.
    private static Skin Based(ThemeFile file, Skin made, List<string> notes)
    {
        Skin from = Skins.BuiltIn.FirstOrDefault(skin => skin.Id == file.From)
            ?? throw new FileProblemException($"\"from\" is \"{Short(file.From!)}\"; it names a theme Meridian comes with: {string.Join(", ", Skins.BuiltIn.Select(static skin => skin.Id))}.");
        (Theme panels, Theme bar) = Look.Make(from, LookMode.Dark, 0, null);
        ThemeFile was = Describe(from, panels, bar);

        bool Same(params Func<ThemeFile, object?>[] said) => said.All(one => Equals(one(file), one(was)));

        Skin skin = from.Again();
        (skin.Id, skin.Name, skin.Stamp) = (made.Id, made.Name, made.Stamp);
        skin.About = file.About == null ? from.About : made.About;

        bool samePanels = Same(f => f.Background, f => f.Panel, f => f.Raised, f => f.Border, f => f.Text, f => f.MutedText, f => f.Accent,
            f => f.Field, f => f.Error, f => f.Success, f => f.Warning, f => f.Font, f => f.Corners, f => f.Compact, f => f.Scrollbar, f => f.Chiselled);
        if (!samePanels)
        {
            skin.Panels = made.Panels;
            (skin.Light, skin.Shade, skin.Dark) = (made.Light, made.Shade, made.Dark);
        }

        if (!Same(f => f.Bar, f => f.BarText, f => f.BarAccent, f => f.BarFont))
        {
            (skin.Bar, skin.BarFill, skin.StateFill, skin.TaskFill) = (made.Bar, made.BarFill, made.StateFill, made.TaskFill);
        }

        if (!Same(f => f.Highlight, f => f.HighlightText))
        {
            (skin.HeldFill, skin.HeldInks, skin.RowFill, skin.RowInks) = (made.HeldFill, made.HeldInks, made.RowFill, made.RowInks);
        }

        if (!Same(f => f.TitleBar, f => f.TitleText))
        {
            (skin.Caption, skin.CaptionText, skin.CaptionIsCentred) = (made.Caption, made.CaptionText, false);
        }

        if (!Same(f => f.Desktop, f => f.DesktopLines))
        {
            (skin.Ground, skin.GroundText, skin.Backdrop, skin.Palette) = (made.Ground, made.GroundText, made.Backdrop, made.Palette);
        }

        if (!Same(f => f.Corners))
        {
            (skin.Control, skin.Card, skin.Corner) = (made.Control, made.Card, made.Corner);
        }

        if (!Same(f => f.Font, f => f.FigureFont))
        {
            (skin.Figures, skin.Advance) = (made.Figures, made.Advance);
        }

        if (!Same(f => f.FloatingBar))
        {
            (skin.Margin, skin.Under) = (made.Margin, made.Under);
        }

        if (!Same(f => f.BarHeight)) { skin.BarHeight = made.BarHeight; }
        if (!Same(f => f.AppsInMiddle)) { skin.AppsAtStart = made.AppsAtStart; }
        if (!Same(f => f.NamesWindows)) { skin.NamesWindows = made.NamesWindows; }
        if (!Same(f => f.StartMenu)) { skin.StartMenu = made.StartMenu; }
        if (!Same(f => f.Chiselled)) { skin.IsChiselled = made.IsChiselled; }
        if (!Same(f => f.FrameWidth)) { skin.Frame = made.Frame; }
        if (!Same(f => f.FrameColor)) { skin.FrameColor = made.FrameColor; }
        if (!Same(f => f.Icons)) { skin.Pictures = made.Pictures; }
        if (!Same(f => f.Drawing)) { skin.Drawing = made.Drawing; }
        if (!Same(f => f.TitleHeight)) { skin.TitleHigh = made.TitleHigh; }
        if (!Same(f => f.TitleFont)) { skin.TitleFont = made.TitleFont; }
        if (!Same(f => f.MenuFont)) { skin.MenuFont = made.MenuFont; }
        if (!Same(f => f.ClockLines)) { skin.ClockLines = made.ClockLines; }
        if (!Same(f => f.ProgressSegments)) { skin.ProgressSegments = made.ProgressSegments; }
        if (!Same(f => f.ScrollbarWidth)) { skin.ScrollbarWidth = made.ScrollbarWidth; }
        if (!Same(f => f.Separators)) { skin.Separators = made.Separators; }
        if (!Same(f => f.Shadow)) { skin.ShadowStyle = made.ShadowStyle; }
        if (!Same(f => f.BodyFont)) { skin.BodyFont = made.BodyFont; }
        if (!Same(f => f.ShadowLabels)) { skin.ShadowLabels = made.ShadowLabels; }

        if (!SameStart(file, was))
        {
            skin.Start = made.Start;
        }

        if (Write(new ThemeFile { Parts = file.Parts }) != Write(new ThemeFile { Parts = was.Parts }))
        {
            skin.Parts = made.Parts;
        }

        // Nothing was changed, so nothing had to be corrected.
        if (Write(file) == Write(Renamed(was, file)))
        {
            notes.Clear();
        }

        return skin;
    }

    private static bool SameStart(ThemeFile file, ThemeFile was) =>
        Write(new ThemeFile { StartButton = file.StartButton, StartLabel = file.StartLabel }) == Write(new ThemeFile { StartButton = was.StartButton, StartLabel = was.StartLabel });

    private static bool KeepsStart(ThemeFile file)
    {
        if (Skins.BuiltIn.FirstOrDefault(skin => skin.Id == file.From) is not { } from)
        {
            return false;
        }

        (Theme panels, Theme bar) = Look.Make(from, LookMode.Dark, 0, null);
        return SameStart(file, Describe(from, panels, bar));
    }

    private static ThemeFile Renamed(ThemeFile was, ThemeFile file)
    {
        (was.Id, was.Name, was.About) = (file.Id, file.Name, file.About);
        return was;
    }
}
