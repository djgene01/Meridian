using CushtyUI.Imaging;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>Quick settings: what plays, how loud and how bright, what is on, and the way out.</summary>
public sealed partial class QuickApp(Shell shell) : PanelApp(shell, PanelKind.Quick)
{
    private readonly SliderState _level = new(0, 1, 0, 0.01f);
    private readonly SliderState _bright = new(0, 1, 0, 0.01f);
    private readonly Dictionary<uint, SliderState> _sessions = [];
    private bool _soundOpen, _powerOpen;

    public override float Width => 372;

    public override float Height => 420;

    protected override bool FitsContent => true;

    protected override void Body()
    {
        Theme theme = Colors;
        using (Column().FillWidth().Pad(16).Gap(16))
        {
            if (Shell.Playing is { } playing)
            {
                Player(theme, playing);
                Divider();
            }

            Levels(theme);
            Switches(theme);
            Divider();
            Foot(theme);
            if (_powerOpen)
            {
                PowerRow();
            }
        }
    }

    private void Player(Theme theme, MediaState playing)
    {
        using (Row(label: "Now playing").FillWidth().Gap(12).ItemsCenter())
        {
            if (playing.Cover is { } cover)
            {
                Image(cover).Size(48).Fit(ImageFit.Cover).Radius(Look.Control).Decorative();
            }

            using (Column().Grow().MinWidth(0).Gap(2))
            {
                Text(playing.Title).Ellipsis();
                if (playing.Artist.Length > 0)
                {
                    Text(playing.Artist).Small().Muted().Ellipsis();
                }
            }

            using (Row().KeepSize())
            {
                MarkButton(Marks.Previous, "Previous", PreviousCommand).Disabled(!playing.CanPrevious);
                MarkButton(playing.IsPlaying ? Marks.Pause : Marks.Play, playing.IsPlaying ? "Pause" : "Play", PlayCommand);
                MarkButton(Marks.Next, "Next", NextCommand).Disabled(!playing.CanNext);
            }
        }
    }

    [Command]
    private void Previous() => Shell.Send(MediaAct.Previous);

    [Command]
    private void Play() => Shell.Send(MediaAct.PlayPause);

    [Command]
    private void Next() => Shell.Send(MediaAct.Next);

    private void Levels(Theme theme)
    {
        AudioState sound = Shell.Sound;
        using (Column().FillWidth().Gap(8))
        {
            if (sound.HasDevice)
            {
                if (!_level.Held)
                {
                    _level.Set(sound.Level);
                }

                using (Row().FillWidth().Gap(8).ItemsCenter())
                {
                    MarkButton(
                        sound.Muted ? Marks.Silent : sound.Level < 0.5f ? Marks.Quiet : Marks.Loud,
                        sound.Muted ? "Turn sound on" : "Mute", MuteCommand);
                    Slider(_level, LevelCommand).Grow().Label("Volume").Opacity(sound.Muted ? 0.45f : 1);
                    if (sound.Muted)
                    {
                        Text("Muted").Small().Muted().MinWidth(44).TextAlign(TextAlign.End);
                    }
                    else
                    {
                        Text($"{sound.Level * 100:0}").Font(Look.Figures).FontSize(16).MinWidth(44).TextAlign(TextAlign.End);
                    }

                    MarkButton(_soundOpen ? Marks.Up : Marks.Down, "Outputs and apps", OpenSoundCommand).Expanded(_soundOpen);
                }

                if (_soundOpen)
                {
                    Outputs(theme, sound);
                }
            }
            else
            {
                using (Row().Gap(12).PadX(7).ItemsCenter())
                {
                    Icon(Marks.Silent).Size(18).TextColor(theme.MutedText).Decorative();
                    Text("No sound output. Connect speakers or headphones.").Small().Muted();
                }
            }

            if (Shell.Brightness is { } bright)
            {
                if (!_bright.Held)
                {
                    _bright.Set(bright);
                }

                using (Row().FillWidth().Gap(8).ItemsCenter())
                {
                    using (Column().Size(32).Center().Decorative())
                    {
                        Icon(Marks.Bright).Size(18).TextColor(theme.Text);
                    }

                    Slider(_bright, BrightCommand).Grow().Label("Brightness");
                    Text($"{bright * 100:0}").Font(Look.Figures).FontSize(16).MinWidth(44).TextAlign(TextAlign.End);
                    Box().Size(32).Decorative();
                }
            }
        }
    }

    private void Outputs(Theme theme, AudioState sound)
    {
        using (Column().FillWidth().Pad(new Edges(40, 0, 0, 4)).Gap(2))
        {
            using (RadioGroup(label: "Output").FillWidth().Gap(2))
            {
                for (int i = 0; i < sound.Devices.Count; i++)
                {
                    AudioDevice device = sound.Devices[i];
                    bool used = device.Id == sound.DeviceId;
                    using (Row(id: 100 + i, label: device.Name).FillWidth().Height(32).PadX(8).Gap(8).ItemsCenter().Radius(Look.Control)
                        .HoverFill(theme.Hover).PressedFill(theme.Pressed)
                        .OnClick(DeviceCommand(i)).Role(Role.RadioButton, used).RingsFocus())
                    {
                        Text(device.Name).Small().TextColor(used ? theme.Text : theme.MutedText).Ellipsis().Grow().MinWidth(0);
                        if (used)
                        {
                            Icon(Marks.Check).Size(16).TextColor(theme.Accent).Decorative();
                        }
                    }
                }
            }

            foreach (AudioSession session in sound.Sessions)
            {
                if (!_sessions.TryGetValue(session.Process, out SliderState? state))
                {
                    _sessions[session.Process] = state = new SliderState(0, 1, 0, 0.01f);
                }

                if (!state.Held)
                {
                    state.Set(session.Level);
                }

                using (Row(id: 10_000 + (long)session.Process).FillWidth().PadX(8).Gap(12).Height(32).ItemsCenter())
                {
                    Text(session.Name).Small().Ellipsis().Width(96);
                    Slider(state, SessionCommand(session.Process)).Grow().Label(session.Name);
                }
            }
        }
    }

