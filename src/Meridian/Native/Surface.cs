using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Meridian.Native;

/// <summary>Turns a borderless window into a shell surface: kept out of Alt+Tab and the taskbar, its corners
/// rounded by DWM, its backdrop kept live while another app has the keyboard.</summary>
public static unsafe class Surface
{
    private const nuint Id = 0x4D52;
    private const nuint NoActivate = 1, AtBottom = 2;

    /// <summary>Rounded by DWM, which also draws the shadow.</summary>
    public enum Corner
    {
        Square = 1,
        Round = 2,
        Small = 3,
    }

    public static void Adopt(nint hwnd, bool activates, Corner corner, bool atBottom = false)
    {
        long style = Win.GetWindowLong(hwnd, Win.GwlExStyle);
        style = (style & ~Win.ExAppWindow) | Win.ExToolWindow;
        if (!activates)
        {
            style |= Win.ExNoActivate;
        }

        Win.SetWindowLong(hwnd, Win.GwlExStyle, (nint)style);
        Shape(hwnd, corner);
        // No coloured edge from the accent: the surface draws its own line.
        uint none = 0xFFFFFFFE;
        Win.DwmSetWindowAttribute(hwnd, 34, &none, 4);
        Win.SetWindowSubclass(hwnd, &Proc, Id, (activates ? 0 : NoActivate) | (atBottom ? AtBottom : 0));
    }

    public static void Shape(nint hwnd, Corner corner)
    {
        int preference = (int)corner;
        Win.DwmSetWindowAttribute(hwnd, 33, &preference, 4);
    }

    public static void Border(nint hwnd, uint bgr) => Win.DwmSetWindowAttribute(hwnd, 34, &bgr, 4);

    [UnmanagedCallersOnly]
    private static nint Proc(nint hwnd, uint message, nint wParam, nint lParam, nuint id, nuint data)
    {
        switch (message)
        {
            case Win.WmNcActivate:
                // DWM shows a flat colour in place of the backdrop once a window is inactive; a bar always is.
                return Win.DefSubclassProc(hwnd, message, 1, lParam);
            case Win.WmMouseActivate when (data & NoActivate) != 0:
                return 3; // MA_NOACTIVATE
            case Win.WmWindowPosChanging when data != 0:
                var change = (WINDOWPOS*)lParam;
                if ((data & NoActivate) != 0)
                {
                    change->Flags |= Win.SwpNoActivate;
                }

                if ((data & AtBottom) != 0)
                {
                    // Under every other window, and never put away: it is the desktop.
                    change->After = 1;
                    change->Flags &= ~(uint)(Win.SwpNoZOrder | Win.SwpHide);
                }

                break;
        }

        return Win.DefSubclassProc(hwnd, message, wParam, lParam);
    }
}
