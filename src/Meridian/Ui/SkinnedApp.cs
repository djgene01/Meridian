using CushtyUI.Imaging;
using Meridian.Native;

namespace Meridian.Ui;

/// <summary>What every surface of the shell draws in the theme's own way: its frame, its title strip, its icons.</summary>
public abstract partial class SkinnedApp : App
{
    protected float CaptionHigh => Skin.TitleHigh;

    protected Skin Skin => Colors.Skin();

    /// <summary>What the title strip and the frame add to a window's height.</summary>
    public static float FrameRoom(Skin skin) => (skin.Caption == null ? 0 : skin.TitleHigh) + (EdgeWide(skin) * 2);

    /// <summary>How wide a surface's frame is. A border takes no room of its own, so what is inside is kept off it.</summary>
    public static float EdgeWide(Skin skin) => skin.IsChiselled ? 2 : skin.Frame;

    /// <summary>The surface's fill and the line round it.</summary>
    protected void Frame(Theme theme)
    {
        Skin skin = Skin;
        Root.Fill(theme.Surface).Radius(skin.Card).Pad(EdgeWide(skin));
        if (skin.BodyFont is { } body)
        {
            Root.Font(body);
        }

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

        if (skin.Part("title") is { } look)
        {
            PaintedTitle(look, name, Context.Width - (EdgeWide(skin) * 2), TitleClose, 900);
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

    /// <summary>A part's picture behind what is in a container; described first, so the rest is over it. The offsets take
    /// back the container's own padding.</summary>
    protected Element Painted(PartLook look, float width, float height, float padX = 0, float padY = 0, int id = 990) =>
        Image(look.Paint(width, height, Window.Scale), id: id).Absolute(-padX, -padY).Size(width, height).Fit(ImageFit.Fill).Decorative();

    /// <summary>Words, with the part's shadow under them where it has one.</summary>
    protected void Words(string words, PartLook? look, ColorF ink, string? font, bool bold, float? size = null, int id = 991)
    {
        Element Say(ColorF color, int at)
        {
            Element text = Text(words, id: at).Small().Bold(bold).TextColor(color).Ellipsis();
            if (font != null) { text.Font(font); }
            if (size is { } set) { text.FontSize(set); }
            return text;
        }

        using (Column(id: id).MinWidth(0))
        {
            // Done as the start button does it: the shadow placed a pixel low and right, and dimmed, so the words stay crisp.
            if (look?.Shadow is { } shadow)
            {
                Say(shadow, 1).Absolute(1, 1).FillWidth().Disabled().Decorative();
            }

            Say(look?.Text ?? ink, 2);
        }
    }

    /// <summary>The title strip in the theme's painted form, with a close button where the theme draws one.</summary>
    protected void PaintedTitle(PartLook look, string name, float wide, Command? close, int id)
    {
        Skin skin = Skin;
        float high = skin.TitleHigh;
        // The fill under the painting is its middle colour: words take their colour against the fill, not the picture.
        using (Row(id: id).FillWidth().Height(high).KeepSize().PadX(8).Gap(6).ItemsCenter().Fill(look.Sample(0.5f)))
        {
            Painted(look, wide, high, 8, 0);
            using (Row().Grow().MinWidth(0).ItemsCenter())
            {
                Words(name, look, skin.CaptionText, skin.TitleFont, true);
            }

            if (close is { } leave && skin.Part("close") is { } button)
            {
                CloseKey(button, high - 6, leave);
            }
        }
    }

    private readonly PointerDrag _closeHeld = new();

    // The press alone changes the picture, and being told of it draws the window again.
    [Command]
    private void ClosePressed()
    {
    }

    protected void CloseKey(PartLook rest, float side, Command close, string name = "Close")
    {
        Skin skin = Skin;
        PartLook? down = skin.Part("closePressed");
        Container key = Column(id: 992, label: name).Size(side).KeepSize().Center().OnClick(close).Role(Role.Button).RingsFocus();
        if (down != null)
        {
            // Only to be told of the press: the click is still what closes.
            key.OnDrag(_closeHeld, ClosePressedCommand);
        }

        bool held = down != null && _closeHeld.Held;
        using (key)
        {
            Painted(held ? down! : rest, side, side);
            if (!held && skin.Part("closeHover") is { } over)
            {
                Painted(over, side, side, id: 993).ShowOnHover();
            }

            Icon(Marks.Close).Size(side - 8).TextColor(rest.Text ?? skin.CaptionText).Decorative();
        }
    }

    /// <summary>An app's icon as the theme redraws it.</summary>
    /// <summary>What the close button of a title strip does; null where the surface has none.</summary>
    protected virtual Command? TitleClose => null;

    /// <summary>A share of something, in blocks where the theme draws them so.</summary>
    protected void Meter(float share, ColorF color, float high, string name, int id = 994)
    {
        Skin skin = Skin;
        if (skin.ProgressSegments == 0 && skin.Part("progress") == null)
        {
            Progress(share, color, id: id, label: name).FillWidth().Height(high);
            return;
        }

        PartLook? look = skin.Part("progress");
        int blocks = Math.Max(1, skin.ProgressSegments);
        using (Row(id: id, label: name).FillWidth().Height(Math.Max(high, 6)).Gap(skin.ProgressSegments > 0 ? 2 : 0).Role(Role.ProgressBar).ProgressValue(share))
        {
            for (int i = 0; i < blocks; i++)
            {
                Container block = Column(id: i + 1).Grow().MinWidth(0).FillHeight().Decorative();
                using (i < MathF.Round(share * blocks) ? block.Fill(look?.Sample(0.5f) ?? color) : block.Fill(Colors.Track))
                {
                }
            }
        }
    }

    protected ImageSource Dressed(ImageSource icon, float size, bool lit = false) => Pictures.In(icon, Skin, size, lit);

    /// <summary>A button with words, its edges the theme's.</summary>
    protected Element Push(string text, Command click)
    {
        return Button(text, click).Pushed(Colors);
    }

    /// <summary>The square of a box that is ticked, in the theme's shape.</summary>
    protected void CheckSquare(Theme theme, bool on)
    {
        Skin skin = Skin;
        PartLook? look = skin.Part("check");
        Container square = Column().Size(16, 16).Center().Fill(look?.First ?? theme.Field).Gradient(look?.Two).Decorative();
        if (skin.IsChiselled)
        {
            ((Element)square).Well(skin);
        }
        else
        {
            square.Border(1, look?.Edge ?? theme.Text);
            if (look is { Radius.Length: > 0 })
            {
                square.Radius(look.Radius[0]);
            }
        }

        using (square)
        {
            if (on)
            {
                Icon(Marks.Check).Size(14).TextColor(look?.Text ?? theme.Text);
            }
        }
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
