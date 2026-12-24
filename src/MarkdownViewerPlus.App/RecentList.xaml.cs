using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MarkdownViewerPlus.Core;

namespace MarkdownViewerPlus.App;

/// <summary>The files opened before, with a box that narrows them down. On the start screen and in Recent files (Ctrl+R).</summary>
public partial class RecentList : UserControl
{
    public sealed record Row(string Name, string Folder, string When, string Path)
    {
        public string Spoken => $"{Name}, {Folder}, {When}";
    }

    private IReadOnlyList<RecentFile> _all = [];
    private Dictionary<string, string> _folders = [];

    public event Action<IReadOnlyList<string>>? Chosen;

    public RecentList() => InitializeComponent();

    public bool HasFiles => _all.Count > 0;

    public void Fill()
    {
        _all = Settings.Recent.Load();
        _folders = [];
        foreach (var (file, folder) in _all.Zip(FileNames.ShortFolders(_all.Select(f => f.Path).ToList()))) _folders[file.Path] = folder;
        Show();
    }

    public void FocusSearch() { Typed.Focus(); Typed.SelectAll(); }

    private void Show()
    {
        var found = RecentFiles.Search(_all, Typed.Text).ToList();
        Files.ItemsSource = found.Select(f => new Row(Path.GetFileName(f.Path), _folders[f.Path], When(f.Opened), f.Path)).ToList();
        if (found.Count > 0) { Files.SelectedIndex = 0; Files.ScrollIntoView(Files.SelectedItem); }
        Count.Text = _all.Count == 0 ? "No recent files yet" : found.Count == 0 ? "None has these words" : found.Count == _all.Count ? $"{found.Count} files" : $"{found.Count} of {_all.Count}";
        ClearButton.IsEnabled = _all.Count > 0;
    }

    private static string When(DateTime opened)
    {
        var days = (DateTime.Today - opened.Date).Days;
        return days <= 0 ? $"Today {opened:t}" : days == 1 ? $"Yesterday {opened:t}" : opened.Year == DateTime.Today.Year ? $"{opened:MMM d}" : $"{opened:MMM d, yyyy}";
    }

    private List<string> Marked => Files.SelectedItems.Cast<Row>().Select(r => r.Path).ToList();

    private void OpenMarked() { if (Marked is { Count: > 0 } paths) Chosen?.Invoke(paths); }

    private void Typed_TextChanged(object sender, TextChangedEventArgs e) => Show();

    private void Typed_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; OpenMarked(); }
        else if (e.Key == Key.Down && Files.Items.Count > 0)
        {
            e.Handled = true;
            Files.UpdateLayout();
            (Files.ItemContainerGenerator.ContainerFromIndex(Math.Max(0, Files.SelectedIndex)) as ListBoxItem)?.Focus();
        }
        else if (e.Key == Key.Escape && Typed.Text.Length > 0) { e.Handled = true; Typed.Clear(); }
    }

    private void Files_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; OpenMarked(); }
        else if (e.Key == Key.Delete) { e.Handled = true; RemoveMarked(); }
    }

    private void Files_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Files, source) is ListBoxItem) OpenMarked();
    }

    private void Open_Click(object sender, RoutedEventArgs e) => OpenMarked();
    private void Folder_Click(object sender, RoutedEventArgs e) { if (Marked.FirstOrDefault() is { } path) DocumentView.ShowInExplorer(path); }
    private void Remove_Click(object sender, RoutedEventArgs e) => RemoveMarked();

    private void RemoveMarked()
    {
        if (Marked is not { Count: > 0 } paths) return;
        Settings.Recent.Remove(paths);
        Fill();
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(Window.GetWindow(this)!, $"Forget all {_all.Count} recent files? This cannot be undone.\n\nThe files themselves are not deleted.",
                $"{DocumentView.Program} — Recent files", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Settings.Recent.Clear();
        Fill();
    }
}
