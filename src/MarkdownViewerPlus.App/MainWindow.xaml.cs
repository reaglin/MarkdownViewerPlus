using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MarkdownViewerPlus.Core;
using Microsoft.Win32;

namespace MarkdownViewerPlus.App;

/// <summary>The window: the open files as tabs, and the menu, toolbar and status bar that act on the one showing.</summary>
public partial class MainWindow : Window
{
    private const string Program = DocumentView.Program;

    private sealed record RecentRow(string Name, string Folder, string Path);

    private DocumentView? _current;
    private bool _arranging;
    private double _zoom = 1;

    public MainWindow()
    {
        InitializeComponent();
        Shortcut(Key.O, ModifierKeys.Control, Open);
        Shortcut(Key.S, ModifierKeys.Control | ModifierKeys.Shift, () => SaveAsync().Run());
        Shortcut(Key.P, ModifierKeys.Control, () => PrintAsync().Run());
        Shortcut(Key.W, ModifierKeys.Control, () => { if (_current is null) Close(); else CloseTab(_current); });
        Shortcut(Key.F4, ModifierKeys.Control, () => { if (_current is not null) CloseTab(_current); });
        Shortcut(Key.Tab, ModifierKeys.Control, () => NextTab(1));
        Shortcut(Key.Tab, ModifierKeys.Control | ModifierKeys.Shift, () => NextTab(-1));
        Shortcut(Key.F, ModifierKeys.Control, FocusFind);
        Shortcut(Key.F3, ModifierKeys.None, () => Find(1));
        Shortcut(Key.F3, ModifierKeys.Shift, () => Find(-1));
        Shortcut(Key.F5, ModifierKeys.None, () => (_current?.RefreshAsync()).Run());
        Shortcut(Key.U, ModifierKeys.Control, () => _current?.ShowSource(!_current.ShowsSource));
        Shortcut(Key.Left, ModifierKeys.Alt, () => (_current?.GoBackAsync()).Run());
        foreach (var key in new[] { Key.OemPlus, Key.Add }) Shortcut(key, ModifierKeys.Control, () => Zoom(1));
        foreach (var key in new[] { Key.OemMinus, Key.Subtract }) Shortcut(key, ModifierKeys.Control, () => Zoom(-1));
        foreach (var key in new[] { Key.D0, Key.NumPad0 }) Shortcut(key, ModifierKeys.Control, () => Zoom(0));

        var settings = Settings.Load();
        ContentsItem.IsChecked = settings.ShowContents;
        CheckTheme(settings.Theme);
        Arrange();
        Closed += (_, _) => { foreach (var document in OpenDocuments) document.Close(); };
    }

    private void Shortcut(Key key, ModifierKeys modifiers, Action action)
    {
        var command = new RoutedCommand();
        CommandBindings.Add(new CommandBinding(command, (_, _) => action()));
        InputBindings.Add(new KeyBinding(command, key, modifiers));
    }

    private List<FileTab> OpenTabs => Tabs.Items.Cast<FileTab>().ToList();
    private List<DocumentView> OpenDocuments => OpenTabs.ConvertAll(t => t.Document);

    // ---- Opening and tabs -------------------------------------------------------------------------------------------

