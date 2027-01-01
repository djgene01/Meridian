using System.ComponentModel;
using System.Diagnostics;

namespace Meridian.Services;

/// <summary>What Windows is asked to start.</summary>
public sealed record RunSpec(string File, string Arguments, string Verb, string Folder);

/// <summary>How a start went. <see cref="Problem"/> is a sentence for the person, when it failed.</summary>
public sealed record RunOutcome(bool Started, string? Problem = null);

/// <summary>Reads a line as Windows' own Run does, and starts it.</summary>
public static class RunCommand
{
    private static readonly string[] s_endings = ["", ".exe", ".com", ".bat", ".cmd"];

    /// <summary>Set where nothing may be started: what would have been is written down instead.</summary>
    public static bool Dry { get; set; }

    /// <summary>For a dry run: the file that receives what would have been started.</summary>
    public static string? DryLog { get; set; }

    /// <summary>Null for a line with nothing in it.</summary>
    public static RunSpec? Parse(string text, string profile, bool elevated = false)
    {
        string line = Environment.ExpandEnvironmentVariables(text).Trim();
        if (line.Length == 0)
        {
            return null;
        }

        (string file, string arguments) = Split(line, profile);
        return file.Length == 0 ? null : new RunSpec(file, arguments, elevated ? "runas" : "", profile);
    }

    private static (string File, string Arguments) Split(string line, string profile)
    {
        if (line[0] == '"')
        {
            int end = line.IndexOf('"', 1);
            string quoted = (end < 0 ? line[1..] : line[1..end]).Trim();
            string rest = end < 0 ? "" : line[(end + 1)..].Trim();
            return (Found(quoted, profile, folders: true) ?? quoted, rest);
        }

        // An address is one thing, spaces and all.
        if (IsAddress(line))
        {
            return (line, "");
        }

        int space = line.IndexOf(' ');
        if (line.StartsWith("www.", StringComparison.OrdinalIgnoreCase) && space < 0)
        {
            return ("https://" + line, "");
        }

        if (Found(line, profile, folders: true) is { } whole && (IsPath(line) || !OnPath(line)))
        {
            return (whole, "");
        }

        // A path with spaces and no quotes: the longest beginning of the line that is a file.
        if (IsPath(line))
        {
            for (int at = line.LastIndexOf(' '); at > 0; at = line.LastIndexOf(' ', at - 1))
            {
                string head = line[..at].TrimEnd();
                if (IsPath(head) && Found(head, profile, folders: false) is { } program)
                {
                    return (program, line[at..].Trim());
                }
            }

            // Nothing of it is there: a full path is taken whole, so that the message names all of it.
            if (Path.IsPathFullyQualified(line) && line.IndexOf(" /", StringComparison.Ordinal) < 0)
            {
                return (line, "");
            }
        }

        return space < 0 ? (line, "") : (line[..space], line[(space + 1)..].Trim());
    }

    private static bool IsPath(string text) => text is "." or ".." || text.Contains('\\') || text.Contains('/');

    /// <summary>http:, shell:, ms-settings:, mailto: and the like. One letter before the colon is a drive.</summary>
    private static bool IsAddress(string line)
    {
        if (line.StartsWith("::", StringComparison.Ordinal))
        {
            return true;
        }

        int colon = line.IndexOf(':');
        if (colon < 2 || !char.IsAsciiLetter(line[0]))
        {
            return false;
        }

        foreach (char c in line.AsSpan(0, colon))
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('-' or '+' or '.'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The full path of a file or folder named from the profile, or null where there is none.</summary>
    private static string? Found(string name, string profile, bool folders)
    {
        // "C:" means the drive's root here, not the process's folder on it.
        if (name.Length == 2 && name[1] == ':')
        {
            name += "\\";
        }

        if (name.Length == 0 || name.AsSpan().IndexOfAny(['"', '<', '>', '|', '*', '?']) >= 0)
        {
            return null;
        }

        try
        {
            string full = Path.GetFullPath(name, profile);
            if (folders && Directory.Exists(full))
            {
                return full;
            }

            foreach (string ending in s_endings)
            {
                if (File.Exists(full + ending))
                {
                    return full + ending;
                }
            }
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            // Not a path at all.
        }

        return null;
    }

    // A program of the computer's comes before something of the same name in the profile.
    private static bool OnPath(string name)
    {
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (string ending in s_endings)
            {
                try
                {
                    if (File.Exists(Path.Combine(folder.Trim('"'), name + ending)))
                    {
                        return true;
                    }
                }
                catch (ArgumentException)
                {
                    return false;
                }
            }
        }

        return false;
    }

    /// <summary>Starts it. Slow for a path on a network that isn't there, so not for the app thread.</summary>
    public static RunOutcome Start(RunSpec spec)
    {
        // The one place a program is started from the Run window: nothing gets past this in a dry run.
        if (Dry)
        {
            return Pretend(spec);
        }

        try
        {
            var start = new ProcessStartInfo(spec.File)
            {
                UseShellExecute = true, Arguments = spec.Arguments, Verb = spec.Verb, WorkingDirectory = spec.Folder,
            };
            Process.Start(start)?.Dispose();
            return new RunOutcome(true);
        }
        catch (Win32Exception error)
        {
            return Failure(spec, error.NativeErrorCode, error.Message);
        }
        catch (Exception error) when (error is InvalidOperationException or FileNotFoundException or ArgumentException)
        {
            return Failure(spec, 0, error.Message);
        }
    }

    private static RunOutcome Failure(RunSpec spec, int code, string message) => code switch
    {
        // Saying no to the elevation prompt is an answer, not a fault.
        1223 => new RunOutcome(false),
        2 or 3 or 53 or 67 => new RunOutcome(false, $"Windows can't find \"{spec.File}\". Check the spelling."),
        5 => new RunOutcome(false, $"Windows won't let you open \"{spec.File}\": access was denied."),
        1155 => new RunOutcome(false, spec.Verb == "runas"
            ? $"\"{spec.File}\" can't be run as administrator."
            : $"No app is set to open \"{spec.File}\"."),
        _ => new RunOutcome(false, $"Windows couldn't open \"{spec.File}\". {message}"),
    };

    private static RunOutcome Pretend(RunSpec spec)
    {
        if (DryLog is { } log)
        {
            try
            {
                File.AppendAllText(log, $"file={spec.File} | args={spec.Arguments} | verb={spec.Verb} | folder={spec.Folder}\r\n");
            }
            catch (IOException)
            {
                // A test reading it as it is written.
            }
        }

        // A test names the file that is to be missing.
        return string.Equals(spec.File, Environment.GetEnvironmentVariable("MERIDIAN_RUN_MISSING"), StringComparison.OrdinalIgnoreCase)
            ? Failure(spec, 2, "")
            : new RunOutcome(true);
    }
}
