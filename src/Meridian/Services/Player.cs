using System.Runtime.InteropServices;
using CushtyUI.Imaging;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;

namespace Meridian.Services;

public enum Repeat
{
    Off,
    All,
    One,
}

/// <summary>Meridian's own playing of a queue of songs. Everything here is called, and changes, on the thread that
/// <paramref name="post"/> hands to; what Windows says from its own threads is handed there first.</summary>
public sealed class Player(Action<Action> post, Action changed, bool quiet) : IDisposable
{
    private const int MostFailures = 3;

    private MediaPlayer? _player;
    private Task<MediaPlayer>? _making;
    private bool _gone;
    private MediaSource? _source;
    private Song[] _queue = [];
    private int[] _order = [];
    private int _at, _turn, _failures, _heard;
    private bool _wantsPlay, _shuffle;
    private ImageSource? _cover;

    public Song? Current => _order.Length > 0 ? _queue[_order[_at]] : null;

    public bool IsPlaying => _wantsPlay && Current != null;

    public ImageSource? Cover => _cover;

    /// <summary>What went wrong last, in a sentence; it stays beside the song gone on to, until that one ends or
    /// another is chosen.</summary>
    public string Trouble { get; private set; } = "";

    public Repeat Repeat { get; set; }

    public bool Shuffle
    {
        get => _shuffle;
        set
        {
            if (_shuffle != value)
            {
                _shuffle = value;
                if (_order.Length > 0)
                {
                    Order(_order[_at]);
                }
            }
        }
    }

    public float Volume
    {
        get;
        set
        {
            field = Math.Clamp(value, 0, 1);
            if (_player != null)
            {
                _player.Volume = field;
            }
        }
    } = 1;

    public bool CanNext => Current != null && (_at + 1 < _order.Length || Repeat == Repeat.All);

    public bool CanPrevious => Current != null;

    public TimeSpan Position => _player?.PlaybackSession.Position ?? TimeSpan.Zero;

    public TimeSpan Length
    {
        get
        {
            TimeSpan told = _player?.PlaybackSession.NaturalDuration ?? TimeSpan.Zero;
            return told > TimeSpan.Zero ? told : TimeSpan.FromSeconds(Current?.Seconds ?? 0);
        }
    }

    /// <summary>Plays one song of a list, and after it the rest of the list.</summary>
    public void Play(Song[] queue, int at)
    {
        if (at < 0 || at >= queue.Length)
        {
            return;
        }

        _queue = queue;
        _failures = 0;
        Trouble = "";
        Order(at);
        Open();
    }

    public void PlayPause()
    {
        if (_player == null || Current == null)
        {
            return;
        }

        if (_source == null)
        {
            // It stopped after failures: try the song again.
            _failures = 0;
            Open();
            return;
        }

        _wantsPlay = !_wantsPlay;
        if (_wantsPlay)
        {
            _player.Play();
        }
        else
        {
            _player.Pause();
        }

        changed();
    }

    public void Next()
    {
        if (CanNext)
        {
            _failures = 0;
            Trouble = "";
            _at = (_at + 1) % _order.Length;
            Open(_wantsPlay);
        }
    }

    /// <summary>To the start of this song, or to the one before when it has only just begun.</summary>
    public void Previous()
    {
        if (Current == null)
        {
            return;
        }

        _failures = 0;
        Trouble = "";
        if (Position > TimeSpan.FromSeconds(3) || (_at == 0 && Repeat != Repeat.All))
        {
            Seek(TimeSpan.Zero);
            return;
        }

        _at = (_at + _order.Length - 1) % _order.Length;
        Open(_wantsPlay);
    }

    public void Seek(TimeSpan to)
    {
        if (_player != null && _source != null)
        {
            _player.PlaybackSession.Position = to;
            changed();
        }
    }

    // The chosen song first when shuffled, so that all of the others come after it.
    private void Order(int first)
    {
        _order = new int[_queue.Length];
        for (int i = 0; i < _order.Length; i++)
        {
            _order[i] = i;
        }

        _at = first;
        if (_shuffle)
        {
            Random.Shared.Shuffle(_order);
            int found = Array.IndexOf(_order, first);
            (_order[0], _order[found]) = (_order[found], _order[0]);
            _at = 0;
        }
    }

