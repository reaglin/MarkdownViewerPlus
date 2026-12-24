using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MarkdownViewerPlus.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace MarkdownViewerPlus.App;

/// <summary>One window, one document. A second file opens in its own window; a link to another document opens in this one.</summary>
public partial class MainWindow : Window
{
    private const string Program = "MarkdownViewer+";

    private sealed record ContentsRow(string Text, string Id, Thickness Indent);
    private sealed record RecentRow(string Name, string Folder, string Path);
    private sealed record Visit(string Path, double Top);

    private readonly Stack<Visit> _back = new();
    private readonly DispatcherTimer _changed = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private FileSystemWatcher? _watcher;
    private string? _path;
    private RenderedPage? _page;
    private string _html = "";
    private string _source = "";
    private bool _webPictures;
    private bool _fileGone;
    private double _top;
    private double _restoreTop;
    private string? _goTo;
    private bool _ready;
    private bool _fillingContents;
    private int _loading;
    private string _searched = "";

    private static Task<CoreWebView2Environment>? _environment;

    public MainWindow()
    {
        InitializeComponent();
        _changed.Tick += async (_, _) => { _changed.Stop(); await RefreshAsync(); };

        Shortcut(Key.O, ModifierKeys.Control, () => Open_Click(this, new()));
        Shortcut(Key.W, ModifierKeys.Control, Close);
        Shortcut(Key.F, ModifierKeys.Control, FocusFind);
        Shortcut(Key.F3, ModifierKeys.None, () => _ = FindAsync(1));
        Shortcut(Key.F3, ModifierKeys.Shift, () => _ = FindAsync(-1));
        Shortcut(Key.F5, ModifierKeys.None, () => _ = RefreshAsync());
        Shortcut(Key.U, ModifierKeys.Control, () => { if (_path is not null) (PageButton.IsChecked == true ? SourceButton : PageButton).IsChecked = true; });
        Shortcut(Key.Left, ModifierKeys.Alt, () => Back_Click(this, new()));
        foreach (var key in new[] { Key.OemPlus, Key.Add }) Shortcut(key, ModifierKeys.Control, () => Zoom(1));
        foreach (var key in new[] { Key.OemMinus, Key.Subtract }) Shortcut(key, ModifierKeys.Control, () => Zoom(-1));
        foreach (var key in new[] { Key.D0, Key.NumPad0 }) Shortcut(key, ModifierKeys.Control, () => Zoom(0));

        var settings = Settings.Load();
        ContentsItem.IsChecked = settings.ShowContents;
        CheckTheme(settings.Theme);
        FillRecent();
        Arrange();
        View.ZoomFactorChanged += (_, _) => ZoomText.Text = $"{Math.Round(View.ZoomFactor * 100)} %";
        Closed += (_, _) => { _watcher?.Dispose(); _changed.Stop(); View.Dispose(); };
    }

    private void Shortcut(Key key, ModifierKeys modifiers, Action action)
    {
        var command = new RoutedCommand();
        CommandBindings.Add(new CommandBinding(command, (_, _) => action()));
        InputBindings.Add(new KeyBinding(command, key, modifiers));
    }

    // ---- Opening ------------------------------------------------------------------------------------------------

    /// <summary>Shows a file in a new window.</summary>
    public static void ShowFile(string path)
    {
        var window = new MainWindow();
        window.Show();
        _ = window.LoadAsync(path);
    }

