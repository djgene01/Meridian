using CushtyUI.Hosting;
using Meridian.Native;

namespace Meridian.Ui;

public enum PanelSide
{
    Start,
    Centre,
    End,
}

/// <summary>A panel over the bar. It takes the keyboard as it opens, and closes when it loses it.</summary>
public abstract partial class PanelApp(Shell shell, PanelKind kind) : SkinnedApp
{
    /// <summary>The window, for the shell to place, raise and close.</summary>
    public AppWindow Own => Window;

    private const int Inside = 9001;
    private bool _had, _leaving;

    protected Shell Shell { get; } = shell;

    public PanelKind Kind { get; } = kind;

    public MonitorSpot Spot { get; set; } = null!;

    /// <summary>For a menu: the point of the screens it opens at, in place of over the bar.</summary>
    public POINT? OpensAt { get; init; }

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
        PanelKind.Pins => "Pinned apps",
        PanelKind.Music => "Music",
        PanelKind.Run => "Run",
        _ => "App menu",
    };

    protected virtual bool FitsContent => false;

    /// <summary>True while a dialog of the panel's own has the keyboard, which must not close it.</summary>
    protected bool IsAsking { get; set; }

    /// <summary>False for one that is a whole screen, not a window over it.</summary>
    protected virtual bool IsFramed => true;

    protected virtual string CaptionName => Name;

    /// <summary>False where a panel has its own heading in place of the title strip of a period theme.</summary>
    protected virtual bool IsCaptioned => true;

    /// <summary>What the frame and the title strip add to the window's height.</summary>
    public float Room(Skin skin) => IsCaptioned ? FrameRoom(skin) : EdgeWide(skin) * 2;

    protected override void Started(UiContext ui)
    {
        Shell.Opened(this);
        if (!ui.IsHeadless)
        {
            nint hwnd = Window.Native.Window;
            Surface.Adopt(hwnd, true, Kind == PanelKind.Overview ? Surface.Corner.Square : Shell.Skin.Corner);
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
        else if (_had && !_leaving && !IsAsking)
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

    protected override Command? TitleClose => LeaveNowCommand;

    protected override void Render()
    {
        Theme theme = Colors;
        Shortcut(Keys.Escape, LeaveNowCommand);
        if (IsFramed)
        {
            Frame(theme);
            if (IsCaptioned)
            {
                Caption(CaptionName);
            }

        }

        if (FitsContent)
        {
            // It scrolls only where the screen is lower than what is in it.
            using (Column().FillWidth().Grow().MinHeight(0).ScrollY())
            {
                using (Column(id: Inside).FillWidth().KeepSize().OnResize(FitCommand))
                {
                    Body();
                }
            }
        }
        else
        {
            Body();
        }

        if (IsFramed)
        {
            Rim();
        }
    }

    protected abstract void Body();

    /// <summary>Makes the window as high as what is in it, its lower edge staying over the bar.</summary>
    [Command]
    private void Fit()
    {
        float height = MathF.Ceiling(LaidOutBoundsOf(Inside).Height);
        if (Context.IsHeadless || height < 40)
        {
            return;
        }

        height += Room(Skin);

        nint hwnd = Window.Native.Window;
        Win.GetWindowRect(hwnd, out RECT now);
        int bottom = Spot.Bounds.Bottom - (int)((Shell.Skin.BarHeight + Shell.Skin.Under + Shell.Margin) * Spot.Scale);
        int high = Math.Min((int)(height * Spot.Scale), bottom - Spot.Bounds.Top - 8);
        if (now.Height != high)
        {
            int top = OpensAt is { } at ? Math.Max(Spot.Bounds.Top, Math.Min(at.Y, bottom - high)) : bottom - high;
            Win.SetWindowPos(hwnd, 0, now.Left, top, now.Width, high, Win.SwpNoZOrder | Win.SwpNoActivate);
        }
    }

    // ---- What the panels share -------------------------------------------------------------------------------------

    /// <summary>A small square button that is only its mark, with its name as the tooltip.</summary>
    protected Element MarkButton(VectorPath mark, string name, Command click, int id = 0, float size = 32, ColorF? ink = null,
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        Theme theme = Colors;
        Container button;
        using (button = Column(id: id == 0 ? 100_000 + line : id).Size(size).Center().Key(theme)
            .OnClick(click).KeepsFocus().Role(Role.Button).Label(name).Tooltip(name).RingsFocus())
        {
            Icon(mark).Size(18).TextColor(ink ?? theme.Text).Decorative();
        }

        return button;
    }
}

public abstract partial class PanelApp
{
    /// <summary>The ways to leave the computer, named, for a panel that has been asked for them.</summary>
    protected void PowerRow()
    {
        if (_asked is { } way)
        {
            Sure(way);
            return;
        }

        using (Row(label: "Power").FillWidth().Gap(8))
        {
            Way(Marks.Sleep, "Sleep", SleepCommand);
            Way(Marks.SignOut, "Sign out", AskCommand(Leaving.SignOut));
            Way(Marks.Restart, "Restart", AskCommand(Leaving.Restart));
            Way(Marks.Power, "Shut down", AskCommand(Leaving.ShutDown));
        }
    }

    private void Way(VectorPath mark, string name, Command go)
    {
        Theme theme = Colors;
        using (Column(id: name[1], label: name).Share().Height(60).Center().Gap(6).Tile(theme, false)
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

    protected enum Leaving { SignOut, Restart, ShutDown }

    private const int StayId = 90_001;
    private Leaving? _asked;

    /// <summary>These end what is open, so they are asked about; the keys start on staying.</summary>
    private void Sure(Leaving way)
    {
        (string question, string name) = way switch
        {
            Leaving.SignOut => ("Sign out now?", "Sign out"),
            Leaving.Restart => ("Restart the computer now?", "Restart"),
            _ => ("Shut the computer down now?", "Shut down"),
        };
        using (Column(label: question).FillWidth().Gap(4))
        {
            Text(question);
            Text("This closes your apps. Save your work first.").Small().Muted().Wrap();
            using (Row().FillWidth().PadTop(8).Gap(8).JustifyEnd())
            {
                Push("Cancel", StayCommand).Id(StayId);
                Button(name, GoCommand, ButtonKind.Destructive);
            }
        }
    }

    [Command]
    protected void Ask(Leaving way)
    {
        _asked = way;
        Focus(StayId);
    }

    [Command]
    protected void Stay() => _asked = null;

    [Command]
    private void Go()
    {
        switch (_asked)
        {
            case Leaving.SignOut:
                Shell.SignOut();
                break;
            case Leaving.Restart:
                Shell.Restart();
                break;
            case Leaving.ShutDown:
                Shell.ShutDown();
                break;
        }

        Shell.ClosePanel();
    }

    /// <summary>A line of a menu.</summary>
    protected void Act(Theme theme, int id, VectorPath mark, string name, Command act)
    {
        using (Row(id: id, label: name).FillWidth().Height(32).PadX(10).Gap(10).ItemsCenter().Key(theme)
            .OnClick(act).Role(Role.MenuItem).RingsFocus())
        {
            Icon(mark).Size(16).TextColor(theme.MutedText).Decorative();
            Text(name).Small().Ellipsis().MinWidth(0);
        }
    }

    protected void Gap(Theme theme, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) =>
        Box(id: 1000 + line).FillWidth().Height(1).Margin(new Edges(4, 6, 4, 6)).Fill(theme.Border).Decorative();
}
