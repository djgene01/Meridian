namespace Meridian.Services;

/// <summary>The snapshot of the Load panel's summary. Not in an unsafe part, as it waits.</summary>
public sealed partial class Vitals
{
    /// <summary>Everything that runs, its processor use measured over two seconds. Never on the app's thread.</summary>
    public async Task<Snapshot> TakeSnapshot(int top, CancellationToken stop)
    {
        GetSystemTimes(out long idle, out long kernel, out long user);
        Reading before = ReadAll();
        await Task.Delay(2000, stop).ConfigureAwait(false);
        GetSystemTimes(out long idleNow, out long kernelNow, out long userNow);
        Reading after = ReadAll();
        stop.ThrowIfCancellationRequested();

        // The whole, from the system's own count: it has what ended in between too.
        long total = kernelNow - kernel + userNow - user;
        float cpu = total <= 0 ? 0 : Math.Clamp(1 - ((idleNow - idle) / (float)total), 0, 1);
        (long used, long installed) = MemoryNow();
        List<AppLoad> all = AddUp(before, after);
        return new Snapshot(
            DateTime.Now, cpu, used, installed, all.Count, after.Processes.Count,
            [.. ByProcessor(all).Take(top).Select(Named)],
            [.. all.OrderByDescending(static app => app.Memory).Take(top).Select(Named)]);
    }
}
