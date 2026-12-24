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

    private DocumentView? _current;
    private bool _arranging;
    private Dictionary<Control, object>? _needsFile;
    private double _zoom = 1;

    public MainWindow()
    {
        InitializeComponent();
        Shortcut(Key.O, ModifierKeys.Control, Open);
        Shortcut(Key.R, ModifierKeys.Control, ShowRecent);
        Shortcut(Key.F1, ModifierKeys.None, ShowHelp);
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
        StartRecent.Chosen += paths => OpenRecentAsync(paths).Run();
        Loaded += (_, _) => { if (_current is null && StartRecent.HasFiles) StartRecent.FocusSearch(); };
        PreviewKeyDown += MenuKeys;
        Arrange();
        Closed += (_, _) => { foreach (var document in OpenDocuments) document.Close(); };
    }

    private void Shortcut(Key key, ModifierKeys modifiers, Action action)
    {
        var command = new RoutedCommand();
        CommandBindings.Add(new CommandBinding(command, (_, _) => action()));
        InputBindings.Add(new KeyBinding(command, key, modifiers));
    }

    /// <summary>Alt+F, Alt+H and F10 open the menus from inside the page too: the page takes these keys, and Windows' own handling never sees them.</summary>
    private void MenuKeys(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is not Microsoft.Web.WebView2.Wpf.WebView2) return;
        // The page passes a key on as itself, not as Key.System with a SystemKey.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var items = MainMenu.Items.OfType<MenuItem>().ToList();
        var item = key == Key.F10 && Keyboard.Modifiers == ModifierKeys.None ? items[0]
            : Keyboard.Modifiers == ModifierKeys.Alt ? items.Find(m => ((string)m.Header).Contains("_" + key, StringComparison.OrdinalIgnoreCase)) : null;
        if (item is null) return;
        e.Handled = true;
        item.Focus();
        if (key != Key.F10) item.IsSubmenuOpen = true;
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

    private void NameTabs()
    {
        var tabs = OpenTabs;
        foreach (var (tab, title) in tabs.Zip(FileNames.Distinguish(tabs.ConvertAll(t => t.FilePath!)))) tab.Rename(title);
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
        if (_current is null) { if (StartRecent.HasFiles) StartRecent.FocusSearch(); else StartOpen.Focus(); }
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

    private void Sample_Click(object sender, RoutedEventArgs e) => ShowOwnFileAsync("Welcome.md").Run();

    // ---- What shows -------------------------------------------------------------------------------------------------

    /// <summary>Makes the title, toolbar, menus and status bar fit the tab that shows, or the start screen.</summary>
    private void Arrange()
    {
        _arranging = true;
        var document = _current;
        var open = document is not null;
        Title = open ? $"{Path.GetFileName(document!.FilePath)} — {FileNames.Tail(document.FilePath!, 2)} — {Program}" : Program;
        StartPanel.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        Tabs.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (!open)
        {
            StartRecent.Fill();
            // Someone who has files knows the program, and the list needs the room.
            StartIntro.Visibility = StartRecent.HasFiles ? Visibility.Collapsed : Visibility.Visible;
        }

        PathText.Text = open ? document!.FilePath : "No file is open";
        PathText.ToolTip = document?.FilePath;
        UpdatedText.Text = document?.UpdatedText ?? "";
        WordsText.Text = document?.WordsText ?? "";
        FindCount.Text = document?.FindCount ?? "";
        ZoomText.Text = $"{Math.Round(_zoom * 100)} %";
        PageButton.IsChecked = document?.ShowsSource != true;
        SourceButton.IsChecked = document?.ShowsSource == true;

        // A control that is off says why.
        foreach (var control in _needsFile ??= new Control[] { PageButton, SourceButton, FindBox, FindNextButton, FindItem, FindNextItem, RefreshItem, FolderItem,
                     SaveButton, SaveItem, PrintItem, CopyHtmlItem, CopyMarkdownItem, CloseTabItem }.ToDictionary(c => c, c => c.ToolTip))
        {
            control.Key.IsEnabled = open;
            control.Key.ToolTip = open ? control.Value : "Open a file first";
        }
        var back = document?.CanGoBack == true;
        BackButton.IsEnabled = back;
        BackButton.ToolTip = back ? "Go back to where you were before you followed a link (Alt+Left)" : "Nothing to go back to: you have not followed a link in this tab yet";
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

    private void FileMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource != sender) return;   // the Recent files submenu opening
        RecentMenu.Items.Clear();
        var paths = Settings.Recent.Load().Take(15).Select(r => r.Path).ToList();
        foreach (var (path, folder) in paths.Zip(FileNames.ShortFolders(paths)))
        {
            // Two underscores show one; a single one would be taken for an access key.
            var item = new MenuItem { Header = $"{Path.GetFileName(path)} — {folder}".Replace("_", "__"), ToolTip = path };
            item.Click += (_, _) => OpenRecentAsync([path]).Run();
            RecentMenu.Items.Add(item);
        }
        if (paths.Count > 0) RecentMenu.Items.Add(new Separator());
        var all = new MenuItem { Header = "_All recent files…", InputGestureText = "Ctrl+R", ToolTip = "Find a file in the whole list" };
        all.Click += (_, _) => ShowRecent();
        RecentMenu.Items.Add(all);
    }

    private void MakeDefault_Click(object sender, RoutedEventArgs e)
    {
        const string title = Program + " — Default for .md files";
        if (DefaultProgram.IsDefault())
        {
            MessageBox.Show(this, $"{Program} is already the default: a double-click on a .md file opens it here.", title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show(this, $"Then a double-click on a .md file opens it in {Program}.\n\nWindows wants you to choose this yourself. After you press OK, Windows Settings opens:\n\n" +
                $"1.  Under {Program}, click \".md\".\n2.  Choose {Program}, and press \"Set default\".\n3.  You can do the same for \".markdown\".",
                title, MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) return;
        try { DocumentView.OpenInBrowser(this, DefaultProgram.Offer()); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Tell($"Windows did not let {Program} add itself to the list of programs. You can still right-click a .md file and choose Open with.\n\nDetails for support: {ex.Message}");
        }
    }

    private void AllRecent_Click(object sender, RoutedEventArgs e) => ShowRecent();

    private void ShowRecent()
    {
        var window = new RecentWindow(this);
        if (window.ShowDialog() == true) OpenRecentAsync(window.Paths).Run();
    }

    /// <summary>Opens files from the list. One that is gone can be taken off it.</summary>
    private async Task OpenRecentAsync(IReadOnlyList<string> paths)
    {
        var there = await Task.Run(() => paths.Where(File.Exists).ToList());
        var gone = paths.Except(there).ToList();
        if (gone.Count > 0 && MessageBox.Show(this, $"{(gone.Count == 1 ? "This file is" : "These files are")} no longer there. {(gone.Count == 1 ? "It" : "They")} may have been moved, renamed or deleted, or the drive is not connected.\n\n" +
                $"{string.Join('\n', gone.Take(12))}{(gone.Count > 12 ? "\n…" : "")}\n\nTake {(gone.Count == 1 ? "it" : "them")} off the list of recent files?", $"{Program} — Recent files",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            Settings.Recent.Remove(gone);
            if (_current is null) StartRecent.Fill();
        }
        await OpenFilesAsync(there);
    }

    // ---- Help ---------------------------------------------------------------------------------------------------------

    private void Help_Click(object sender, RoutedEventArgs e) => ShowHelp();

    /// <summary>The help is a Markdown file, shown in a tab at the part about what is on the screen.</summary>
    private void ShowHelp() =>
        ShowOwnFileAsync("MarkdownViewer+ help.md", _current is null ? "opening-files" : _current.ShowsSource ? "the-source" : "reading-a-document").Run();

    private async Task ShowOwnFileAsync(string name, string? place = null)
    {
        var path = Path.Combine(Settings.Folder, "Help", name);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (FindTab(path) is null) File.WriteAllBytes(path, DocumentView.Resource(name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Tell($"This could not be opened.\n\nDetails for support: {ex.Message}");
            return;
        }
        await OpenFilesAsync([path]);
        if (place is not null && FindTab(path) is { } tab) tab.Document.GoTo(place);
    }

    private void WebHelp_Click(object sender, RoutedEventArgs e) => DocumentView.OpenInBrowser(this, "https://softwareplus.ai/markdownviewer/");
    private void Feedback_Click(object sender, RoutedEventArgs e) =>
        DocumentView.OpenInBrowser(this, $"https://softwareplus.ai/feedback/?program=markdownviewer&version={StoreUpdates.CurrentVersion}");
    private void Update_Click(object sender, RoutedEventArgs e) => StoreUpdates.CheckAsync(this).Run();
    private void About_Click(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow(this);
        about.ShowDialog();
        if (about.ShowParts) ShowOwnFileAsync("Open-source parts.md").Run();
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
