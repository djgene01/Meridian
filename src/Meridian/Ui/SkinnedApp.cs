using CushtyUI.Imaging;
using Meridian.Native;

namespace Meridian.Ui;

/// <summary>What every surface of the shell draws in the theme's own way: its frame, its title strip, its icons.</summary>
public abstract partial class SkinnedApp : App
{
    protected const float CaptionHigh = 24;

    protected Skin Skin => Colors.Skin();

    /// <summary>What the title strip and the frame add to a window's height.</summary>
    public static float FrameRoom(Skin skin) => (skin.Caption == null ? 0 : CaptionHigh) + (EdgeWide(skin) * 2);

    /// <summary>How wide a surface's frame is. A border takes no room of its own, so what is inside is kept off it.</summary>
    public static float EdgeWide(Skin skin) => skin.IsChiselled ? 2 : skin.Frame;

    /// <summary>The surface's fill and the line round it.</summary>
    protected void Frame(Theme theme)
    {
        Skin skin = Skin;
        Root.Fill(theme.Surface).Radius(skin.Card).Pad(EdgeWide(skin));
        if (!skin.IsChiselled)
        {
            Root.Border(skin.Frame, skin.FrameColor ?? theme.Border);
        }
    }

    /// <summary>The light and dark edges of a chiselled surface: drawn last, over what is in it.</summary>
    protected void Rim()
    {
        Skin skin = Skin;
        if (!skin.IsChiselled)
        {
            return;
        }

        float wide = Context.Width, high = Context.Height;
        Line(901, 0, 0, wide, 1, skin.Light);
        Line(902, 0, 0, 1, high, skin.Light);
        Line(903, 0, high - 1, wide, 1, skin.Dark);
        Line(904, wide - 1, 0, 1, high, skin.Dark);
        Line(905, 1, high - 2, wide - 2, 1, skin.Shade);
        Line(906, wide - 2, 1, 1, high - 2, skin.Shade);
    }

    // Places are counted from inside the room the frame keeps, so that is taken off again.
    private void Line(int id, float x, float y, float wide, float high, ColorF color) =>
        Box(id: id).Absolute(x - EdgeWide(Skin), y - EdgeWide(Skin)).Size(wide, high).Fill(color).HitTest(false).Decorative();

    /// <summary>The strip with the surface's name that the period themes have; nothing in Meridian's own.</summary>
    protected void Caption(string name)
    {
        Skin skin = Skin;
        if (skin.Caption is not { } fill)
        {
            return;
        }

        Container strip = Row(id: 900).FillWidth().Height(CaptionHigh).KeepSize().ItemsCenter().Decorative();
        using (skin.CaptionIsCentred ? strip.JustifyCenter().BorderBottom(1, Colors.Border) : strip.PadX(8).Gradient(fill))
        {
            if (skin.CaptionIsCentred)
            {
                Box().Absolute(4, 5).Size(Context.Width - (EdgeWide(skin) * 2) - 8, 14).Gradient(fill).HitTest(false);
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

    /// <summary>An app's icon as the theme redraws it.</summary>
    protected ImageSource Dressed(ImageSource icon, float size, bool lit = false) => Pictures.In(icon, Skin, size, lit);

    /// <summary>A button with words, its edges the theme's.</summary>
    protected Element Push(string text, Command click)
    {
        Skin skin = Skin;
        Element button = Button(text, click);
        return skin.IsChiselled ? button.Fill(Colors.Surface).Edge(skin, Relief.Raised) : button;
    }

    protected void AppIcon(ImageSource? icon, float size, bool lit = false)
    {
        if (icon != null)
        {
            Image(Dressed(icon, size, lit)).Size(size).Fit(ImageFit.Contain).Decorative();
        }
        else
        {
            Icon(Marks.Window).Size(size).TextColor(Colors.MutedText).Decorative();
        }
    }
}
