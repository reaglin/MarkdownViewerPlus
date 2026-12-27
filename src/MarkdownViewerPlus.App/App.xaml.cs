using System.IO;
using System.Windows;

namespace MarkdownViewerPlus.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, problem) =>
        {
            problem.Handled = true;
            MessageBox.Show("Something went wrong, and the last action was not finished. Your files were not changed.\n\n" +
                $"Details for support: {problem.Exception.Message}", "MarkdownViewer+", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        var files = e.Args.Where(a => !a.StartsWith("--")).Select(Path.GetFullPath).ToList();
        if (!SingleInstance.IsFirst(files)) { Shutdown(); return; }

        // Shown when the program is started by itself, not when a file was double-clicked (Ron, 2026-12-27).
        ProgramSplash? splash = files.Count == 0 ? ProgramSplash.Show("Images/splash.png") : null;
        MarkdownViewerPlus.App.MainWindow.UseTheme(Settings.Load().Theme);
        var window = new MainWindow();
        MainWindow = window;
        // Listening before the splash's three seconds: a file opened meanwhile waits here, instead of its copy giving up and starting.
        var shown = new TaskCompletionSource();
        SingleInstance.Listen(more => Dispatcher.BeginInvoke((Action)(async () =>
        {
            await shown.Task;
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
            window.OpenFilesAsync(more).Run();
        })));
        if (splash is not null)
        {
            splash.CloseWhenDrawn(window);
            await splash.WaitAsync();
        }

        window.Show();
        shown.SetResult();
        window.OpenFilesAsync(files).Run();
    }
}
