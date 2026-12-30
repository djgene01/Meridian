using CushtyUI.Imaging;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The icons that running apps put by the clock, with their names.</summary>
public sealed partial class TrayApp(Shell shell) : PanelApp(shell, PanelKind.Tray)
{
    public override PanelSide Side => PanelSide.Centre;

    public override float Width => 280;

    public override float Height => 60 + Math.Min(12, Shell.TrayIcons.Count) * 36;

    protected override bool FitsContent => true;

    protected override void Body()
    {
        Theme theme = Colors;
        using (Column(label: "Icons of running apps").FillWidth().Pad(8).Gap(2))
        {
            if (Shell.TrayIcons.Count == 0)
            {
                Text("No app has an icon here now.").Small().Muted().Pad(8);
            }

            foreach (TrayIcon icon in Shell.TrayIcons)
            {
                using (Row(id: icon.Key).FillWidth().Height(36).PadX(8).Gap(12).ItemsCenter().Radius(Look.Control).KeepSize()
                    .HoverFill(theme.Hover).PressedFill(theme.Pressed)
                    .OnClick(PressCommand(icon.Key)).OnDoubleClick(TwiceCommand(icon.Key)).OnContextMenu(MenuCommand(icon.Key))
                    .Role(Role.Button).RingsFocus())
                {
                    if (icon.Icon is { } picture)
                    {
                        Image(picture).Size(18).Fit(ImageFit.Contain).Decorative();
                    }

                    if (icon.Tip.Length > 0)
                    {
                        Text(icon.Tip).Small().Ellipsis().Grow().MinWidth(0);
                    }
                    else
                    {
                        Text("Unnamed").Small().Muted().Grow();
                    }
                }
            }
        }
    }

    private TrayIcon? Of(long key)
    {
        foreach (TrayIcon icon in Shell.TrayIcons)
        {
            if (icon.Key == key)
            {
                return icon;
            }
        }

        return null;
    }

    [Command]
    private void Press(long key)
    {
        if (Of(key) is { } icon)
        {
            Shell.Click(icon, false, false);
        }
    }

    [Command]
    private void Twice(long key)
    {
        if (Of(key) is { } icon)
        {
            Shell.Click(icon, false, true);
        }
    }

    [Command]
    private void Menu(long key)
    {
        if (Of(key) is { } icon)
        {
            Shell.Click(icon, true, false);
        }
    }
}
