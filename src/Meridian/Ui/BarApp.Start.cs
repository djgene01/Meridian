using CushtyUI.Diagnostics;

namespace Meridian.Ui;

public sealed partial class BarApp
{
    // How wide the start button was laid out, so the rest of the bar is shared out by what it really takes.
    private float _startWide = 36;

    private StartButton Start(Skin skin, Theme theme) =>
        StartButton.Chosen(skin, theme, shell.Settings.StartButton, shell.Settings.StartLabel, shell.Settings.StartPictureStrip);

    [Command]
    private void StartSized()
    {
        float wide = LaidOutBoundsOf(LauncherId).Width;
        if (Math.Abs(wide - _startWide) > 0.5f)
        {
            _startWide = wide;
            Invalidate();
        }
    }

    private void StartKey(Theme theme, Skin skin, StartButton button, bool open)
    {
        Inks inks = skin.HeldInksOr(theme, open);
        float high = Context.Height, scale = Window.Scale;
        RgbaImage? picture = button.Picture is { } name ? StartButton.Load(name, button.Frames) : null;
        bool drawn = picture == null && button.Rest != null;
        float height = Math.Min(button.Height ?? (button.Shape == StartShape.OuterRound && picture == null ? high
            : button.Shape == StartShape.Circle && picture == null ? high - 4
            : picture != null ? high - 6 : button.Label != null ? 36 : 32), high);
        float? width = button.Width;
        if (picture != null)
        {
            width = Math.Clamp(height * picture.Width / (picture.Height / (float)button.Frames), 16, 240);
        }
        else if (button.Shape == StartShape.Circle)
        {
            width = height;
        }

        Container start = Row(id: LauncherId, label: "Apps and search").Height(height).Gap(8).ItemsCenter().Justify(Justify.Center)
            .Key(theme, open, raised: true)
            .OnClick(OpenLauncherCommand).Role(Role.Button).RingsFocus().KeepSize().OnResize(StartSizedCommand);
        if (width is { } set)
        {
            start.Width(set);
        }
        else
        {
            start.MinWidth(32);
        }

        if (picture != null || drawn)
        {
            // The picture is the whole button: none of the plain button's own ground or edges show round it.
            start.Fill(ColorF.Transparent).HoverFill(ColorF.Transparent).PressedFill(ColorF.Transparent).Border(0, ColorF.Transparent)
                .Radius(button.Shape == StartShape.Circle ? height / 2 : skin.Control);
        }

        using (start)
        {
            StartLook? look = drawn ? (open ? button.Open : null) ?? button.Rest : null;
            bool hovered = shell.ForcesStartHover && !open;
            if (picture != null)
            {
                int third = button.Frames == 3 ? 1 : 0;
                Layer(StartButton.Frame(button.Picture!, picture, button.Frames, open ? third * 2 : hovered ? third : 0, width!.Value, height, scale));
                if (!open && !hovered && third == 1)
                {
                    Layer(StartButton.Frame(button.Picture!, picture, 3, 1, width.Value, height, scale)).ShowOnHover();
                }

                return;
            }

            if (look != null)
            {
                // Its width is only known once it is laid out, where the words decide it.
                float wide = width ?? Math.Max(32, _startWide);
                Layer(StartButton.Face((hovered ? button.Hover : null) ?? look, button.Shape, wide, height, Math.Max(skin.Control, 6), scale));
                if (!open && !hovered && button.Hover is { } over)
                {
                    Layer(StartButton.Face(over, button.Shape, wide, height, Math.Max(skin.Control, 6), scale)).ShowOnHover();
                }

                if (hovered)
                {
                    look = button.Hover ?? look;
                }
            }

            // The room round the words is inside this, so that the face behind reaches the button's edges.
            using Container words = Row().Gap(8).ItemsCenter().PadX(width != null ? 0 : drawn ? 14 : 8);
            ColorF ink = look?.Text ?? inks.Text;
            if (StartButton.Mark(button.Icon) is { } mark && (button.Shape != StartShape.Circle || button.Label == null))
            {
                Icon(mark).Size(Math.Min(button.IconSize, height - 6)).TextColor(button.IconColor ?? ink).Decorative();
            }

            if (button.Label is { } word)
            {
                float size = Math.Min(button.TextSize ?? theme.FontSize, height * 0.55f);
                using (Column().MinWidth(0).MaxWidth(button.Shape == StartShape.Circle ? height - 4 : 180))
                {
                    if (button.TextShadow is { } shadow)
                    {
                        Word(word, button, size, shadow).Absolute(1, 1).FillWidth().Disabled().Decorative();
                    }

                    Word(word, button, size, ink);
                }
            }
        }
    }

    private Element Word(string word, StartButton button, float size, ColorF ink)
    {
        Element text = Text(word).FontSize(size).Bold(button.Bold).Italic(button.Italic).TextColor(ink).Ellipsis();
        if (button.Font is { } font)
        {
            text.Font(font);
        }

        return text;
    }

    private Element Layer(ImageSource face) => Image(face).Absolute(0, 0).FillWidth().FillHeight().Fit(ImageFit.Fill).Decorative();
}
