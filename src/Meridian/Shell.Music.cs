using Meridian.Services;

namespace Meridian;

/// <summary>The music folder and Meridian's own playing of it, beside what other apps play.</summary>
public sealed partial class Shell
{
    private Library? _library;
    private Player? _player;
    private MediaState? _theirs, _own;

    /// <summary>A run off screen over a folder made for it: what the person plays is not even read.</summary>
    private static bool IsMusicTest => IsDry && Environment.GetEnvironmentVariable("MERIDIAN_MUSIC") is { Length: > 0 };

    /// <summary>Meridian's own while it plays; else another app's while that plays; else whichever there is, ours first.</summary>
    public MediaState? Playing => Choose(_own, _theirs);

    /// <summary>Which of the two is shown, when there is Meridian's own and another app's.</summary>
    public static MediaState? Choose(MediaState? own, MediaState? theirs) =>
        own is { IsPlaying: true } ? own : theirs is { IsPlaying: true } ? theirs : own ?? theirs;

    /// <summary>Whether what <see cref="Playing"/> shows is Meridian's own.</summary>
    public bool IsOwnMusic => _own != null && ReferenceEquals(Playing, _own);

    public void Send(MediaAct act)
    {
        if (!IsOwnMusic || _player == null)
        {
            Do(() => _media.Send(act).GetAwaiter().GetResult());
        }
        else if (act == MediaAct.Next)
        {
            _player.Next();
        }
        else if (act == MediaAct.Previous)
        {
            _player.Previous();
        }
        else
        {
            _player.PlayPause();
        }
    }

    /// <summary>The folder music is played from. A run off screen never looks in the person's own.</summary>
    public string MusicFolder => Environment.GetEnvironmentVariable("MERIDIAN_MUSIC") is { Length: > 0 } test && IsDry
        ? Path.GetFullPath(test)
        : Settings.MusicFolder
            ?? (IsDry ? Path.Combine(Settings.Folder, "Music") : Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));

    public Library Library => _library ??= new Library(() => OnUi(static () => { }, desks: false));

    /// <summary>Made on first use: there is no player until something of Meridian's is played.</summary>
    public Player Player => _player ??= new Player(act => OnUi(act, desks: false), TakeOwn, IsDry)
    {
        Volume = Settings.MusicVolume,
        Shuffle = Settings.MusicShuffle,
        Repeat = Settings.MusicRepeat,
    };

    public void ScanMusic()
    {
        if (!IsSample)
        {
            Library.Scan(MusicFolder);
        }
    }

    public void SetMusicFolder(string folder)
    {
        Settings.MusicFolder = folder;
        Save();
        ScanMusic();
    }

    public void SetMusicVolume(float volume)
    {
        // Written when the panel closes, not at every step of the slider.
        Settings.MusicVolume = volume;
        Player.Volume = volume;
    }

    public void SetShuffle(bool on)
    {
        Settings.MusicShuffle = on;
        Player.Shuffle = on;
        Save();
        TakeOwn();
    }

    public void SetRepeat(Repeat repeat)
    {
        Settings.MusicRepeat = repeat;
        Player.Repeat = repeat;
        Save();
        TakeOwn();
    }

    private void TakeOwn()
    {
        if (_player is { Current: { } song })
        {
            _own = new MediaState(song.Title, song.Artist, _player.IsPlaying, _player.CanNext, _player.CanPrevious, _player.Cover);
        }
        else
        {
            _own = null;
        }

        Refresh(desks: false);
    }

    private void CloseMusic()
    {
        _player?.Dispose();
        _player = null;
        _own = null;
    }

    private void TakeSampleMusic()
    {
        (string Folder, string Title, string Artist, int Seconds)[] songs =
        [
            ("", "Harbour Lights", "Marlow Quay", 214), ("Night Drive", "Slow Orbit", "The Longitudes", 247),
            ("Night Drive", "Sodium Glow", "The Longitudes", 198), ("Night Drive", "Last Exit North", "The Longitudes", 305),
            ("Field Recordings", "Rain on Canvas", "Iris Vantongeren", 412), ("Field Recordings", "Morning Ferry", "Iris Vantongeren", 176),
            ("Field Recordings", "Wind over the Pass", "", 0), ("Sketches", "Paper Kites", "Odile Marchetti and the Quiet Hours Ensemble", 263),
        ];
        Library.Show(@"C:\Atlas\Music", [.. songs.Select(song => new Song
        {
            Path = Path.Combine(@"C:\Atlas\Music", song.Folder, song.Title + ".mp3"),
            Folder = song.Folder,
            IsCloud = false,
            Title = song.Title,
            Artist = song.Artist,
            Seconds = song.Seconds,
        })]);
    }
}