    private void OpenHereOrBeside(string path)
    {
        if (_path is null) _ = LoadAsync(path);
        else ShowFile(path);
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open a Markdown or HTML file",
            Filter = "Markdown and HTML files|*.md;*.markdown;*.html;*.htm|Markdown files|*.md;*.markdown|HTML files|*.html;*.htm",
            Multiselect = true,
        };
        if (dialog.ShowDialog(this) != true) return;
        foreach (var file in dialog.FileNames) OpenHereOrBeside(file);
    }

    private void Sample_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = Path.Combine(Settings.Folder, "Sample");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Welcome.md");
            File.WriteAllBytes(path, Resource("Welcome.md"));
            OpenHereOrBeside(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Tell($"The sample could not be opened.\n\nDetails for support: {ex.Message}");
        }
    }

    /// <summary>Reads a file and shows it. When it cannot be read, the window keeps what it had.</summary>
    private async Task<bool> LoadAsync(string path, double top = 0, string? place = null, bool refreshing = false)
    {
        var turn = ++_loading;
        SourceFile file;
        RenderedPage page;
        ViewPage.Prepared view;
        var sameFile = string.Equals(path, _path, StringComparison.OrdinalIgnoreCase);
        var webPictures = _webPictures && sameFile;
        if (!refreshing) Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            (file, page, view) = await Task.Run(() =>
            {
                var f = ReadPatiently(path);
                var p = f.Kind == DocumentKind.Markdown ? MarkdownToHtml.Render(f.Text) : MarkdownToHtml.RenderHtml(f.Text);
                return (f, p, ViewPage.Build(p, webPictures));
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            if (!refreshing) Mouse.OverrideCursor = null;
            if (refreshing) return false;
            Tell(ex switch
            {
                NotSupportedException => ex.Message,
                FileNotFoundException or DirectoryNotFoundException => $"This file is no longer there:\n\n{path}\n\nIt may have been moved, renamed or deleted.",
                UnauthorizedAccessException => $"Windows does not let you read this file:\n\n{path}",
                _ => $"This file could not be read:\n\n{path}\n\nAnother program may be using it. Try again in a moment.\n\nDetails for support: {ex.Message}",
            });
            return false;
        }
        finally
        {
            if (!refreshing) Mouse.OverrideCursor = null;
        }
        if (turn != _loading) return false;   // a newer request has overtaken this one

        _path = file.Path;
        _page = page;
        _html = view.Html;
        _source = file.Text;
        _webPictures = webPictures;
        _fileGone = false;
        _restoreTop = _top = top;
        _goTo = place;

        Title = $"{Path.GetFileName(path)} — {Program}";
        PathText.Text = path;
        PathText.ToolTip = path;
        UpdatedText.Text = $"{(refreshing ? "Updated" : "Read")} {DateTime.Now:t}";
        WordsText.Text = view.Words == 1 ? "1 word" : $"{view.Words:N0} words";
        FillContents(page.Headings);
        var firstLine = SourceText.GetFirstVisibleLineIndex();
        SourceText.Text = _source;
        if (refreshing && firstLine > 0) _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, () => SourceText.ScrollToLine(Math.Min(firstLine, Math.Max(0, SourceText.LineCount - 1))));
        ShowNotice(view.PicturesFromWeb);
        if (!sameFile) Watch(path);
        if (!refreshing) { Settings.Remember(path); FillRecent(); }
        Arrange();
        await NavigateAsync();
        return true;
    }

    /// <summary>A program that is saving the file holds it for a moment, so a locked file is tried again.</summary>
    private static SourceFile ReadPatiently(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return SourceFile.Read(path); }
            catch (IOException ex) when (attempt < 5 && ex is not (FileNotFoundException or DirectoryNotFoundException)) { Thread.Sleep(100 * attempt); }
        }
    }

    // ---- The page view ------------------------------------------------------------------------------------------

    private async Task<bool> StartViewAsync()
    {
        if (View.CoreWebView2 is not null) return true;
        try
        {
            _environment ??= CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Folder, "WebView2"));
            await View.EnsureCoreWebView2Async(await _environment);
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            _environment = null;
            Tell("The page cannot be shown, because Windows' own page viewer (Microsoft Edge WebView2) did not start. The Source view still works.\n\n" +
                 "Installing \"Microsoft Edge WebView2 Runtime\" from Microsoft usually puts this right.\n\nDetails for support: " + ex.Message);
            SourceButton.IsChecked = true;
            return false;
        }

        var core = View.CoreWebView2!;
        if (core.Settings.AreDevToolsEnabled)
        {
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.AddWebResourceRequestedFilter(ViewPage.Host + "*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += Answer;
            // The document can never take the window somewhere else.
            core.NavigationStarting += (_, e) => e.Cancel = e.Uri != ViewPage.Host;
            core.NewWindowRequested += (_, e) => e.Handled = true;
            core.DownloadStarting += (_, e) => e.Cancel = true;
            core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            core.ContextMenuRequested += (_, e) =>
            {
                for (var i = e.MenuItems.Count - 1; i >= 0; i--)
                    if (e.MenuItems[i].Name is not ("copy" or "selectAll")) e.MenuItems.RemoveAt(i);
            };
            core.WebMessageReceived += Message;
            core.ProcessFailed += (_, _) => Dispatcher.BeginInvoke(() =>
                Notice("The page view stopped working.", "Show the page again", () => { try { View.Reload(); } catch (InvalidOperationException) { ShowFile(_path!); Close(); } }));
            core.Profile.PreferredColorScheme = ColorScheme(Settings.Load().Theme);
        }
        return true;
    }

    private async Task NavigateAsync()
    {
        if (!await StartViewAsync()) return;
        _ready = false;
        _searched = "";
        FindCount.Text = "";
        View.CoreWebView2.Navigate(ViewPage.Host);
    }

    /// <summary>Answers every request the page makes: the page, the program's scripts, and pictures on this computer.</summary>
    private void Answer(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        byte[]? body = null;
        var headers = "X-Content-Type-Options: nosniff\nCache-Control: no-store";
        var address = e.Request.Uri;
        if (address == ViewPage.Host)
        {
            body = Encoding.UTF8.GetBytes(_html);
            headers += $"\nContent-Type: text/html; charset=utf-8\nContent-Security-Policy: {ViewPage.ContentPolicy(_webPictures)}";
        }
        else if (address.StartsWith(ViewPage.Host + "app/", StringComparison.Ordinal) && address[(ViewPage.Host.Length + 4)..] is "katex.js" or "mermaid.js" or "page.js")
        {
            body = Resource(address[(ViewPage.Host.Length + 4)..]);
            headers += "\nContent-Type: text/javascript; charset=utf-8";
        }
        else if (address.StartsWith(ViewPage.PictureUrl, StringComparison.Ordinal))
        {
            var picture = SavedPage.FindPicture(Uri.UnescapeDataString(address[ViewPage.PictureUrl.Length..]), Path.GetDirectoryName(_path));
            try
            {
                if (picture is not null) { body = File.ReadAllBytes(picture); headers += $"\nContent-Type: {SavedPage.PictureType(picture)}"; }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* shown as a missing picture */ }
        }
        var environment = View.CoreWebView2.Environment;
        e.Response = body is null
            ? environment.CreateWebResourceResponse(null, 404, "Not found", headers)
            : environment.CreateWebResourceResponse(new MemoryStream(body), 200, "OK", headers);
    }

    private static byte[] Resource(string name)
    {
        using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream(name)!;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private void Message(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var message = JsonDocument.Parse(e.WebMessageAsJson);
        var root = message.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return;
        if (root.TryGetProperty("drop", out _))
        {
            var files = e.AdditionalObjects.OfType<CoreWebView2File>().Select(f => f.Path).ToList();
            Dispatcher.BeginInvoke(() => { foreach (var file in files) OpenHereOrBeside(file); });
            return;
        }
        // Before the page is ready it has not been put back in its place, so its own position means nothing yet.
        if (_ready && root.TryGetProperty("top", out var top)) _top = top.GetDouble();
        if (root.TryGetProperty("ready", out _))
        {
            _ready = true;
            if (_goTo is not null) GoTo(_goTo);
            else if (_restoreTop > 0) Post(new { top = _restoreTop });
            _goTo = null;
        }
        else if (root.TryGetProperty("found", out var found) && !found.GetBoolean())
            UpdatedText.Text = "That link points to a place this document does not have";
        else if (root.TryGetProperty("link", out var link))
        {
            var href = link.GetString()!;
            Dispatcher.BeginInvoke(() => Follow(href));   // a dialog must not open inside the page's own event
        }
    }

    private void Post(object message) => View.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message));

    private void GoTo(string place) => Post(new { place });

    // ---- Links and Back -----------------------------------------------------------------------------------------

    private async void Follow(string href)
    {
        var target = LinkTarget.Resolve(href, Path.GetDirectoryName(_path));
        switch (target.Kind)
        {
            case LinkKind.Place:
                Remember();
                GoTo(target.Value);
                break;
            case LinkKind.Web:
                Start(target.Value);
                break;
            case LinkKind.Document:
                var from = new Visit(_path!, _top);
                if (await LoadAsync(target.Value, place: target.Place)) { _back.Push(from); Arrange(); }
                break;
            case LinkKind.OtherFile:
                if (MessageBox.Show(this, $"MarkdownViewer+ opens only Markdown and HTML files. This link goes to:\n\n{target.Value}\n\nShow it in File Explorer?",
                        Program, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) ShowInExplorer(target.Value);
                break;
            case LinkKind.Missing:
                Tell($"This link goes to a file that is not there:\n\n{target.Value}");
                break;
            default:
                Tell($"This link was not opened, because it does not go to a web page or to a file beside this one:\n\n{target.Value}");
                break;
        }
    }

    private void Remember() { _back.Push(new Visit(_path!, _top)); Arrange(); }

    private async void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_back.Count == 0) return;
        var visit = _back.Pop();
        Arrange();
        if (string.Equals(visit.Path, _path, StringComparison.OrdinalIgnoreCase)) { _top = visit.Top; Post(new { top = visit.Top }); }
        else await LoadAsync(visit.Path, visit.Top);
    }

    private void Start(string address)
    {
        try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Tell($"Windows could not open this link:\n\n{address}\n\nDetails for support: {ex.Message}");
        }
    }

    private static void ShowInExplorer(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false });

    private void ShowInFolder_Click(object sender, RoutedEventArgs e) { if (_path is not null) ShowInExplorer(_path); }

    // ---- The file changing on disk --------------------------------------------------------------------------------

    private void Watch(string path)
    {
        _watcher?.Dispose();
        _watcher = null;
        try
        {
            _watcher = new FileSystemWatcher(Path.GetDirectoryName(path)!, Path.GetFileName(path))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
            };
            // Many editors save by writing a new file and renaming it, so every kind of change counts. The short wait
            // joins the several events one save makes.
            void Soon() => Dispatcher.BeginInvoke(() => { _changed.Stop(); _changed.Start(); });
            _watcher.Changed += (_, _) => Soon();
            _watcher.Created += (_, _) => Soon();
            _watcher.Deleted += (_, _) => Soon();
            _watcher.Renamed += (_, _) => Soon();
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            // Some network folders cannot be watched. F5 still works.
            _watcher?.Dispose();
            _watcher = null;
        }
    }

    private async Task RefreshAsync()
    {
        if (_path is null) return;
        if (!File.Exists(_path))
        {
            _fileGone = true;
            ShowNotice(0);
            return;
        }
        if (!await LoadAsync(_path, _top, refreshing: true)) UpdatedText.Text = "The file changed but could not be read; press F5 to try again";
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = RefreshAsync();

    // ---- The notice above the page --------------------------------------------------------------------------------

    private Action? _noticeAction;

    private void ShowNotice(int picturesFromWeb)
    {
        if (_fileGone)
            Notice("This file has been moved, renamed or deleted. You are reading the last version that was here.", null, null);
        else if (picturesFromWeb > 0 && !_webPictures)
            Notice(picturesFromWeb == 1
                    ? "1 picture is on the web and not shown. Showing it tells that website that you opened this file."
                    : $"{picturesFromWeb} pictures are on the web and not shown. Showing them tells those websites that you opened this file.",
                picturesFromWeb == 1 ? "Show the picture" : "Show the pictures", () => { _webPictures = true; _ = LoadAsync(_path!, _top, refreshing: true); });
        else NoticeBar.Visibility = Visibility.Collapsed;
    }

    private void Notice(string text, string? button, Action? action)
    {
        NoticeText.Text = text;
        NoticeButton.Content = button;
        NoticeButton.ToolTip = button;
        NoticeButton.Visibility = button is null ? Visibility.Collapsed : Visibility.Visible;
        _noticeAction = action;
        NoticeBar.Visibility = Visibility.Visible;
    }

    private void Notice_Click(object sender, RoutedEventArgs e) { NoticeBar.Visibility = Visibility.Collapsed; _noticeAction?.Invoke(); }

    // ---- Contents -------------------------------------------------------------------------------------------------

    private void FillContents(IReadOnlyList<Heading> headings)
    {
        _fillingContents = true;
        var first = headings.Count == 0 ? 1 : headings.Min(h => h.Level);
        ContentsList.ItemsSource = headings.Select(h => new ContentsRow(h.Text, h.Id, new Thickness((h.Level - first) * 14, 0, 0, 0))).ToList();
        NoHeadings.Visibility = headings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _fillingContents = false;
    }

    private void Contents_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_fillingContents && Mouse.LeftButton != MouseButtonState.Pressed) GoToSelected();
    }

    private void Contents_MouseUp(object sender, MouseButtonEventArgs e)
    {
        // Also when the heading is already selected: the person may have scrolled away from it.
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(ContentsList, source) is ListBoxItem) GoToSelected();
    }

    private void GoToSelected()
    {
        if (ContentsList.SelectedItem is not ContentsRow row) return;
        PageButton.IsChecked = true;
        GoTo(row.Id);
    }

    private void Contents_Click(object sender, RoutedEventArgs e)
    {
        var show = ContentsItem.IsChecked;
        Settings.Change(s => s.ShowContents = show);
        Arrange();
    }

    // ---- What shows -----------------------------------------------------------------------------------------------

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        _searched = "";
        FindCount.Text = "";
        Arrange();
    }

    /// <summary>Shows and enables what fits the state: no file, the page, or the source.</summary>
    private void Arrange()
    {
        var open = _path is not null;
        var page = PageButton.IsChecked == true;
        StartPanel.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        View.Visibility = open && page ? Visibility.Visible : Visibility.Hidden;
        SourceText.Visibility = open && !page ? Visibility.Visible : Visibility.Collapsed;

        var contents = open && ContentsItem.IsChecked;
        if (contents != (ContentsPanel.Visibility == Visibility.Visible) || !IsLoaded)
        {
            ContentsPanel.Visibility = Splitter.Visibility = contents ? Visibility.Visible : Visibility.Collapsed;
            ContentsColumn.Width = contents ? new GridLength(240) : new GridLength(0);
        }

        const string none = "Open a file first";
        foreach (var control in new Control[] { PageButton, SourceButton, FindBox, FindNextButton, FindItem, FindNextItem, RefreshItem, FolderItem })
            control.IsEnabled = open;
        BackButton.IsEnabled = _back.Count > 0;
        BackButton.ToolTip = _back.Count > 0 ? "Go back to where you were before you followed a link (Alt+Left)" : "Nothing to go back to: you have not followed a link yet";
        FindNextButton.ToolTip = open ? "Go to the next place the words appear (F3)" : none;
    }

    private void Zoom(int step)
    {
        double[] sizes = [.5, .67, .8, .9, 1, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3];
        var now = View.ZoomFactor;
        View.ZoomFactor = step == 0 ? 1 : step > 0 ? sizes.FirstOrDefault(s => s > now + .01, 3) : sizes.LastOrDefault(s => s < now - .01, .5);
        SourceText.FontSize = 14 * View.ZoomFactor;
        ZoomText.Text = $"{Math.Round(View.ZoomFactor * 100)} %";
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => Zoom(1);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => Zoom(-1);
    private void ZoomReset_Click(object sender, RoutedEventArgs e) => Zoom(0);

    public static void UseTheme(string theme) =>
        Application.Current.ThemeMode = theme switch { "Light" => ThemeMode.Light, "Dark" => ThemeMode.Dark, _ => ThemeMode.System };

    private static CoreWebView2PreferredColorScheme ColorScheme(string theme) => theme switch
    {
        "Light" => CoreWebView2PreferredColorScheme.Light,
        "Dark" => CoreWebView2PreferredColorScheme.Dark,
        _ => CoreWebView2PreferredColorScheme.Auto,
    };

    private void CheckTheme(string theme)
    {
        foreach (var item in new[] { ThemeSystem, ThemeLight, ThemeDark }) item.IsChecked = (string)item.Tag == theme;
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        var theme = (string)((MenuItem)sender).Tag;
        Settings.Change(s => s.Theme = theme);
        UseTheme(theme);
        foreach (var window in Application.Current.Windows.OfType<MainWindow>())
        {
            window.CheckTheme(theme);
            if (window.View.CoreWebView2 is not { } core) continue;
            core.Profile.PreferredColorScheme = ColorScheme(theme);
            window._restoreTop = window._top;
            _ = window.NavigateAsync();   // diagrams are drawn again in the new colours
        }
    }

    // ---- Find -----------------------------------------------------------------------------------------------------

    private void Find_Click(object sender, RoutedEventArgs e) => FocusFind();
    private void FocusFind() { if (_path is null) return; FindBox.Focus(); FindBox.SelectAll(); }
    private void FindNext_Click(object sender, RoutedEventArgs e) => _ = FindAsync(1);
    private void FindBox_TextChanged(object sender, TextChangedEventArgs e) => FindCount.Text = "";

    private void FindBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; _ = FindAsync(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1); }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            FindBox.Clear();
            _searched = "";
            View.CoreWebView2?.Find.Stop();
            if (PageButton.IsChecked == true) View.Focus(); else SourceText.Focus();
        }
    }

    /// <summary>A search moves the focus to the source, so Enter goes on searching from there.</summary>
    private void Source_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || FindBox.Text.Length == 0) return;
        e.Handled = true;
        _ = FindAsync(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1);
    }

    private async Task FindAsync(int direction)
    {
        var words = FindBox.Text;
        if (_path is null) return;
        if (words.Length == 0) { FocusFind(); return; }
        if (PageButton.IsChecked != true) { FindInSource(words, direction); return; }
        if (View.CoreWebView2 is not { } core) return;

        if (_searched != words)
        {
            var options = core.Environment.CreateFindOptions();
            options.FindTerm = words;
            options.ShouldHighlightAllMatches = true;
            options.SuppressDefaultFindDialog = true;
            core.Find.Stop();
            await core.Find.StartAsync(options);
            _searched = words;
        }
        else if (direction > 0) core.Find.FindNext();
        else core.Find.FindPrevious();
        await Task.Delay(60);   // the count arrives just after the search
        ShowCount(core.Find.ActiveMatchIndex, core.Find.MatchCount);
    }

    private void FindInSource(string words, int direction)
    {
        var text = SourceText.Text;
        var places = new List<int>();
        for (var at = text.IndexOf(words, StringComparison.CurrentCultureIgnoreCase); at >= 0;
             at = text.IndexOf(words, at + words.Length, StringComparison.CurrentCultureIgnoreCase)) places.Add(at);
        if (places.Count == 0) { ShowCount(0, 0); return; }
        var from = SourceText.SelectionStart;
        var started = _searched == words;
        var index = direction > 0 ? places.FindIndex(p => started ? p > from : p >= from) : places.FindLastIndex(p => p < from);
        if (index < 0) index = direction > 0 ? 0 : places.Count - 1;
        _searched = words;
        SourceText.Focus();   // the text box marks its selection only while it has the focus
        SourceText.Select(places[index], words.Length);
        SourceText.ScrollToLine(SourceText.GetLineIndexFromCharacterIndex(places[index]));
        ShowCount(index + 1, places.Count);
    }

    private void ShowCount(int index, int count) => FindCount.Text = count == 0 ? "Not found" : $"{Math.Max(1, index)} of {count}";

    // ---- Recent files, drop, closing ------------------------------------------------------------------------------

    private void FillRecent()
    {
        var recent = Settings.Load().Recent;
        RecentList.ItemsSource = recent.Select(p => new RecentRow(Path.GetFileName(p), Path.GetDirectoryName(p) ?? "", p)).ToList();
        RecentPanel.Visibility = recent.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void FileMenu_Opened(object sender, RoutedEventArgs e)
    {
        RecentMenu.Items.Clear();
        foreach (var path in Settings.Load().Recent)
        {
            // Two underscores show one; a single one would be taken for an access key.
            var item = new MenuItem { Header = Path.GetFileName(path).Replace("_", "__"), ToolTip = path };
            item.Click += (_, _) => OpenHereOrBeside(path);
            RecentMenu.Items.Add(item);
        }
        RecentMenu.IsEnabled = RecentMenu.Items.Count > 0;
    }

    private void Recent_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkContentElement)sender).DataContext is RecentRow row) OpenHereOrBeside(row.Path);
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        Dispatcher.BeginInvoke(() => { foreach (var file in files) OpenHereOrBeside(file); });
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Tell(string message) => MessageBox.Show(this, message, Program, MessageBoxButton.OK, MessageBoxImage.Information);
}