    private MediaPlayer Make()
    {
        var player = new MediaPlayer { AutoPlay = false, AudioCategory = MediaPlayerAudioCategory.Media, Volume = Volume };
        // A run off screen makes no sound, and leaves the media keys to whatever the person is playing.
        player.IsMuted = quiet;
        MediaPlaybackCommandManager keys = player.CommandManager;
        keys.IsEnabled = !quiet || Environment.GetEnvironmentVariable("MERIDIAN_TEST_SESSION") is "1";
        // One song is loaded at a time, so Windows is told that there are others either side.
        keys.NextBehavior.EnablingRule = MediaCommandEnablingRule.Always;
        keys.PreviousBehavior.EnablingRule = MediaCommandEnablingRule.Always;
        keys.NextReceived += (_, e) =>
        {
            e.Handled = true;
            post(Next);
        };
        keys.PreviousReceived += (_, e) =>
        {
            e.Handled = true;
            post(Previous);
        };
        player.MediaEnded += (sender, _) =>
        {
            int turn = _turn;
            post(() => Ended(turn));
        };
        player.MediaOpened += (_, _) =>
        {
            int turn = _turn;
            post(() => Opened(turn));
        };
        player.MediaFailed += (_, _) =>
        {
            int turn = _turn;
            post(() => Failed(turn));
        };
        // Windows pauses of its own accord, when headphones are pulled out. A pause counts only once the song has been
        // heard: one that is being loaded passes through Paused too.
        player.PlaybackSession.PlaybackStateChanged += (session, _) => post(() =>
        {
            // As it is now, not as it was when Windows said so: an older song's change may arrive late.
            MediaPlaybackState state = session.PlaybackState;
            if (state == MediaPlaybackState.Playing)
            {
                (_heard, _wantsPlay) = (_turn, true);
            }
            else if (state == MediaPlaybackState.Paused && _heard == _turn)
            {
                _wantsPlay = false;
            }

            changed();
        });
        return player;
    }

    private async void Open(bool play = true)
    {
        int turn = ++_turn;
        Song song = Current!;
        _wantsPlay = play;
        _cover = null;
        try
        {
            Drop();
            changed();
            if (!File.Exists(song.Path))
            {
                Failed(turn);
                return;
            }

            // Made away from the caller's thread: a player made on a window's thread says nothing, the end of a song
            // included, until that thread next takes its messages.
            MediaPlayer made = await (_making ??= Task.Run(Make));
            StorageFile file = await StorageFile.GetFileFromPathAsync(song.Path);
            post(() =>
            {
                if (_gone)
                {
                    made.Dispose();
                    return;
                }

                if (_player == null)
                {
                    _player = made;
                    made.Volume = Volume;
                }

                Load(turn, song, file);
            });
        }
        catch (Exception error)
        {
            Log.Write("Music", error);
            post(() => Failed(turn));
        }
    }

    private void Load(int turn, Song song, StorageFile file)
    {
        if (turn != _turn || _player == null)
        {
            return;
        }

        try
        {
            _source = MediaSource.CreateFromStorageFile(file);
            var item = new MediaPlaybackItem(_source);
            MediaItemDisplayProperties shown = item.GetDisplayProperties();
            shown.Type = MediaPlaybackType.Music;
            shown.MusicProperties.Title = song.Title;
            shown.MusicProperties.Artist = song.Artist;
            item.ApplyDisplayProperties(shown);
            _player.Source = item;
            if (_wantsPlay)
            {
                _player.Play();
            }

            changed();
            ReadCover(turn, file);
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or ArgumentException)
        {
            Failed(turn);
        }
    }

    private async void ReadCover(int turn, StorageFile file)
    {
        try
        {
            using StorageItemThumbnail? art = await file.GetThumbnailAsync(ThumbnailMode.MusicView, 192);
            // Without art of its own a song is given the icon of its kind, which is no cover.
            if (art == null || art.Type != ThumbnailType.Image || art.Size is 0 or > 8_000_000)
            {
                return;
            }

            using var reader = new DataReader(art.GetInputStreamAt(0));
            uint size = (uint)art.Size;
            await reader.LoadAsync(size);
            byte[] bytes = new byte[size];
            reader.ReadBytes(bytes);
            ImageSource cover = ImageSource.FromEncoded(bytes);
            post(() =>
            {
                if (turn == _turn)
                {
                    _cover = cover;
                    changed();
                }
            });
        }
        catch (Exception error)
        {
            Log.Write("Music", error);
        }
    }

    private void Opened(int turn)
    {
        if (turn == _turn)
        {
            _failures = 0;
            changed();
        }
    }

    private void Ended(int turn)
    {
        if (turn != _turn || _player == null)
        {
            return;
        }

        Trouble = "";
        if (Repeat == Repeat.One)
        {
            _wantsPlay = true;
            _player.PlaybackSession.Position = TimeSpan.Zero;
            _player.Play();
        }
        else if (CanNext)
        {
            _at = (_at + 1) % _order.Length;
            Open();
        }
        else
        {
            _wantsPlay = false;
            _player.Pause();
            _player.PlaybackSession.Position = TimeSpan.Zero;
            changed();
        }
    }

    private void Failed(int turn)
    {
        if (turn != _turn || Current is not { } song)
        {
            return;
        }

        string name = Path.GetFileName(song.Path);
        Trouble = File.Exists(song.Path) ? $"Windows couldn't play {name}." : $"{name} isn't there any more.";
        Drop();
        // Not round and round a list none of which plays.
        if (++_failures < Math.Min(MostFailures, _order.Length) && CanNext)
        {
            _at = (_at + 1) % _order.Length;
            Open(_wantsPlay);
            return;
        }

        _turn++;
        _wantsPlay = false;
        changed();
    }

    private void Drop()
    {
        if (_player != null)
        {
            _player.Pause();
            _player.Source = null;
        }

        _source?.Dispose();
        _source = null;
    }

    public void Dispose()
    {
        _gone = true;
        _turn++;
        Drop();
        _player?.Dispose();
        _player = null;
        _order = [];
        _wantsPlay = false;
    }
}
