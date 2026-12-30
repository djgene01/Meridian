using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace Meridian.Services;

/// <summary>How an agent's Meridian process speaks to the shell that is running: one line there, one line back. Only
/// programs of the same person can open it, and all it can do is say how things are and choose a theme.</summary>
public sealed class AgentPipe : IDisposable
{
    private readonly CancellationTokenSource _ends = new();

    // Another folder is another Meridian, as a test's.
    private static string PipeName => "Meridian." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Settings.Folder.ToLowerInvariant())))[..16];

    public AgentPipe(Shell shell) => _ = Listen(shell);

    private async Task Listen(Shell shell)
    {
        while (!_ends.IsCancellationRequested)
        {
            try
            {
                var pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await using (pipe.ConfigureAwait(false))
                {
                    await pipe.WaitForConnectionAsync(_ends.Token).ConfigureAwait(false);
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(_ends.Token);
                    limit.CancelAfter(3000);
                    byte[] asked = new byte[200];
                    int read = await pipe.ReadAsync(asked, limit.Token).ConfigureAwait(false);
                    var answer = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                    string[] words = Encoding.UTF8.GetString(asked, 0, read).Trim().Split(' ');
                    shell.OnUi(() => answer.TrySetResult(Do(shell, words)));
                    byte[] said = Encoding.UTF8.GetBytes(await answer.Task.WaitAsync(limit.Token).ConfigureAwait(false));
                    await pipe.WriteAsync(said, limit.Token).ConfigureAwait(false);
                    pipe.WaitForPipeDrain();
                }
            }
            catch (OperationCanceledException)
            {
                // The shell ends, or whoever asked said nothing.
            }
            catch (Exception error)
            {
                Log.Write("Agent", error);
                await Task.Delay(1000).ConfigureAwait(false);
            }
        }
    }

    private static string Do(Shell shell, string[] words)
    {
        if (words is ["theme", var id])
        {
            shell.UseTheme(id);
        }

        return $"{shell.Settings.Theme} {(shell.Settings.DrawsDesktop ? "desktop" : "bar")}";
    }

    /// <summary>Asks the shell that is running; null when none is.</summary>
    public static string? Ask(string what)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            pipe.Connect(700);
            pipe.Write(Encoding.UTF8.GetBytes(what));
            byte[] answer = new byte[200];
            int read = pipe.Read(answer);
            return read == 0 ? null : Encoding.UTF8.GetString(answer, 0, read);
        }
        catch (Exception error) when (error is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Dispose() => _ends.Cancel();
}
