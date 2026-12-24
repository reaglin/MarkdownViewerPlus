using System.IO;
using System.Windows;

namespace MarkdownViewerPlus.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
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

        MarkdownViewerPlus.App.MainWindow.UseTheme(Settings.Load().Theme);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        window.OpenFilesAsync(files).Run();
        SingleInstance.Listen(more => Dispatcher.BeginInvoke(() =>
        {
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
            window.OpenFilesAsync(more).Run();
        }));
    }
}
