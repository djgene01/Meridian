using Meridian.Native;
using Meridian.Services;

namespace Meridian;

/// <summary>The Run window's commands: kept, and started. They may hold passwords, so they are never logged, put in a
/// notice or a title, or shown to an agent.</summary>
public sealed partial class Shell
{
    private RunHistory? _runs;

    public RunHistory Runs => _runs ??= OpenRuns();

    private RunHistory OpenRuns()
    {
        RunCommand.Dry = IsDry;
        // Only a test that chose its folder wants to read what would have been started.
        RunCommand.DryLog = IsDry && Environment.GetEnvironmentVariable("MERIDIAN_FOLDER") is { Length: > 0 } folder
            ? Path.Combine(folder, "would-start.txt")
            : null;
        var runs = new RunHistory(IsSample ? null : Settings.Folder)
        {
            Warn = said => OnUi(() => Notify("Saved commands", said), desks: false),
        };
        runs.Arrived = () => OnUi(static () => { }, desks: false);
        return runs;
    }

    /// <summary>Saves the command and starts it beside the app thread; <paramref name="done"/> comes back on it.</summary>
    public void StartRun(string command, bool elevated, Action<RunOutcome> done)
    {
        RunHistory runs = Runs;
        runs.Ran(command);
        // What starts may come to the front, whichever process of it shows the window.
        if (!IsDry)
        {
            Win.AllowSetForegroundWindow(uint.MaxValue);
        }

        ThreadPool.QueueUserWorkItem(_ =>
        {
            RunOutcome outcome;
            try
            {
                RunSpec? spec = RunCommand.Parse(command, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), elevated);
                outcome = spec == null ? new RunOutcome(false, "There is nothing to run.") : RunCommand.Start(spec);
            }
            catch (Exception error)
            {
                // The message could repeat the command, so it isn't logged.
                outcome = new RunOutcome(false, $"Windows couldn't run that. {error.GetType().Name}.");
            }

            if (outcome.Problem != null)
            {
                runs.SetFailed(command);
            }

            OnUi(() => done(outcome), desks: false);
        });
    }

    public void ToggleRunHere() => Toggle(PanelKind.Run, BarHere());
}
