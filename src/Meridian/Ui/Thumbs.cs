using Meridian.Native;

namespace Meridian.Ui;

/// <summary>Live pictures of other windows, drawn by Windows itself over a window of the shell's.</summary>
public sealed class Thumbs : IDisposable
{
    private readonly Dictionary<nint, (nint Thumb, RECT At, bool Seen)> _shown = [];

    /// <summary>The window's own size, for its proportions; 16 by 10 where Windows doesn't say.</summary>
    public static (float Width, float Height) SizeOf(nint destination, nint source)
    {
        if (destination != 0 && Win.DwmRegisterThumbnail(destination, source, out nint thumb) == 0)
        {
            int read = Win.DwmQueryThumbnailSourceSize(thumb, out SIZE size);
            Win.DwmUnregisterThumbnail(thumb);
            if (read == 0 && size.Width > 0 && size.Height > 0)
            {
                return (size.Width, size.Height);
            }
        }

        return (16, 10);
    }

    public void Begin()
    {
        foreach (nint source in _shown.Keys)
        {
            _shown[source] = _shown[source] with { Seen = false };
        }
    }

    /// <summary>Shows a window in a rectangle of the destination, in its pixels.</summary>
    public void Show(nint destination, nint source, float x, float y, float width, float height, float scale)
    {
        var at = new RECT
        {
            Left = (int)MathF.Round(x * scale),
            Top = (int)MathF.Round(y * scale),
            Right = (int)MathF.Round((x + width) * scale),
            Bottom = (int)MathF.Round((y + height) * scale),
        };
        if (!_shown.TryGetValue(source, out (nint Thumb, RECT At, bool Seen) shown))
        {
            if (Win.DwmRegisterThumbnail(destination, source, out nint made) != 0)
            {
                return;
            }

            shown = (made, default, true);
        }

        if (!shown.At.Equals(at))
        {
            // Where it goes, how opaque, and that it shows.
            var how = new THUMBNAIL { Flags = 1 | 4 | 8, Destination = at, Opacity = 255, Visible = 1 };
            Win.DwmUpdateThumbnailProperties(shown.Thumb, in how);
        }

        _shown[source] = (shown.Thumb, at, true);
    }

    public void End()
    {
        foreach ((nint source, (nint thumb, _, bool seen)) in _shown.ToArray())
        {
            if (!seen)
            {
                Win.DwmUnregisterThumbnail(thumb);
                _shown.Remove(source);
            }
        }
    }

    public void Dispose()
    {
        Begin();
        End();
    }
}
