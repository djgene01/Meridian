namespace Meridian.Services;

/// <summary>What a key means while the Windows key is held.</summary>
public enum ShellKey
{
    None,
    Launcher,
    Overview,
    Desktop,
    Run,
}

/// <summary>Which of these the person has asked for.</summary>
public readonly record struct KeyChoices(bool Launcher, bool Overview, bool Desktop, bool Run);

/// <summary>What else is down as a key arrives.</summary>
public readonly record struct KeysHeld(bool Win, bool CtrlShiftOrAlt);

/// <summary>Whether to keep the key from Windows, what it asks for, and whether Start must be kept shut.</summary>
public readonly record struct KeyVerdict(bool Takes, ShellKey Asks = ShellKey.None, bool Masks = false);

/// <summary>The Windows key's shortcuts, apart from the hook that hears them so they can be tried with made-up keys.</summary>
public sealed class KeyRules
{
    private const uint KeyDown = 0x100, SysKeyDown = 0x104;
    private const uint WinLeft = 0x5B, WinRight = 0x5C, TabKey = 0x09;
    private bool _winDown, _alone, _swallowed, _runDown;

    public KeyVerdict Take(uint message, uint key, KeyChoices choices, Func<KeysHeld> held)
    {
        bool down = message is KeyDown or SysKeyDown;
        if (key is WinLeft or WinRight)
        {
            if (down)
            {
                if (!_winDown)
                {
                    (_winDown, _alone, _swallowed, _runDown) = (true, true, false, false);
                }

                return default;
            }

            bool opens = _winDown && _alone && choices.Launcher;
            bool masks = opens || _swallowed;
            _winDown = false;
            return new KeyVerdict(masks, opens ? ShellKey.Launcher : ShellKey.None, masks);
        }

        if (!_winDown)
        {
            return default;
        }

        KeysHeld now = held();
        // Its release was missed, as when the screen was locked with Win+L.
        if (!now.Win)
        {
            _winDown = false;
            return default;
        }

        _alone = false;
        if (key == TabKey && choices.Overview)
        {
            ShellKey asks = down && !_swallowed ? ShellKey.Overview : ShellKey.None;
            _swallowed = down || _swallowed;
            return new KeyVerdict(true, asks);
        }

        // Windows would show its own desktop, over the one that is drawn here.
        if (key == 'D' && choices.Desktop && !now.CtrlShiftOrAlt)
        {
            _swallowed = true;
            return new KeyVerdict(true, down ? ShellKey.Desktop : ShellKey.None);
        }

        // Windows would open its own Run. Held down, the key repeats: that is one press.
        if (key == 'R' && choices.Run && (!now.CtrlShiftOrAlt || _runDown))
        {
            ShellKey asks = down && !_runDown ? ShellKey.Run : ShellKey.None;
            _runDown = down;
            _swallowed = true;
            return new KeyVerdict(true, asks);
        }

        return default;
    }
}
