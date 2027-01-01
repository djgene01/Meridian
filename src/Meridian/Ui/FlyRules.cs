namespace Meridian.Ui;

/// <summary>Where a submenu goes and when, with nothing of the toolkit or of Windows in it, so that both can be tried
/// with made-up screens and pointers.</summary>
public static class FlyRules
{
    /// <summary>The top left of a submenu, in pixels. It opens beside what it comes from, on the other side where it
    /// wouldn't fit, and goes on the way the one before it went so that it never covers the menu.</summary>
    public static (int Left, int Top, bool Leftwards) Place(int x, int y, int wide, int row, int flyWide, int flyHigh, int overlap,
        int screenLeft, int screenTop, int screenRight, int barTop, bool leftwards)
    {
        int right = x + wide - overlap, left = x - flyWide + overlap;
        bool fitsRight = right + flyWide <= screenRight, fitsLeft = left >= screenLeft;
        bool goLeft = leftwards ? fitsLeft || !fitsRight : !fitsRight;
        int at = Math.Max(screenLeft, Math.Min(goLeft ? left : right, screenRight - flyWide));
        int top = Math.Max(screenTop, Math.Min(y + row, barTop - flyHigh));
        return (at, top, goLeft);
    }

    // Room round the submenu's near corners, so that a way straight to its first or last row still counts.
    private const int Slack = 12;

    /// <summary>Whether a move goes towards a submenu: it ends inside the triangle between where it started and the
    /// submenu's near edge. All in pixels of the screens.</summary>
    public static bool Heading((float X, float Y) from, (float X, float Y) to, (int Left, int Top, int Wide, int High) sub)
    {
        float edge = from.X < sub.Left ? sub.Left : from.X > sub.Left + sub.Wide ? sub.Left + sub.Wide : float.NaN;
        // From over the submenu itself there is no way to it.
        if (float.IsNaN(edge))
        {
            return false;
        }

        float part = (to.X - from.X) / (edge - from.X);
        if (part <= 0)
        {
            return false;
        }

        part = Math.Min(part, 1);
        float high = from.Y + ((sub.Top - Slack - from.Y) * part), low = from.Y + ((sub.Top + sub.High + Slack - from.Y) * part);
        return to.Y >= high && to.Y <= low;
    }
}

/// <summary>The wait before the pointer's row opens or closes a submenu. A slanting way to a submenu crosses other rows:
/// each starts the wait anew, as does every move on towards the submenu, and arriving in it ends the wait.</summary>
public sealed class HoverWait
{
    public const double OpenAfter = 0.2, CloseAfter = 0.4;

    // A move shorter than this says nothing about where the pointer is going.
    private const float Step = 3;
    private (float X, float Y)? _from;
    private bool _closes;

    public (int Level, int Index)? Row { get; private set; }

    public double At { get; private set; } = double.PositiveInfinity;

    /// <summary>The pointer is on a row of a level; true when the wait is now for this row.</summary>
    /// <param name="open">The row's submenu is already open.</param>
    /// <param name="hasSub">The row has a submenu.</param>
    /// <param name="deeper">A submenu of this level is open.</param>
    public bool Point(int level, int index, bool open, bool hasSub, bool deeper, double now)
    {
        if (open || (!hasSub && !deeper))
        {
            // Nothing to wait for, and what another row was waiting for is left behind with it.
            Clear();
            return false;
        }

        if (Row == (level, index))
        {
            return false;
        }

        Row = (level, index);
        _closes = deeper;
        At = now + (deeper ? CloseAfter : OpenAfter);
        return true;
    }

    /// <summary>Where the pointer has got to. While it is on its way to the open submenu, what would close that
    /// submenu waits.</summary>
    public void Moved(float x, float y, (int Left, int Top, int Wide, int High)? sub, double now)
    {
        if (_from is { } from)
        {
            if (((x - from.X) * (x - from.X)) + ((y - from.Y) * (y - from.Y)) < Step * Step)
            {
                return;
            }

            if (Row != null && _closes && sub is { } open && FlyRules.Heading(from, (x, y), open))
            {
                At = now + CloseAfter;
            }
        }

        _from = (x, y);
    }

    public void Clear()
    {
        Row = null;
        At = double.PositiveInfinity;
    }
}
