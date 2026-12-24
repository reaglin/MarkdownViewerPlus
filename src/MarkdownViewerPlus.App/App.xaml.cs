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
        MarkdownViewerPlus.App.MainWindow.UseTheme(Settings.Load().Theme);

        var files = e.Args.Where(a => !a.StartsWith("--")).Select(Path.GetFullPath).ToList();
        if (files.Count == 0) new MainWindow().Show();
        foreach (var file in files) MarkdownViewerPlus.App.MainWindow.ShowFile(file);
    }
}
