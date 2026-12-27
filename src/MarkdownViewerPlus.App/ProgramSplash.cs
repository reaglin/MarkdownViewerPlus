using System.Diagnostics;
using System.IO;
using System.Windows;

namespace MarkdownViewerPlus.App;

/// <summary>
/// The splash screen with the softwareplus.ai band (Ron, 2026-12-27): shown for at least three seconds when the program is
/// started by itself, never when a file was double-clicked and never for a command line. The picture is drawn by
/// ..\docs\program-splash\make_program_splash.py. A copy of the model in Gamify+.
/// </summary>
internal sealed class ProgramSplash
{
    /// <summary>The shortest time the picture is on the screen (Ron, 2026-12-27).</summary>
    private static readonly TimeSpan Shortest = TimeSpan.FromSeconds(3);

    private readonly Stopwatch _shown = Stopwatch.StartNew();
    private readonly SplashScreen _screen;

    private ProgramSplash(SplashScreen screen) => _screen = screen;

    /// <summary>Shows the picture at once. Null when it cannot be read: the program then starts without a splash.</summary>
    public static ProgramSplash? Show(string resource)
    {
        try
        {
            var screen = new SplashScreen(typeof(ProgramSplash).Assembly, resource);
            screen.Show(autoClose: false, topMost: false);
            return new ProgramSplash(screen);
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Waits for what is left of the three seconds, so the main window does not cover the picture early.</summary>
    public Task WaitAsync()
    {
        TimeSpan left = Shortest - _shown.Elapsed;
        return left > TimeSpan.Zero ? Task.Delay(left) : Task.CompletedTask;
    }

    /// <summary>Takes the picture away once <paramref name="window"/> has been drawn, so there is never an empty desktop between.</summary>
    public void CloseWhenDrawn(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.ContentRendered += Drawn;

        void Drawn(object? sender, EventArgs e)
        {
            window.ContentRendered -= Drawn;
            _screen.Close(TimeSpan.FromMilliseconds(200));
        }
    }
}
