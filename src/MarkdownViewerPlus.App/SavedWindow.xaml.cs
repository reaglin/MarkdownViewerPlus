using System.Diagnostics;
using System.IO;
using System.Windows;

namespace MarkdownViewerPlus.App;

/// <summary>After Save As: where the new file is, and what could not be carried over.</summary>
public partial class SavedWindow : Window
{
    private readonly string _path;

    public SavedWindow(Window owner, string path, IReadOnlyList<string> notes)
    {
        InitializeComponent();
        Owner = owner;
        _path = path;
        Heading.Text = $"Saved {Path.GetFileName(path)}";
        Where.Text = $"In {Path.GetDirectoryName(path)}. The file you were reading was not changed.";
        Notes.ItemsSource = notes;
        NotesPanel.Visibility = notes.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(_path) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"Windows has no program that opens this kind of file, or it did not start.\n\n{_path}\n\nDetails for support: {ex.Message}",
                DocumentView.Program, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void Folder_Click(object sender, RoutedEventArgs e) => DocumentView.ShowInExplorer(_path);
}
