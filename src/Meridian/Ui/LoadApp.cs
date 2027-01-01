using Meridian.Services;

namespace Meridian.Ui;

/// <summary>What the computer is busy with. "Now" moves: the last minute of the processor and the network, memory and
/// drives, and who uses the most. "Summary" stands still, to be read.</summary>
public sealed partial class LoadApp(Shell shell) : PanelApp(shell, PanelKind.Load)
{
    private const float Tall = 650;

    private bool _byMemory;
    private int _picked = -1;
    private (Snapshot? Taken, bool ByMemory) _copied;

    public bool ShowsSummary { get; set; }

    public override float Width => MathF.Round(400 * Math.Clamp(Shell.TextScale, 1, 1.5f));

    public override float Height => SummaryHigh(Shell.TextScale);

    protected override bool FitsContent => true;

    // As high as the other view at its usual size, more for large text, and never higher than the room over the bar.
    private float SummaryHigh(float textScale)
    {
        float high = MathF.Round(Tall * Math.Max(1, textScale));
        if (Spot == null)
        {
            return high;
        }

        float room = (Spot.Bounds.Height / Spot.Scale) - Shell.Skin.BarHeight - Shell.Skin.Under - (2 * Shell.Margin) - FrameRoom(Skin) - 8;
        return Math.Min(high, MathF.Floor(room));
    }

    protected override void Started(UiContext ui)
    {
        base.Started(ui);
        if (ShowsSummary)
        {
            Shell.TakeSummary();
        }
    }

    protected override void Body()
    {
        Theme theme = Colors;
        if (ShowsSummary)
        {
            using (Column(id: 2).FillWidth().Height(SummaryHigh(Context.TextScale)).Pad(20).Gap(12))
            {
                Views();
                Summary(theme);
            }

            return;
        }

        using (Column(id: 1).FillWidth().Pad(20).Gap(20))
        {
            Views();
            if (Shell.Load is not { } load)
            {
                Text("Taking the first reading, which needs a second.").Small().Muted();
                return;
            }

            using (Column().FillWidth().Gap(6))
            {
                using (Row().FillWidth().ItemsBaseline())
                {
                    Text("Processor, last minute").Small().Muted().Grow();
                    Text($"{load.Cpu * 100:0}%").Font(Skin.Figures).Title();
                }

                Plot(Shell.CpuPast, 1.5f, 0.14f, label: "Processor load").FillWidth().Height(64).TextColor(theme.Accent);
                Box().FillWidth().Height(1).Fill(theme.Border).Decorative();
            }

            using (Column().FillWidth().Gap(6))
            {
                using (Row().FillWidth().Gap(16).ItemsBaseline())
                {
                    Text("Network, last minute").Small().Muted().Wrap().Grow().MinWidth(0);
                    Speed("Down", load.Down);
                    Speed("Up", load.Up);
                }

                using (Column().FillWidth().Height(40))
                {
                    Plot(Shell.UpPast, 1.25f, 0, label: "Sent").Absolute(0, 0).FillWidth().Height(40).TextColor(theme.MutedText.WithAlpha(0.6f));
                    Plot(Shell.DownPast, 1.5f, 0.1f, label: "Received").Absolute(0, 0).FillWidth().Height(40).TextColor(theme.Text);
                }

                Box().FillWidth().Height(1).Fill(theme.Border).Decorative();
            }

            using (Column().FillWidth().Gap(12))
            {
                Used(theme, 1, "Memory", load.MemoryUsed, load.MemoryTotal);
                for (int i = 0; i < Shell.Drives.Count; i++)
                {
                    DriveUse drive = Shell.Drives[i];
                    Used(theme, i + 2, drive.Name, drive.Used, drive.Total);
                }
            }

            Busy(theme);
            Push("Open Task Manager", TasksCommand).FillWidth();
        }
    }