    /// <summary>Shows each file in a tab. A file that is already open comes to the front instead.</summary>
    public async Task OpenFilesAsync(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (FindTab(path) is { } open) { Tabs.SelectedItem = open; continue; }
            var document = new DocumentView { Visibility = Visibility.Collapsed };
            document.ShowContents(ContentsItem.IsChecked);
            document.SetZoom(_zoom);
            if (!await document.LoadAsync(path, owner: this)) { document.Close(); continue; }
            if (FindTab(path) is { } meanwhile) { document.Close(); Tabs.SelectedItem = meanwhile; continue; }
            document.Changed += Document_Changed;
            document.Dropped += files => OpenFilesAsync(files).Run();
            document.Zoomed += zoom => { _zoom = zoom; Arrange(); };
            Documents.Children.Add(document);
            var tab = new FileTab(document);
            Tabs.Items.Add(tab);
            NameTabs();
            Tabs.SelectedItem = tab;
        }
    }

    private FileTab? FindTab(string path) =>
        OpenTabs.FirstOrDefault(d => string.Equals(d.FilePath, path, StringComparison.OrdinalIgnoreCase));

    /// <summary>Two files with one name (README.md is everywhere) also show their folders.</summary>
    private void NameTabs()
    {
        var tabs = OpenTabs;
        foreach (var tab in tabs)
        {
            var name = Path.GetFileName(tab.FilePath)!;
            var twin = tabs.Any(d => d != tab && string.Equals(Path.GetFileName(d.FilePath), name, StringComparison.OrdinalIgnoreCase));
            tab.Rename(twin ? $"{name} — {Path.GetFileName(Path.GetDirectoryName(tab.FilePath))}" : name);
        }
    }

    private void Document_Changed(DocumentView document)
    {
        NameTabs();   // a link may have taken it to another file
        if (document == _current) Arrange();
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var chosen = (Tabs.SelectedItem as FileTab)?.Document;
        if (chosen == _current) return;
        _current?.SetActive(false);
        _current = chosen;
        if (chosen is not null)
        {
            chosen.SetZoom(_zoom);
            chosen.SetActive(true);
            // The keyboard follows the tab. Otherwise it stays in the page that was just hidden, and keys are lost there.
            // Someone moving along the tabs with the arrow keys, or typing in Find, keeps the keyboard where it is.
            if (!Tabs.IsKeyboardFocusWithin && !FindBox.IsKeyboardFocusWithin)
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => { if (chosen == _current) chosen.FocusContent(); });
            Tabs.ScrollIntoView(Tabs.SelectedItem);
        }
        Arrange();
    }

    private void CloseTab(DocumentView document)
    {
        var index = OpenTabs.FindIndex(t => t.Document == document);
        if (index < 0) return;
        if (document == _current)
            Tabs.SelectedItem = Tabs.Items.Count == 1 ? null : Tabs.Items[index == Tabs.Items.Count - 1 ? index - 1 : index + 1];
        Tabs.Items.RemoveAt(index);
        Documents.Children.Remove(document);
        document.Close();
        NameTabs();
        Arrange();
        if (_current is null) StartOpen.Focus();
    }

    private void NextTab(int step)
    {
        if (Tabs.Items.Count > 1) Tabs.SelectedIndex = (Tabs.SelectedIndex + step + Tabs.Items.Count) % Tabs.Items.Count;
    }

    private void TabClose_Click(object sender, RoutedEventArgs e) => CloseTab(((FileTab)((FrameworkElement)sender).DataContext).Document);

    private void Tab_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle) return;
        e.Handled = true;
        CloseTab(((FileTab)((FrameworkElement)sender).DataContext).Document);
    }

    /// <summary>The wheel moves along the tabs when they do not all fit.</summary>
    private void Tabs_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        DependencyObject? part = Tabs;
        while (part is not null and not ScrollViewer) part = VisualTreeHelper.GetChildrenCount(part) > 0 ? VisualTreeHelper.GetChild(part, 0) : null;
        if (part is ScrollViewer scroll) scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private void Open_Click(object sender, RoutedEventArgs e) => Open();

    private void Open()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open Markdown or HTML files, each in its own tab",
            Filter = "Markdown and HTML files|*.md;*.markdown;*.html;*.htm|Markdown files|*.md;*.markdown|HTML files|*.html;*.htm",
            Multiselect = true,
        };
        if (dialog.ShowDialog(this) == true) OpenFilesAsync(dialog.FileNames).Run();
    }

    private void Sample_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = Path.Combine(Settings.Folder, "Sample");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Welcome.md");
            File.WriteAllBytes(path, DocumentView.Resource("Welcome.md"));
            OpenFilesAsync([path]).Run();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Tell($"The sample could not be opened.\n\nDetails for support: {ex.Message}");
        }
    }

    // ---- What shows -------------------------------------------------------------------------------------------------

    /// <summary>Makes the title, toolbar, menus and status bar fit the tab that shows, or the start screen.</summary>
    private void Arrange()
    {
        _arranging = true;
        var document = _current;
        var open = document is not null;
        Title = open ? $"{Path.GetFileName(document!.FilePath)} — {Program}" : Program;
        StartPanel.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        Tabs.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (!open) FillRecent();

        PathText.Text = open ? document!.FilePath : "No file is open";
        PathText.ToolTip = document?.FilePath;
        UpdatedText.Text = document?.UpdatedText ?? "";
        WordsText.Text = document?.WordsText ?? "";
        FindCount.Text = document?.FindCount ?? "";
        ZoomText.Text = $"{Math.Round(_zoom * 100)} %";
        PageButton.IsChecked = document?.ShowsSource != true;
        SourceButton.IsChecked = document?.ShowsSource == true;

        foreach (var control in new Control[] { PageButton, SourceButton, FindBox, FindNextButton, FindItem, FindNextItem, RefreshItem, FolderItem,
                     SaveButton, SaveItem, PrintItem, CopyHtmlItem, CopyMarkdownItem, CloseTabItem })
            control.IsEnabled = open;
        var back = document?.CanGoBack == true;
        BackButton.IsEnabled = back;
        BackButton.ToolTip = back ? "Go back to where you were before you followed a link (Alt+Left)" : "Nothing to go back to: you have not followed a link in this tab yet";
        FindNextButton.ToolTip = open ? "Go to the next place the words appear (F3)" : "Open a file first";
        SaveButton.ToolTip = open ? "Save this document as a web page (HTML), a PDF or Markdown (Ctrl+Shift+S). The file you are reading is not changed" : "Open a file first";
        _arranging = false;
    }

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && !_arranging) _current?.ShowSource(SourceButton.IsChecked == true);
    }

    private void Contents_Click(object sender, RoutedEventArgs e)
    {
        var show = ContentsItem.IsChecked;
        Settings.Change(s => s.ShowContents = show);
        foreach (var document in OpenDocuments) document.ShowContents(show);
    }

    private void Zoom(int step)
    {
        double[] sizes = [.5, .67, .8, .9, 1, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3];
        _zoom = step == 0 ? 1 : step > 0 ? sizes.FirstOrDefault(s => s > _zoom + .01, 3) : sizes.LastOrDefault(s => s < _zoom - .01, .5);
        _current?.SetZoom(_zoom);
        Arrange();
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => Zoom(1);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => Zoom(-1);
    private void ZoomReset_Click(object sender, RoutedEventArgs e) => Zoom(0);

    public static void UseTheme(string theme) =>
        Application.Current.ThemeMode = theme switch { "Light" => ThemeMode.Light, "Dark" => ThemeMode.Dark, _ => ThemeMode.System };

    private void CheckTheme(string theme)
    {
        foreach (var item in new[] { ThemeSystem, ThemeLight, ThemeDark }) item.IsChecked = (string)item.Tag == theme;
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        var theme = (string)((MenuItem)sender).Tag;
        Settings.Change(s => s.Theme = theme);
        UseTheme(theme);
        CheckTheme(theme);
        foreach (var document in OpenDocuments) document.UseThemeAsync(theme).Run();
    }

    // ---- Find -------------------------------------------------------------------------------------------------------

    private void Find_Click(object sender, RoutedEventArgs e) => FocusFind();
    private void FocusFind() { if (_current is null) return; FindBox.Focus(); FindBox.SelectAll(); }
    private void FindNext_Click(object sender, RoutedEventArgs e) => Find(1);
    private void FindBox_TextChanged(object sender, TextChangedEventArgs e) => FindCount.Text = "";

    private void Find(int direction)
    {
        if (_current is null) return;
        if (FindBox.Text.Length == 0) { FocusFind(); return; }
        _current.Words = FindBox.Text;
        _current.FindAsync(FindBox.Text, direction).Run();
    }

    private void FindBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; Find(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1); }
        else if (e.Key == Key.Escape) { e.Handled = true; FindBox.Clear(); _current?.StopFind(); }
    }

    // ---- Save As, Print, Copy -----------------------------------------------------------------------------------------

    private bool _saving;

    /// <summary>One at a time, with the buttons off and the busy pointer, so it cannot be started twice.</summary>
    private async Task BusyAsync(string doing, Func<DocumentView, Task> work)
    {
        if (_current is not { } document || _saving) return;
        _saving = true;
        try { await work(document); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or InvalidOperationException or System.Printing.PrintSystemException)
        {
            Mouse.OverrideCursor = null;
            Tell(ex is UnauthorizedAccessException
                ? $"Windows does not let {Program} write there. Choose another folder, such as Documents."
                : $"{doing} did not finish. If the file is open in another program, close it there and try again.\n\nDetails for support: {ex.Message}");
        }
        finally { _saving = false; Mouse.OverrideCursor = null; }
    }

    private void Save_Click(object sender, RoutedEventArgs e) => SaveAsync().Run();
    private void Print_Click(object sender, RoutedEventArgs e) => PrintAsync().Run();
    private Task SaveAsync() => BusyAsync("Saving", document => Saver.SaveAsync(this, document, path => FindTab(path) is not null));
    private Task PrintAsync() => BusyAsync("Printing", document => Saver.PrintAsync(this, document));

    private void CopyHtml_Click(object sender, RoutedEventArgs e) => BusyAsync("Copying", async document =>
    {
        Mouse.OverrideCursor = Cursors.Wait;
        var (body, notes) = await Saver.BodyAsync(document);
        var content = SavedPage.ContentOnly(body);
        Mouse.OverrideCursor = null;
        Copy(content.Html, "HTML", [.. notes, .. content.Notes]);
    }).Run();

    private void CopyMarkdown_Click(object sender, RoutedEventArgs e) => BusyAsync("Copying", async document =>
    {
        var result = document.Kind == DocumentKind.Markdown ? new MarkdownResult(document.Source, []) : await Task.Run(() => HtmlToMarkdown.Convert(document.Source));
        Copy(result.Markdown, "Markdown", result.Notes);
    }).Run();

    private void Copy(string text, string kind, IReadOnlyList<string> notes)
    {
        Clipboard.SetText(text);
        UpdatedText.Text = $"Copied as {kind}";
        if (notes.Count > 0) Tell($"The document was copied as {kind}. Please note:\n\n• " + string.Join("\n• ", notes));
    }

    // ---- Recent files, drop, closing ----------------------------------------------------------------------------------

    private void FillRecent()
    {
        var recent = Settings.Load().Recent;
        RecentList.ItemsSource = recent.Select(p => new RecentRow(Path.GetFileName(p), Path.GetDirectoryName(p) ?? "", p)).ToList();
        RecentPanel.Visibility = recent.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void FileMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource != sender) return;   // the Recent files submenu opening
        RecentMenu.Items.Clear();
        foreach (var path in Settings.Load().Recent)
        {
            // Two underscores show one; a single one would be taken for an access key.
            var item = new MenuItem { Header = Path.GetFileName(path).Replace("_", "__"), ToolTip = path };
            item.Click += (_, _) => OpenFilesAsync([path]).Run();
            RecentMenu.Items.Add(item);
        }
        RecentMenu.IsEnabled = RecentMenu.Items.Count > 0;
    }

    private void Recent_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkContentElement)sender).DataContext is RecentRow row) OpenFilesAsync([row.Path]).Run();
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) Dispatcher.BeginInvoke(() => OpenFilesAsync(files).Run());
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => (_current?.RefreshAsync()).Run();
    private void Back_Click(object sender, RoutedEventArgs e) => (_current?.GoBackAsync()).Run();
    private void ShowInFolder_Click(object sender, RoutedEventArgs e) { if (_current?.FilePath is { } path) DocumentView.ShowInExplorer(path); }
    private void CloseTab_Click(object sender, RoutedEventArgs e) { if (_current is not null) CloseTab(_current); }
    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void Tell(string message) => MessageBox.Show(this, message, Program, MessageBoxButton.OK, MessageBoxImage.Information);
}
