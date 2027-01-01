using CushtyUI.Imaging;
using Meridian.Services;
using Meridian.Ui;

namespace Meridian;

/// <summary>The summary of the Load panel: taken when it is asked for, then left as it is.</summary>
public sealed partial class Shell
{
    private const int TopApps = 20;

    // Set while one is being taken: there is only ever one.
    private CancellationTokenSource? _taking;

    public Snapshot? Summary { get; private set; }

    public bool IsTakingSummary => _taking != null;

    public bool SummaryFailed { get; private set; }

    public void TakeSummary()
    {
        if (_taking != null || OpenKind != PanelKind.Load)
        {
            return;
        }

        var stop = new CancellationTokenSource();
        _taking = stop;
        SummaryFailed = false;
        _ = Task.Run(async () =>
        {
            Snapshot? taken = null;
            try
            {
                taken = IsSample ? await SampleSummary(stop.Token) : await _vitals.TakeSnapshot(TopApps, stop.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception error)
            {
                Log.Write("Summary", error);
            }

            OnUi(() =>
            {
                // The panel may have closed, and another been opened, since this was asked for.
                if (_taking == stop)
                {
                    _taking = null;
                    Summary = taken ?? Summary;
                    SummaryFailed = taken == null;
                }
            }, desks: false);
        });
    }

    private void DropSummary()
    {
        _taking?.Cancel();
        _taking = null;
        Summary = null;
        SummaryFailed = false;
    }

    /// <summary>The icon of a program, where one is already at hand: nothing is read for it.</summary>
    public ImageSource? IconOf(string? path)
    {
        if (path == null)
        {
            return null;
        }

        if ((Apps.ByTarget(path) ?? Apps.ById(path))?.Icon is { } icon)
        {
            return icon;
        }

        TaskWindow? window = Windows.FirstOrDefault(open => string.Equals(open.Path, path, StringComparison.OrdinalIgnoreCase));
        return window != null && _icons.TryGetValue(window.Key, out ImageSource? own) ? own : null;
    }
}
