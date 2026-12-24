using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;

namespace MarkdownViewerPlus.App;

/// <summary>A file opened from File Explorer while the program is running becomes a tab in the window that is there. The
/// second copy passes the file's path to the first through a pipe only this Windows user can open, and ends.</summary>
public static class SingleInstance
{
    private static readonly string Name = $"MarkdownViewerPlus-{Environment.UserName}-{Process.GetCurrentProcess().SessionId}"
        + (Environment.GetEnvironmentVariable("MARKDOWNVIEWER_DATA") is { Length: > 0 } ? "-test" : "");
    private static Mutex? _mutex;

    /// <summary>True when this is the first copy. Otherwise the files were handed over, unless that failed (then also true:
    /// better a second window than a file that does not open).</summary>
    public static bool IsFirst(IReadOnlyList<string> files)
    {
        _mutex = new Mutex(initiallyOwned: false, @"Local\" + Name, out var created);
        if (created) return true;
        try
        {
            using var pipe = new NamedPipeClientStream(".", Name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(3000);
            AllowSetForegroundWindow(-1);   // this copy was just started by the person, so it may pass the front on
            pipe.Write(Encoding.UTF8.GetBytes(string.Join('\n', files)));
            return false;
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>Calls back, on another thread, with the files of each later copy.</summary>
    public static async void Listen(Action<IReadOnlyList<string>> received)
    {
        while (true)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync().ConfigureAwait(false);
                using var reader = new StreamReader(pipe, Encoding.UTF8);
                var text = await reader.ReadToEndAsync().ConfigureAwait(false);
                received(text.Split('\n', StringSplitOptions.RemoveEmptyEntries));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Task.Delay(1000).ConfigureAwait(false); }
        }
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
