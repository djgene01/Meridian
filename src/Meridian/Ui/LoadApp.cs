using Meridian.Services;

namespace Meridian.Ui;

/// <summary>What the computer is busy with: the last minute of the processor and the network, memory and drives, and
/// who uses the most.</summary>
public sealed partial class LoadApp(Shell shell) : PanelApp(shell, PanelKind.Load)
{
    public override float Width => 400;

    public override float Height => 602;

    protected override bool FitsContent => true;

    protected override void Body()
    {
        Theme theme = Colors;
        using (Column().FillWidth().Pad(20).Gap(20))
        {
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

            Progress(part, part > 0.92f ? theme.Error : theme.MutedText, label: name).FillWidth().Height(3);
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
