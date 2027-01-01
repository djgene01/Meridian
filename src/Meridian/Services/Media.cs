using System.Runtime.InteropServices;
using CushtyUI.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Meridian.Services;

public sealed record MediaState(string Title, string Artist, bool IsPlaying, bool CanNext, bool CanPrevious, ImageSource? Cover);

/// <summary>What is playing, in whichever app is playing it, and its transport buttons.</summary>
public sealed class Media
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _shown;
    private string _coverOf = "";
    private ImageSource? _cover;

    public async Task<MediaState?> Read()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            GlobalSystemMediaTransportControlsSession? session = _shown = Theirs(_manager);
            if (session == null)
            {
                return null;
            }

            var playback = session.GetPlaybackInfo();
            var about = await session.TryGetMediaPropertiesAsync();
            if (about == null || string.IsNullOrEmpty(about.Title))
            {
                return null;
            }

            string key = about.Title + "\n" + about.Artist;
            if (key != _coverOf || (_cover == null && about.Thumbnail != null))
            {
                (_cover, _coverOf) = (await ReadCover(about.Thumbnail), key);
            }

            return new MediaState(
                about.Title,
                about.Artist ?? "",
                playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playback.Controls.IsNextEnabled,
                playback.Controls.IsPreviousEnabled,
                _cover);
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    private static GlobalSystemMediaTransportControlsSession? Theirs(GlobalSystemMediaTransportControlsSessionManager manager) =>
        Another(
            manager.GetCurrentSession(),
            manager.GetSessions(),
            static session => session.SourceAppUserModelId,
            static session => session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);

    /// <summary>Which session is another app's to show. Meridian's own playing has a session too; it is read from the
    /// player itself, so it is passed over here: the current one when it is another's, else one of the others that
    /// plays, or the first of them.</summary>
    public static T? Another<T>(T? current, IReadOnlyList<T> all, Func<T, string> app, Func<T, bool> playing)
        where T : class
    {
        bool IsOwn(T session) => app(session).Contains("Meridian", StringComparison.OrdinalIgnoreCase);

        if (current != null && !IsOwn(current))
        {
            return current;
        }

        T? first = null;
        foreach (T session in all)
        {
            if (!IsOwn(session))
            {
                if (playing(session))
                {
                    return session;
                }

                first ??= session;
            }
        }

        return first;
    }

    private static async Task<ImageSource?> ReadCover(IRandomAccessStreamReference? reference)
    {
        if (reference == null)
        {
            return null;
        }

        using IRandomAccessStreamWithContentType stream = await reference.OpenReadAsync();
        if (stream.Size is 0 or > 8_000_000)
        {
            return null;
        }

        using var reader = new DataReader(stream.GetInputStreamAt(0));
        uint size = (uint)stream.Size;
        await reader.LoadAsync(size);
        byte[] bytes = new byte[size];
        reader.ReadBytes(bytes);
        return ImageSource.FromEncoded(bytes);
    }

    public async Task Send(MediaAct act)
    {
        try
        {
            GlobalSystemMediaTransportControlsSession? session = _shown;
            if (session != null)
            {
                _ = act switch
                {
                    MediaAct.Next => await session.TrySkipNextAsync(),
                    MediaAct.Previous => await session.TrySkipPreviousAsync(),
                    _ => await session.TryTogglePlayPauseAsync(),
                };
            }
        }
        catch (COMException)
        {
            // The player went away between the click and here.
        }
    }
}

public enum MediaAct
{
    PlayPause,
    Next,
    Previous,
}
