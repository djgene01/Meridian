using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CushtyUI.Diagnostics;
using Meridian.Ui;

namespace Meridian.Services;

/// <summary>Pictures for an agent to look at: Meridian itself, run off screen on examples in a folder of its own, so
/// nothing of the person's is in them.</summary>
public static partial class AgentPictures
{
    private const int Wide = 1920, High = 1080;

    public static byte[]? OfTheme(ThemeFile theme, byte[]? button = null) => In(folder =>
    {
        // The id may be one Meridian comes with, which a file can't have.
        ThemeFile copy = OwnThemes.Parse(OwnThemes.Write(theme));
        copy.Id = "agent-preview";
        OwnThemes.WriteWhole(Path.Combine(folder, "themes", copy.Id + ".json"), OwnThemes.Write(copy));
        if (copy.StartButton?.Picture is { } name && StartButton.IsPictureName(name))
        {
            string to = Path.Combine(folder, "themes", name), from = Path.Combine(OwnThemes.Folder, name);
            if (button != null)
            {
                File.WriteAllBytes(to, button);
            }
            else if (File.Exists(from))
            {
                File.Copy(from, to);
            }
        }

        if (Shoot(folder, copy.Id, "wait 3; window \"Meridian desktop\"; shot desk.png; window \"Meridian\"; shot bar.png; click \"Apps and search\"; wait 1; window \"Apps and search\"; shot start.png") == null)
        {
            return null;
        }

        RgbaImage desk = Png.Load(Path.Combine(folder, "desk.png")), bar = Png.Load(Path.Combine(folder, "bar.png")), start = Png.Load(Path.Combine(folder, "start.png"));
        int above = bar.Width < Wide ? 8 : 0, top = High - bar.Height - above;
        Lay(desk, bar, (Wide - bar.Width) / 2, top);
        Lay(desk, start, 8, top - start.Height - 8);
        return Bytes(Smaller(desk, 1280, 720));
    });

    /// <summary>A picture of a widget, and how high it has to be to show all of its parts.</summary>
    public static (byte[]? Picture, int Needs) OfWidget(WidgetFile widget, int wide, int high, bool fetches)
    {
        int needs = 0;
        return (In(folder =>
    {
        string theme = AgentPipe.Ask("state")?.Split(' ')[0] ?? Skins.Meridian.Id;
        if (!OwnThemes.IsBuiltIn(theme) && File.Exists(OwnThemes.FileOf(theme)))
        {
            Directory.CreateDirectory(Path.Combine(folder, "themes"));
            File.Copy(OwnThemes.FileOf(theme), Path.Combine(folder, "themes", theme + ".json"));
        }

        OwnThemes.WriteWhole(Path.Combine(folder, "widgets", widget.Id + ".json"), Widget.Write(widget));
        if (Shoot(folder, theme, $"wait {(fetches ? 5 : 2)}; window \"Meridian desktop\"; shot desk.png; tree") is not { } tree)
        {
            return null;
        }

        needs = high + Hidden(tree, widget.Name);

        // Where a first widget goes: the right-hand top corner.
        return Bytes(Part(Png.Load(Path.Combine(folder, "desk.png")), Wide - wide - 32, 0, wide + 32, high + 32));
    }), needs);
    }

    // How much of the widget's body is below its foot, from the tree of elements with where each stands.
    private static int Hidden(string tree, string name)
    {
        const int Foot = 12;
        string[] lines = tree.Split('\n');
        int card = Array.FindIndex(lines, line => line.Contains($"Column '{name}' [", StringComparison.Ordinal));
        int body = card < 0 ? -1 : Array.FindIndex(lines, card, static line => line.Contains("scrolls", StringComparison.Ordinal));
        if (body < 0)
        {
            return 0;
        }

        int depth = Depth(lines[body]), last = 0;
        for (int i = body + 1; i < lines.Length && Depth(lines[i]) > depth; i++)
        {
            last = Math.Max(last, Bottom(lines[i]));
        }

        return Math.Max(0, last + Foot - Bottom(lines[body]));
    }

    private static int Depth(string line) => line.Length - line.TrimStart().Length;

