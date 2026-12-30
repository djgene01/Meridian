using CushtyUI.Hosting;
using Meridian.Native;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The widgets over the icons: held anywhere that isn't a control, or moved with Ctrl and the arrows.</summary>
public sealed partial class DeskApp
{
    private const long FirstWidget = 100_000_000;
    private bool _lifts;

    protected override void Changed(Widget widget) => shell.WidgetChanged(widget);

    protected override void AskAgain(Widget widget) => shell.RefreshWidget(widget);

    private void Widgets(Theme theme)
    {
        (Widget Widget, int X, int Y)? held = shell.WidgetDrag;
        foreach (Widget widget in shell.Widgets)
        {
            bool isHeld = held?.Widget == widget;
            if (widget.Spot?.Device != Spot.Device && !isHeld)
            {
                continue;
            }

            (float wide, float high) = shell.SizeOf(widget);
            float x = widget.X, y = widget.Y;
            if (held is { } drag && isHeld)
            {
                x = (drag.X - Spot.Bounds.Left) / Spot.Scale;
                y = (drag.Y - Spot.Bounds.Top) / Spot.Scale;
                if (widget.Spot?.Device != Spot.Device)
                {
                    // On its way over: the card itself stays with the screen it is held on until it is let go.
                    if (x > -wide && y > -high && x < Context.Width && y < Context.Height)
                    {
                        Box(id: FirstWidget - 1).Absolute(x, y).Size(wide, high).Fill(theme.Surface).Border(1, theme.Accent).Radius(Skin.Card).HitTest(false).Decorative();
                    }

                    continue;
                }
            }

            using (Card(FirstWidget + widget.Number, widget, wide, high).Absolute(x, y).Focusable().OnDrag(widget.Lift, LiftedCommand(widget)).OnContextMenu(WidgetAskedCommand(widget))
                .Description("Ctrl and the arrow keys move it")
                .OnKey(Keys.Left, KeyModifiers.Ctrl, ToLeftCommand(widget)).OnKey(Keys.Right, KeyModifiers.Ctrl, ToRightCommand(widget))
                .OnKey(Keys.Up, KeyModifiers.Ctrl, ToTopCommand(widget)).OnKey(Keys.Down, KeyModifiers.Ctrl, ToFootCommand(widget)))
            {
                Inside(widget, wide);
            }
        }
    }

    [Command]
    private void Lifted(Widget widget)
    {
        CushtyUI.PointerDrag drag = widget.Lift;
        switch (drag.Phase)
        {
            case DragPhase.Down:
                _lifts = false;
                shell.ClosePanel();
                break;
            case DragPhase.Move:
                _lifts |= Math.Abs(drag.Travel.X) + Math.Abs(drag.Travel.Y) > Slack;
                if (_lifts)
                {
                    shell.DragWidget(widget, (int)(drag.Travel.X * Spot.Scale), (int)(drag.Travel.Y * Spot.Scale));
                }

                break;
            default:
                if (_lifts)
                {
                    shell.DropWidget(drag.Cancelled ? null : (
                        Spot.Bounds.Left + (int)(drag.WindowPoint.X * Spot.Scale), Spot.Bounds.Top + (int)(drag.WindowPoint.Y * Spot.Scale)));
                }

                _lifts = false;
                break;
        }
    }

    [Command]
    private void ToLeft(Widget widget) => shell.NudgeWidget(widget, -16, 0);

    [Command]
    private void ToRight(Widget widget) => shell.NudgeWidget(widget, 16, 0);

    [Command]
    private void ToTop(Widget widget) => shell.NudgeWidget(widget, 0, -16);

    [Command]
    private void ToFoot(Widget widget) => shell.NudgeWidget(widget, 0, 16);

    [Command]
    private void WidgetAsked(Widget widget)
    {
        System.Numerics.Vector2 at = ContextPoint;
        shell.OpenWidgetMenu(new WidgetMenuApp(shell, widget)
        {
            OpensAt = new POINT { X = Spot.Bounds.Left + (int)(at.X * Spot.Scale), Y = Spot.Bounds.Top + (int)(at.Y * Spot.Scale) },
        }, Spot);
    }
}

/// <summary>What can be done with a widget.</summary>
public sealed partial class WidgetMenuApp(Shell shell, Widget widget) : PanelApp(shell, PanelKind.Menu)
{
    public override PanelSide Side => PanelSide.Centre;

    public override float Width => 264 * Math.Max(1, Shell.TextScale);

    public override float Height => 90 + (32 * (Shell.DeskScreens.Length - 1)) + (widget.Sources.Length > 0 ? 32 : 0);

    protected override bool FitsContent => true;

    protected override string CaptionName => widget.Name;

    protected override void Body()
    {
        Theme theme = Colors;
        using (Column(label: CaptionName).FillWidth().Pad(6))
        {
            if (widget.Sources.Length > 0)
            {
                Act(theme, 1, Marks.Restart, "Refresh", RefreshCommand);
            }

            MonitorSpot[] screens = Shell.DeskScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                if (screens[i].Device != widget.Spot?.Device)
                {
                    Act(theme, 10 + i, Marks.Desktop, $"Move to screen {i + 1}", MoveCommand(i));
                }
            }

            Act(theme, 2, Marks.Sliders, "Widgets and agents", SettingsCommand);
            Gap(theme);
            Act(theme, 3, Marks.Bin, "Remove", RemoveCommand);
        }
    }

    [Command]
    private void Refresh()
    {
        Shell.ClosePanel();
        Shell.RefreshWidget(widget);
    }

    [Command]
    private void Move(int screen)
    {
        Shell.ClosePanel();
        Shell.SendWidget(widget, screen);
    }

    [Command]
    private void Settings()
    {
        Shell.ClosePanel();
        Shell.OpenAgents();
    }

    [Command]
    private void Remove()
    {
        Shell.ClosePanel();
        Shell.RemoveWidget(widget.Id);
    }
}
