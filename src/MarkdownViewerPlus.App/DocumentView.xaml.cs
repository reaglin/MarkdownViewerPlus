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

namespace MarkdownViewerPlus.App;

/// <summary>One open document: its page, its source, its contents list and the notice above it. The window has one per tab.
/// A link to another document opens in the same tab, with Back.</summary>
public partial class DocumentView : UserControl
{
    public const string Program = "MarkdownViewer+";

    private sealed record ContentsRow(string Text, string Id, Thickness Indent);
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

    private bool _active;
    private bool _navigateLater;
    private bool _focusWhenReady;
    private double _zoom = 1;
    private TaskCompletionSource<Drawings>? _drawing;

    private static Task<CoreWebView2Environment>? _environment;

    /// <summary>Something the toolbar or the status bar shows has changed.</summary>
    public event Action<DocumentView>? Changed;
    /// <summary>Files were dropped on the page.</summary>
    public event Action<IReadOnlyList<string>>? Dropped;
    public event Action<double>? Zoomed;

    public string? FilePath => _path;
    public DocumentKind Kind { get; private set; }
    public RenderedPage? Page => _page;
    public string Source => _source;
    public bool ShowsWebPictures => _webPictures;
    public bool ShowsSource { get; private set; }
    public bool CanGoBack => _back.Count > 0;
    public string UpdatedText { get; private set; } = "";
    public string WordsText { get; private set; } = "";
    public string FindCount { get; private set; } = "";

    /// <summary>The words the Find box holds; the source view needs them when Enter is pressed there.</summary>
    public string Words { get; set; } = "";

    public DocumentView()
    {
        InitializeComponent();
        _changed.Tick += async (_, _) => { _changed.Stop(); await RefreshAsync(); };
        View.ZoomFactorChanged += (_, _) => { if (_active) Zoomed?.Invoke(View.ZoomFactor); };
    }

    /// <summary>Its tab was chosen, or another one was. A page is first made when its tab is shown.</summary>
    public async void SetActive(bool active)
    {
        _active = active;
        Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        if (active && _navigateLater) { _navigateLater = false; await NavigateAsync(); }
    }

    public void Close()
    {
        _loading++;
        _watcher?.Dispose();
        _changed.Stop();
        View.Dispose();
    }

    /// <summary>Gives the keyboard to the page or the source, so that arrows and Page Down scroll it.</summary>
    public void FocusContent()
    {
        if (ShowsSource) SourceText.Focus();
        else if (View.CoreWebView2 is not null) View.Focus();
        else _focusWhenReady = true;
    }

    public void ShowSource(bool source)
    {
        if (ShowsSource == source) return;
        ShowsSource = source;
        _searched = "";
        FindCount = "";
        View.Visibility = source ? Visibility.Hidden : Visibility.Visible;
        SourceText.Visibility = source ? Visibility.Visible : Visibility.Collapsed;
        Changed?.Invoke(this);
    }

    public void ShowContents(bool show)
    {
        ContentsPanel.Visibility = Splitter.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ContentsColumn.Width = show ? new GridLength(240) : new GridLength(0);
    }

    public void SetZoom(double zoom)
    {
        _zoom = zoom;
        SourceText.FontSize = 14 * zoom;
        if (Math.Abs(View.ZoomFactor - zoom) > .001) View.ZoomFactor = zoom;
    }

    /// <summary>Diagrams are drawn again in the new colors.</summary>
    public async Task UseThemeAsync(string theme)
    {
        if (View.CoreWebView2 is not { } core) return;
        core.Profile.PreferredColorScheme = ColorScheme(theme);
        _restoreTop = _top;
        await NavigateAsync();
    }

    private static CoreWebView2PreferredColorScheme ColorScheme(string theme) => theme switch
    {
        "Light" => CoreWebView2PreferredColorScheme.Light,
        "Dark" => CoreWebView2PreferredColorScheme.Dark,
        _ => CoreWebView2PreferredColorScheme.Auto,
    };

    public static Task<CoreWebView2Environment> EnvironmentAsync() => _environment ??= FreeEnvironmentAsync();

