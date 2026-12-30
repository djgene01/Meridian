using CushtyUI.Hosting;
using CushtyUI.Imaging;
using Meridian.Native;

namespace Meridian.Ui;

public enum PanelSide
{
    Start,
    Centre,
    End,
}

/// <summary>A panel over the bar. It takes the keyboard as it opens, and closes when it loses it.</summary>
public abstract partial class PanelApp(Shell shell, PanelKind kind) : App
{
    /// <summary>The window, for the shell to place, raise and close.</summary>
    public AppWindow Own => Window;

    private const int Frame = 9001;
    private bool _had, _leaving;

    protected Shell Shell { get; } = shell;

    public PanelKind Kind { get; } = kind;

    public MonitorSpot Spot { get; set; } = null!;

    public virtual PanelSide Side => PanelSide.End;

    public abstract float Width { get; }

    /// <summary>How high it opens; one that fits its content changes it from there.</summary>
    public abstract float Height { get; }

    /// <summary>The window's name, for screen readers.</summary>
    public string Name => Kind switch
    {
        PanelKind.Launcher => "Apps and search",
        PanelKind.Quick => "Quick settings",
        PanelKind.Day => "Calendar",
        PanelKind.Load => "Load",
        PanelKind.Tray => "App icons",
        PanelKind.Overview => "All windows",
        _ => "App menu",
    };

    protected virtual bool FitsContent => false;

    protected override void Started(UiContext ui)
    {
        Shell.Opened(this);
        if (!ui.IsHeadless)
        {
            nint hwnd = Window.Native.Window;
            Surface.Adopt(hwnd, true, Kind == PanelKind.Overview ? Surface.Corner.Square : Surface.Corner.Round);
            Services.WindowList.ForceForeground(hwnd);
        }
    }

    public override void OnWindowChanged(UiContext ui, WindowChanges changes)
    {
        if (ui.IsHeadless || (changes & WindowChanges.Active) == 0)
        {
            return;
        }

        if (Window.IsActive)
        {
            _had = true;
        }
        else if (_had && !_leaving)
        {
            Shell.ClosePanel();
        }
    }

    public override void OnClosed(UiContext ui) => Shell.Closed(this);

    /// <summary>Closes it, after whatever it shows on the way out.</summary>
    public virtual void Leave()
    {
        _leaving = true;
        if (Window.IsOpen)
        {
            Window.Close();
        }
    }

    [Command]
    protected void LeaveNow() => Shell.ClosePanel();

    protected override void Render()
    {
        Theme theme = Colors;
        Root.Fill(theme.Surface).Border(1, theme.Border).Radius(Look.Card);
        Shortcut(Keys.Escape, LeaveNowCommand);
        if (FitsContent)
        {
            // It scrolls only where the screen is lower than what is in it.
            using (Column().FillWidth().FillHeight().ScrollY())
            {
                using (Column(id: Frame).FillWidth().KeepSize().OnResize(FitCommand))
                {
                    Body();
                }
            }
        }
        else
        {
            Body();
        }
    }

    protected abstract void Body();

    /// <summary>Makes the window as high as what is in it, its lower edge staying over the bar.</summary>
    [Command]
    private void Fit()
    {
        float height = MathF.Ceiling(LaidOutBoundsOf(Frame).Height);
        if (Context.IsHeadless || height < 40)
        {
            return;
        }

        nint hwnd = Window.Native.Window;
        Win.GetWindowRect(hwnd, out RECT now);
        int bottom = Spot.Bounds.Bottom - (int)((Shell.BarHeight + 4 + Shell.Margin) * Spot.Scale);
        int high = Math.Min((int)(height * Spot.Scale), bottom - Spot.Bounds.Top - 8);
        if (now.Height != high)
        {
            Win.SetWindowPos(hwnd, 0, now.Left, bottom - high, now.Width, high, Win.SwpNoZOrder | Win.SwpNoActivate);
        }
    }

    // ---- What the panels share -------------------------------------------------------------------------------------

    /// <summary>A small square button that is only its mark, with its name as the tooltip.</summary>
    protected Element MarkButton(VectorPath mark, string name, Command click, int id = 0, float size = 32,
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        Theme theme = Colors;
        Container button;
        using (button = Column(id: id == 0 ? 100_000 + line : id).Size(size).Center().Radius(Look.Control)
            .HoverFill(theme.Hover).PressedFill(theme.Pressed)
            .OnClick(click).KeepsFocus().Role(Role.Button).Label(name).Tooltip(name).RingsFocus())
        {
            Icon(mark).Size(18).TextColor(theme.Text).Decorative();
        }

        return button;
    }

    protected void AppIcon(ImageSource? icon, float size)
    {
        if (icon != null)
        {
            Image(icon).Size(size).Fit(ImageFit.Contain).Decorative();
        }
        else
        {
            Icon(Marks.Window).Size(size).TextColor(Colors.MutedText).Decorative();
        }
    }
}

public abstract partial class PanelApp
{
    /// <summary>The ways to leave the computer, named, for a panel that has been asked for them.</summary>
    protected void PowerRow()
    {
        using (Row(label: "Power").FillWidth().Gap(8))
        {
            Way(Marks.Sleep, "Sleep", SleepCommand);
            Way(Marks.SignOut, "Sign out", SignOutCommand);
            Way(Marks.Restart, "Restart", RestartCommand);
            Way(Marks.Power, "Shut down", ShutDownCommand);
        }
    }

    private void Way(VectorPath mark, string name, Command go)
    {
        Theme theme = Colors;
        using (Column(id: name[1], label: name).Share().Height(60).Center().Gap(6).Radius(Look.Control)
            .Border(1, theme.Border).HoverFill(theme.Hover).PressedFill(theme.Pressed)
            .OnClick(go).Role(Role.Button).RingsFocus())
        {
            Icon(mark).Size(18).TextColor(theme.Text).Decorative();
            Text(name).Caption();
        }
    }

    [Command]
    private void Sleep()
    {
        Shell.ClosePanel();
        Shell.Sleep();
    }

    [Command]
    private void SignOut() => Shell.SignOut();

    [Command]
    private void Restart() => Shell.Restart();

    [Command]
    private void ShutDown() => Shell.ShutDown();
}