    private void Views()
    {
        using (Segmented(label: "View").FillWidth())
        {
            Segment("Now", !ShowsSummary, ViewCommand(0), id: 1);
            Segment("Summary", ShowsSummary, ViewCommand(1), id: 2);
        }
    }

    private void Summary(Theme theme)
    {
        Snapshot? taken = Shell.Summary;
        using (Row().FillWidth().Gap(12).ItemsCenter())
        {
            using (Column().Grow().MinWidth(0))
            {
                if (taken != null)
                {
                    Text($"Taken at {taken.Taken:HH:mm:ss}").Font(Skin.Figures);
                }

                if (Shell.SummaryFailed)
                {
                    Text("The apps couldn't be read.").Small().TextColor(theme.Error).Wrap();
                }
                else if (taken == null)
                {
                    Text("Measuring for 2 seconds.").Small().Muted().Wrap();
                }
            }

            Push("Take again", TakeCommand).Disabled(Shell.IsTakingSummary);
        }

        if (taken != null)
        {
            using (Row(label: "Totals").FillWidth().Gap(24).ItemsStart())
            {
                using (Total(1, "Processor"))
                {
                    Text($"{taken.Cpu * 100:0}%").Font(Skin.Figures);
                }

                using (Total(2, "Memory used"))
                {
                    Text($"{taken.MemoryUsed / 1073741824.0:0.0} of {taken.MemoryTotal / 1073741824.0:0} GB").Font(Skin.Figures);
                }

                using (Total(3, "Running"))
                {
                    Text($"{taken.Apps} apps").Font(Skin.Figures);
                    Text($"{taken.Processes} processes").Font(Skin.Figures);
                }
            }
        }

        using (Segmented(label: "Order").FillWidth())
        {
            Segment("By processor", !_byMemory, OrderCommand(0), id: 1);
            Segment("By memory", _byMemory, OrderCommand(1), id: 2);
        }

        if (taken != null)
        {
            Table(theme, taken);
        }
        else
        {
            Spacer();
        }

        using (Row().FillWidth().Gap(8))
        {
            if (taken != null)
            {
                Push(_copied == (taken, _byMemory) ? "Copied" : "Copy", CopyCommand).Share();
            }

            Push("Open Task Manager", TasksCommand).Share();
        }
    }

    private Container Total(int id, string name)
    {
        Container column = Column(id: id).Gap(2);
        Text(name).Caption().Muted();
        return column;
    }

    private void Table(Theme theme, Snapshot taken)
    {
        AppLoad[] rows = _byMemory ? taken.ByMemory : taken.ByCpu;
        float scale = Math.Max(1, Context.TextScale);
        float cpuWide = MathF.Round(52 * scale), memoryWide = MathF.Round(74 * scale), rankWide = MathF.Round(18 * scale);
        float most = 0;
        foreach (AppLoad row in rows)
        {
            most = Math.Max(most, _byMemory ? row.Memory : row.Cpu);
        }

        using (Row().FillWidth().Gap(8).Pad(new Edges(8, 0, 16, 0)))
        {
            Text("App").Caption().Muted().Grow().MinWidth(0);
            Text("CPU").Caption().Muted().Width(cpuWide).TextAlign(TextAlign.End);
            Text("Memory").Caption().Muted().Width(memoryWide).TextAlign(TextAlign.End);
        }

        using (ListBox(label: "Top apps").FillWidth().Grow().MinHeight(0).Bars(Colors, gutter: true))
        {
            for (int i = 0; i < rows.Length; i++)
            {
                AppLoad row = rows[i];
                float part = most > 0 ? (_byMemory ? row.Memory : row.Cpu) / most : 0;
                using (ListItem(i == _picked, PickCommand(i), id: i + 1))
                {
                    using (Column().FillWidth().Gap(3))
                    {
                        using (Row().FillWidth().Gap(8).ItemsCenter())
                        {
                            Text($"{i + 1}").Font(Skin.Figures).Caption().Muted().Width(rankWide).TextAlign(TextAlign.End);
                            AppIcon(Shell.IconOf(row.Path), 16);
                            using (Row().Grow().MinWidth(0).Gap(6).ItemsBaseline())
                            {
                                Text(row.Name).Small().Ellipsis().MinWidth(0);
                                if (row.Processes > 1)
                                {
                                    Text($"×{row.Processes}").Caption().Muted().KeepSize();
                                }
                            }

                            Text($"{row.Cpu * 100:0.0}%").Font(Skin.Figures).Small().Width(cpuWide).TextAlign(TextAlign.End);
                            Text($"{row.Memory / 1048576:N0} MB").Font(Skin.Figures).Small().Width(memoryWide).TextAlign(TextAlign.End);
                        }

                        Meter(part, theme.Accent, 2, "Share of the largest");
                    }
                }
            }
        }
    }