    /// <summary>After this program was stopped by force, Windows can keep the page viewer's folder busy for a while, and a
    /// page view started there never appears and gives no error. So each folder is tried first, with a view nobody sees.</summary>
    private static async Task<CoreWebView2Environment> FreeEnvironmentAsync()
    {
        foreach (var folder in new[] { "WebView2", "WebView2-2" })
        {
            CoreWebView2Environment environment;
            try { environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Folder, folder)); }
            catch (Exception ex) when (ex is not WebView2RuntimeNotFoundException) { continue; }
            var trial = environment.CreateCoreWebView2ControllerAsync(new IntPtr(-3));   // HWND_MESSAGE: no window
            // A trial that ends late, after its folder was given up, is closed then.
            var closing = trial.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Close(); else _ = t.Exception; },
                CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
            if (await Task.WhenAny(closing, Task.Delay(5_000)) == closing && trial.IsCompletedSuccessfully) return environment;
        }
        throw new InvalidOperationException("The page viewer's folder is in use. Close MarkdownViewer+, wait a minute and open it again.");
    }

    /// <summary>The page's body with its formulas and diagrams drawn, for a saved page. The page view draws them, always
    /// in light colors. Null when it could not.</summary>
    public async Task<string?> DrawnBodyAsync()
    {
        var body = _page!.BodyHtml;
        if (!SavedPage.HasDrawings(body)) return body;
        for (var i = 0; !_ready && i < 100; i++) await Task.Delay(100);
        if (!_ready || View.CoreWebView2 is null) return null;
        _drawing = new TaskCompletionSource<Drawings>();
        Post(new { draw = true });
        if (await Task.WhenAny(_drawing.Task, Task.Delay(30_000)) != _drawing.Task) return null;
        return SavedPage.WithDrawings(body, await _drawing.Task);
    }

    /// <summary>Reads a file and shows it. When it cannot be read, the window keeps what it had.</summary>
    public async Task<bool> LoadAsync(string path, double top = 0, string? place = null, bool refreshing = false, Window? owner = null)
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
            Tell(owner, ex switch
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
        Kind = file.Kind;
        _page = page;
        _html = view.Html;
        _source = file.Text;
        _webPictures = webPictures;
        _fileGone = false;
        _restoreTop = _top = top;
        _goTo = place;

        UpdatedText = $"{(refreshing ? "Updated" : "Read")} {DateTime.Now:t}";
        WordsText = view.Words == 1 ? "1 word" : $"{view.Words:N0} words";
        FillContents(page.Headings);
        var firstLine = SourceText.GetFirstVisibleLineIndex();
        SourceText.Text = _source;
        if (refreshing && firstLine > 0) _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, () => SourceText.ScrollToLine(Math.Min(firstLine, Math.Max(0, SourceText.LineCount - 1))));
        ShowNotice(view.PicturesFromWeb);
        if (!sameFile) Watch(path);
        if (!refreshing) Settings.Remember(path);
        Changed?.Invoke(this);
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
            await View.EnsureCoreWebView2Async(await EnvironmentAsync());
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            _environment = null;
            Tell("The page cannot be shown, because Windows' own page viewer (Microsoft Edge WebView2) did not start. The Source view still works.\n\n" +
                 "Installing \"Microsoft Edge WebView2 Runtime\" from Microsoft usually puts this right.\n\nDetails for support: " + ex.Message);
            ShowSource(true);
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
                Notice("The page view stopped working.", "Show the page again", () => { try { View.Reload(); } catch (InvalidOperationException) { Tell("Close this tab and open the file again."); } }));
            core.Profile.PreferredColorScheme = ColorScheme(Settings.Load().Theme);
        }
        return true;
    }

    private async Task NavigateAsync()
    {
        // The page viewer can only start in a tab that is showing.
        if (!_active) { _navigateLater = true; return; }
        if (!await StartViewAsync()) return;
        View.ZoomFactor = _zoom;
        _ready = false;
        _searched = "";
        FindCount = "";
        Changed?.Invoke(this);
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

    public static byte[] Resource(string name)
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
            Dispatcher.BeginInvoke(() => Dropped?.Invoke(files));
            return;
        }
        if (root.TryGetProperty("drawn", out var drawn))
        {
            List<string?> List(string name) => drawn.GetProperty(name).EnumerateArray().Select(d => d.GetString()).ToList();
            _drawing?.TrySetResult(new Drawings(List("formulas"), List("diagrams")));
            return;
        }
        // Before the page is ready it has not been put back in its place, so its own position means nothing yet.
        if (_ready && root.TryGetProperty("top", out var top)) _top = top.GetDouble();
        if (root.TryGetProperty("ready", out _))
        {
            _ready = true;
            if (_focusWhenReady && _active && Window.GetWindow(this)?.IsActive == true) View.Focus();
            _focusWhenReady = false;
            if (_goTo is not null) GoTo(_goTo);
            else if (_restoreTop > 0) Post(new { top = _restoreTop });
            _goTo = null;
        }
        else if (root.TryGetProperty("found", out var found) && !found.GetBoolean())
        {
            UpdatedText = "That link points to a place this document does not have";
            Changed?.Invoke(this);
        }
        else if (root.TryGetProperty("link", out var link))
        {
            var href = link.GetString()!;
            Dispatcher.BeginInvoke(() => Follow(href));   // a dialog must not open inside the page's own event
        }
    }

    private void Post(object message) => View.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message));

    /// <summary>Goes to a heading, now or as soon as the page is there.</summary>
    public void GoTo(string place)
    {
        if (_ready) Post(new { place }); else _goTo = place;
    }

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
                if (await LoadAsync(target.Value, place: target.Place)) { _back.Push(from); Changed?.Invoke(this); }
                break;
            case LinkKind.OtherFile:
                if (MessageBox.Show(Window.GetWindow(this)!, $"MarkdownViewer+ opens only Markdown and HTML files. This link goes to:\n\n{target.Value}\n\nShow it in File Explorer?",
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

    private void Remember() { _back.Push(new Visit(_path!, _top)); Changed?.Invoke(this); }

    public async Task GoBackAsync()
    {
        if (_back.Count == 0) return;
        var visit = _back.Pop();
        Changed?.Invoke(this);
        if (string.Equals(visit.Path, _path, StringComparison.OrdinalIgnoreCase)) { _top = visit.Top; Post(new { top = visit.Top }); }
        else await LoadAsync(visit.Path, visit.Top);
    }

    private void Start(string address) => OpenInBrowser(Window.GetWindow(this)!, address);

    public static void OpenInBrowser(Window owner, string address)
    {
        try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(owner, $"Windows could not open this link:\n\n{address}\n\nDetails for support: {ex.Message}", Program, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public static void ShowInExplorer(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false });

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

    public async Task RefreshAsync()
    {
        if (_path is null) return;
        if (!File.Exists(_path))
        {
            _fileGone = true;
            ShowNotice(0);
            return;
        }
        if (!await LoadAsync(_path, _top, refreshing: true)) 
        {
            UpdatedText = "The file changed but could not be read; press F5 to try again";
            Changed?.Invoke(this);
        }
    }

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
                picturesFromWeb == 1 ? "Show the picture" : "Show the pictures", () => { _webPictures = true; LoadAsync(_path!, _top, refreshing: true).Run(); });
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
        ShowSource(false);
        GoTo(row.Id);
    }

    // ---- Find -----------------------------------------------------------------------------------------------------

    /// <summary>A search moves the focus to the source, so Enter goes on searching from there.</summary>
    private void Source_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Words.Length == 0) return;
        e.Handled = true;
        FindAsync(Words, Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1).Run();
    }

    public void StopFind()
    {
        _searched = "";
        FindCount = "";
        View.CoreWebView2?.Find.Stop();
        if (ShowsSource) SourceText.Focus(); else View.Focus();
        Changed?.Invoke(this);
    }

    public async Task FindAsync(string words, int direction)
    {
        if (ShowsSource) { FindInSource(words, direction); return; }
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

    private void ShowCount(int index, int count)
    {
        FindCount = count == 0 ? "Not found" : $"{Math.Max(1, index)} of {count}";
        Changed?.Invoke(this);
    }

    private void Tell(string message) => Tell(null, message);

    /// <param name="owner">The window, while this document is not in it yet.</param>
    private void Tell(Window? owner, string message) => MessageBox.Show(owner ?? Window.GetWindow(this)!, message, Program, MessageBoxButton.OK, MessageBoxImage.Information);
}