    // "[1605,46 298x213]" is left, top, width and height.
    private static int Bottom(string line)
    {
        Match at = Place().Match(line);
        return at.Success ? int.Parse(at.Groups[1].ValueSpan, CultureInfo.InvariantCulture) + int.Parse(at.Groups[2].ValueSpan, CultureInfo.InvariantCulture) : 0;
    }

    [GeneratedRegex(@"\[-?\d+,(-?\d+) \d+x(\d+)\]")]
    private static partial Regex Place();

    private static byte[]? In(Func<string, byte[]?> make)
    {
        string folder = Path.Combine(Path.GetTempPath(), "meridian-preview-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(folder);
            return make(folder);
        }
        catch (Exception error)
        {
            // Without its picture the answer still says what there is to say.
            Log.Write("Picture for an agent", error);
            return null;
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Log.Write("Picture for an agent", error);
            }
        }
    }

    /// <summary>What the run said; null when it failed.</summary>
    private static string? Shoot(string folder, string theme, string script)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!, ["--headless", "-c", script])
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        start.Environment["MERIDIAN_FOLDER"] = folder;
        start.Environment["MERIDIAN_SAMPLE"] = "1";
        start.Environment["MERIDIAN_THEME"] = theme;
        using Process? run = Process.Start(start);
        if (run == null)
        {
            return null;
        }

        run.StandardInput.Close();
        var said = new StringBuilder();
        run.OutputDataReceived += (_, line) => said.Append(line.Data).Append('\n');
        run.ErrorDataReceived += static (_, _) => { };
        run.BeginOutputReadLine();
        run.BeginErrorReadLine();
        if (!run.WaitForExit(30_000))
        {
            run.Kill();
            run.WaitForExit(2000);
            return null;
        }

        // The one with a limit can return before the last lines are in.
        run.WaitForExit();
        return run.ExitCode == 0 ? said.ToString() : null;
    }

    private static void Lay(RgbaImage under, RgbaImage over, int left, int top)
    {
        for (int y = Math.Max(0, -top); y < over.Height && y + top < under.Height; y++)
        {
            for (int x = Math.Max(0, -left); x < over.Width && x + left < under.Width; x++)
            {
                Span<byte> from = over.Pixel(x, y), to = under.Pixel(x + left, y + top);
                for (int i = 0; i < 3; i++)
                {
                    to[i] = (byte)(((from[i] * from[3]) + (to[i] * (255 - from[3]))) / 255);
                }
            }
        }
    }

    private static RgbaImage Part(RgbaImage of, int left, int top, int wide, int high)
    {
        var part = new RgbaImage(wide, high);
        for (int y = 0; y < high; y++)
        {
            of.Pixels.AsSpan((((y + top) * of.Width) + left) * 4, wide * 4).CopyTo(part.Pixels.AsSpan(y * wide * 4));
        }

        return part;
    }

    // Each pixel is the mean of what it stands for, by the share of each that it covers.
    private static RgbaImage Smaller(RgbaImage of, int wide, int high)
    {
        var small = new RgbaImage(wide, high);
        double stepX = (double)of.Width / wide, stepY = (double)of.Height / high;
        for (int y = 0; y < high; y++)
        {
            for (int x = 0; x < wide; x++)
            {
                double r = 0, g = 0, b = 0;
                double x0 = x * stepX, x1 = x0 + stepX, y0 = y * stepY, y1 = y0 + stepY;
                for (int v = (int)y0; v < y1 && v < of.Height; v++)
                {
                    double tall = Math.Min(v + 1, y1) - Math.Max(v, y0);
                    for (int u = (int)x0; u < x1 && u < of.Width; u++)
                    {
                        double share = tall * (Math.Min(u + 1, x1) - Math.Max(u, x0));
                        Span<byte> pixel = of.Pixel(u, v);
                        (r, g, b) = (r + (pixel[0] * share), g + (pixel[1] * share), b + (pixel[2] * share));
                    }
                }

                double all = stepX * stepY;
                Span<byte> to = small.Pixel(x, y);
                (to[0], to[1], to[2], to[3]) = ((byte)(r / all), (byte)(g / all), (byte)(b / all), 255);
            }
        }

        return small;
    }

    private static byte[] Bytes(RgbaImage image)
    {
        using var made = new MemoryStream();
        Png.Write(image, made);
        return made.ToArray();
    }
}