    [Command]
    private void Mute() => Shell.SetMuted(!Shell.Sound.Muted);

    [Command]
    private void Level() => Shell.SetLevel(_level.Value);

    [Command]
    private void Bright() => Shell.SetBrightness(_bright.Value);

    [Command]
    private void OpenSound() => _soundOpen = !_soundOpen;

    [Command]
    private void Device(int at)
    {
        if (at < Shell.Sound.Devices.Count)
        {
            Shell.SetDevice(Shell.Sound.Devices[at].Id);
        }
    }

    [Command]
    private void Session(uint process)
    {
        if (_sessions.TryGetValue(process, out SliderState? state))
        {
            Shell.SetSession(process, state.Value);
        }
    }

    // ---- What is on ------------------------------------------------------------------------------------------------

    private void Switches(Theme theme)
    {
        RadioStates radios = Shell.Radios;
        NetworkState network = Shell.Network;
        using (Grid(label: "Switches").FillWidth().Columns(2).Gap(8))
        {
            if (radios.Wifi is { } wifi)
            {
                Tile(theme, 1, Marks.Wifi[3], "Wi-Fi", wifi ? network is { IsConnected: true, IsWireless: true } ? network.Name : "Not connected" : "Off", wifi, WifiCommand);
            }

            if (radios.Bluetooth is { } blue)
            {
                Tile(theme, 2, Marks.Bluetooth, "Bluetooth", blue ? "On" : "Off", blue, BluetoothCommand);
            }

            if (Shell.Sound.HasMicrophone)
            {
                bool heard = !Shell.Sound.MicrophoneMuted;
                Tile(theme, 3, heard ? Marks.Microphone : Marks.MicrophoneOff, "Microphone", heard ? "On" : "Muted", heard, MicrophoneCommand);
            }

            Tile(theme, 4, Marks.Dark, "Dark mode", Shell.IsDarkMode ? "On" : "Off", Shell.IsDarkMode, DarkCommand);
            Tile(theme, 5, Marks.Awake, "Keep awake", Shell.IsAwake ? "Until you turn it off" : "Off", Shell.IsAwake, AwakeCommand,
                // The last of an odd number has the row to itself.
                (radios.Wifi != null) ^ (radios.Bluetooth != null) ^ Shell.Sound.HasMicrophone ? 2 : 1);
        }
    }

    private void Tile(Theme theme, int id, VectorPath mark, string name, string state, bool on, Command toggle, int span = 1)
    {
        using (Row(id: id, label: name).FillWidth().Height(52).PadX(12).Gap(12).ItemsCenter().Radius(Look.Control)
            .Fill(on ? theme.RaisedSurface : ColorF.Transparent).Border(1, on ? theme.RaisedSurface : theme.Border)
            .HoverFill(theme.RaisedSurface).PressedFill(theme.Pressed)
            .CellSpan(span).OnClick(toggle).Role(Role.Switch, on).Description(state).RingsFocus())
        {
            Icon(mark).Size(20).TextColor(on ? theme.Accent : theme.MutedText).Decorative();
            using (Column().Grow().MinWidth(0))
            {
                Text(name).Small().Ellipsis();
                Text(state).Caption().Muted().Ellipsis();
            }
        }
    }

    [Command]
    private void Wifi() => Shell.SetRadio(global::Windows.Devices.Radios.RadioKind.WiFi, Shell.Radios.Wifi != true);

    [Command]
    private void Bluetooth() => Shell.SetRadio(global::Windows.Devices.Radios.RadioKind.Bluetooth, Shell.Radios.Bluetooth != true);

    [Command]
    private void Microphone() => Shell.SetMicrophoneMuted(!Shell.Sound.MicrophoneMuted);

    [Command]
    private void Dark() => Shell.SetDarkMode(!Shell.IsDarkMode);

    [Command]
    private void Awake() => Shell.SetAwake(!Shell.IsAwake);

    private void Foot(Theme theme)
    {
        using (Row().FillWidth().Gap(4).ItemsCenter())
        {
            BatteryState battery = Shell.Battery;
            using (Column().Grow().MinWidth(0))
            {
                if (battery.HasBattery)
                {
                    Text($"Battery {battery.Level * 100:0}%").Small();
                    if (battery.IsCharging)
                    {
                        Text(battery.Level > 0.995f ? "Full, plugged in" : "Charging").Caption().Muted();
                    }
                    else if (battery.MinutesLeft > 0)
                    {
                        Text($"{battery.MinutesLeft / 60} h {battery.MinutesLeft % 60} min left").Caption().Muted();
                    }
                }
                else
                {
                    Text(Shell.Network.IsConnected ? Shell.Network.Name : "Not connected").Small().Muted().Ellipsis();
                }
            }

            MarkButton(Marks.Sliders, "Meridian settings", SettingsCommand);
            MarkButton(Marks.Lock, "Lock", LockCommand);
            MarkButton(Marks.Power, "Power", PowerCommand).Expanded(_powerOpen);
        }
    }

    [Command]
    private void Settings() => Shell.OpenSettings();

    [Command]
    private void Lock()
    {
        Shell.ClosePanel();
        Shell.Lock();
    }

    [Command]
    private void Power() => _powerOpen = !_powerOpen;
}