    [Command]
    private void View(int which)
    {
        bool summary = which == 1;
        if (summary == ShowsSummary)
        {
            return;
        }

        ShowsSummary = summary;
        if (summary)
        {
            Shell.TakeSummary();
        }
    }

    [Command]
    private void Order(int which)
    {
        _byMemory = which == 1;
        _picked = -1;
    }

    [Command]
    private void Pick(int row) => _picked = row;

    [Command]
    private void Take() => Shell.TakeSummary();

    [Command]
    private void Copy()
    {
        if (Shell.Summary is { } taken && SetClipboard(taken.AsText(_byMemory)))
        {
            _copied = (taken, _byMemory);
        }
    }

    private void Speed(string way, float bytes)
    {
        using (Row(id: way[0]).Gap(6).ItemsBaseline().KeepSize())
        {
            Text(way).Caption().Muted();
            if (bytes >= 1_000_000)
            {
                Text($"{bytes / 1_000_000:0.0} MB/s").Font(Skin.Figures).Small();
            }
            else
            {
                Text($"{bytes / 1000:0} KB/s").Font(Skin.Figures).Small();
            }
        }
    }

    private void Used(Theme theme, int id, string name, long used, long total)
    {
        float part = total > 0 ? (float)((double)used / total) : 0;
        using (Column(id: id).FillWidth().Gap(4))
        {
            using (Row().FillWidth().ItemsBaseline())
            {
                Text(name).Small().Grow();
                Text($"{used / 1073741824.0:0.0} of {total / 1073741824.0:0} GB").Font(Skin.Figures).Small().Muted();
            }

            Meter(part, part > 0.92f ? theme.Error : theme.MutedText, 3, name);
        }
    }

    private void Busy(Theme theme)
    {
        using (Column(label: "Busiest apps").FillWidth().Gap(4))
        {
            using (Row().FillWidth().PadBottom(2))
            {
                Text("Busiest now").Small().Muted().Grow();
                Text("Processor").Caption().Muted().MinWidth(72).TextAlign(TextAlign.End);
                Text("Memory").Caption().Muted().Width(92).TextAlign(TextAlign.End);
            }

            if (Shell.Busiest.Count == 0)
            {
                Text("Counting what runs.").Small().Muted();
            }

            for (int i = 0; i < Shell.Busiest.Count; i++)
            {
                ProcessLoad busy = Shell.Busiest[i];
                using (Row(id: i + 1).FillWidth().Height(22).ItemsCenter())
                {
                    Text(busy.Name).Small().Ellipsis().Grow().MinWidth(0);
                    Text($"{busy.Cpu * 100:0.0}%").Font(Skin.Figures).Small().Width(72).TextAlign(TextAlign.End);
                    Text($"{busy.Memory / 1048576:N0} MB").Font(Skin.Figures).Small().Muted().Width(92).TextAlign(TextAlign.End);
                }
            }
        }
    }

    [Command]
    private void Tasks() => Shell.OpenPath("taskmgr.exe");
}
