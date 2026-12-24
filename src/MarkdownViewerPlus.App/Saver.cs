using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using MarkdownViewerPlus.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace MarkdownViewerPlus.App;

/// <summary>Save As and Print. A new file is always written; a file that is open here is never written over.</summary>
public static class Saver
{
    private enum As { WebPage, Content, PdfLetter, PdfA4, Markdown }

    private static readonly Dictionary<As, (string Name, string Extension)> Types = new()
    {
        [As.WebPage] = ("Web page, complete with its pictures (*.html)", ".html"),
        [As.Content] = ("Web page, only the content, to paste into a website or LMS (*.html)", ".html"),
        [As.PdfLetter] = ("PDF, Letter paper (*.pdf)", ".pdf"),
        [As.PdfA4] = ("PDF, A4 paper (*.pdf)", ".pdf"),
        [As.Markdown] = ("Markdown (*.md)", ".md"),
    };

    public static async Task SaveAsync(Window owner, DocumentView document, Func<string, bool> isOpenHere)
    {
        // The useful type first: a web page for Markdown, Markdown for a web page.
        As[] order = document.Kind == DocumentKind.Markdown
            ? [As.WebPage, As.Content, As.PdfLetter, As.PdfA4, As.Markdown]
            : [As.Markdown, As.PdfLetter, As.PdfA4, As.WebPage, As.Content];
        var dialog = new SaveFileDialog
        {
            Title = "Save this document as a web page, a PDF or Markdown",
            InitialDirectory = Path.GetDirectoryName(document.FilePath),
            FileName = Path.GetFileNameWithoutExtension(document.FilePath),
            Filter = string.Join('|', order.Select(t => $"{Types[t].Name}|*{Types[t].Extension}")),
        };
        string path;
        while (true)
        {
            if (dialog.ShowDialog(owner) != true) return;
            path = Path.GetFullPath(dialog.FileName!);
            if (!isOpenHere(path)) break;
            MessageBox.Show(owner, $"\"{Path.GetFileName(path)}\" is open here, and {DocumentView.Program} never changes a file you are reading.\n\nPlease type another name.",
                $"{DocumentView.Program} — Save As", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // Someone may type "notes.pdf" and leave the type alone. The name they typed is what they want.
        var type = order[Math.Clamp(dialog.FilterIndex, 1, order.Length) - 1];
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension != Types[type].Extension)
            type = extension switch { ".pdf" => As.PdfLetter, ".html" or ".htm" => As.WebPage, ".md" or ".markdown" => As.Markdown, _ => type };

        IReadOnlyList<string> notes;
        if (type == As.Markdown)
        {
            var result = document.Kind == DocumentKind.Markdown ? new MarkdownResult(document.Source, []) : await Task.Run(() => HtmlToMarkdown.Convert(document.Source, NewFolder(path)));
            if (document.Kind == DocumentKind.Html && new PreviewWindow(owner, result, path).ShowDialog() != true) return;
            foreach (var (picture, bytes) in result.Pictures)
            {
                var file = Path.Combine(Path.GetDirectoryName(path)!, picture);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                await File.WriteAllBytesAsync(file, bytes);
            }
            await File.WriteAllTextAsync(path, result.Markdown, new UTF8Encoding(false));
            notes = result.Notes;
        }
        else
        {
            Mouse.OverrideCursor = Cursors.Wait;
            var (body, bodyNotes) = await BodyAsync(document);
            if (type is As.WebPage or As.Content)
            {
                var saved = type == As.Content ? SavedPage.ContentOnly(body) : await CompleteAsync(document, body, PageUse.File);
                await File.WriteAllTextAsync(path, saved.Html, new UTF8Encoding(false));
                notes = [.. bodyNotes, .. saved.Notes];
            }
            else
            {
                var saved = await CompleteAsync(document, body, document.ShowsWebPictures ? PageUse.PaperWithWebPictures : PageUse.Paper);
                await WithPaperPageAsync(owner, saved.Html, document.ShowsWebPictures, async core =>
                {
                    var settings = PaperSettings(core);
                    (settings.PageWidth, settings.PageHeight) = type == As.PdfA4 ? (8.27, 11.69) : (8.5, 11);
                    if (!await core.PrintToPdfAsync(path, settings)) throw new IOException("The PDF could not be written.");
                });
                notes = [.. bodyNotes, .. saved.Notes];
            }
            Mouse.OverrideCursor = null;
        }
        new SavedWindow(owner, path, notes).ShowDialog();
    }

    /// <summary>A name for the picture folder that is not taken, so nothing already there is written over.</summary>
    private static string NewFolder(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path) + "-pictures";
        for (var n = 1; ; n++)
        {
            var free = n == 1 ? name : $"{name}-{n}";
            var full = Path.Combine(Path.GetDirectoryName(path)!, free);
            if (!Directory.Exists(full) && !File.Exists(full)) return free;
        }
    }

    public static async Task PrintAsync(Window owner, DocumentView document)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return;
        Mouse.OverrideCursor = Cursors.Wait;
        var (body, _) = await BodyAsync(document);
        var saved = await CompleteAsync(document, body, document.ShowsWebPictures ? PageUse.PaperWithWebPictures : PageUse.Paper);
        var result = CoreWebView2PrintStatus.OtherError;
        await WithPaperPageAsync(owner, saved.Html, document.ShowsWebPictures, async core =>
        {
            var settings = PaperSettings(core);
            settings.PrinterName = dialog.PrintQueue.FullName;
            settings.Copies = dialog.PrintTicket.CopyCount ?? 1;
            var wide = dialog.PrintableAreaWidth > dialog.PrintableAreaHeight;
            settings.Orientation = wide ? CoreWebView2PrintOrientation.Landscape : CoreWebView2PrintOrientation.Portrait;
            var (across, down) = (dialog.PrintableAreaWidth / 96, dialog.PrintableAreaHeight / 96);
            (settings.PageWidth, settings.PageHeight) = wide ? (down, across) : (across, down);
            result = await core.PrintAsync(settings);
        });
        Mouse.OverrideCursor = null;
        if (result != CoreWebView2PrintStatus.Succeeded)
            MessageBox.Show(owner, result == CoreWebView2PrintStatus.PrinterUnavailable
                ? "The printer is not available. Check that it is turned on and connected, then print again."
                : "The document was not printed. Try again, or save it as a PDF and print that.", $"{DocumentView.Program} — Print", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>The document's body with its formulas and diagrams drawn, and what the document already lost.</summary>
    public static async Task<(string Body, IReadOnlyList<string> Notes)> BodyAsync(DocumentView document)
    {
        var page = document.Page!;
        var drawn = await document.DrawnBodyAsync();
        return drawn is not null ? (drawn, page.Notes)
            : (page.BodyHtml, [.. page.Notes, "The formulas and diagrams could not be drawn, so their text is there instead."]);
    }

    private static Task<SavedHtml> CompleteAsync(DocumentView document, string body, PageUse use)
    {
        var title = document.Page!.Title ?? Path.GetFileNameWithoutExtension(document.FilePath)!;
        var folder = Path.GetDirectoryName(document.FilePath);
        return Task.Run(() => SavedPage.Complete(body, title, folder, use));
    }

    private static CoreWebView2PrintSettings PaperSettings(CoreWebView2 core)
    {
        var settings = core.Environment.CreatePrintSettings();
        settings.ShouldPrintBackgrounds = true;
        settings.ShouldPrintHeaderAndFooter = false;
        settings.MarginTop = settings.MarginBottom = settings.MarginLeft = settings.MarginRight = .7;
        return settings;
    }

    /// <summary>Loads a finished page in a page view nobody sees, with all scripts off, and prints from there. The page
    /// on the screen, its colors and its place are left alone.</summary>
    private static async Task WithPaperPageAsync(Window owner, string html, bool webPictures, Func<CoreWebView2, Task> print)
    {
        var environment = await DocumentView.EnvironmentAsync();
        var controller = await environment.CreateCoreWebView2ControllerAsync(new WindowInteropHelper(owner).Handle);
        try
        {
            controller.IsVisible = false;
            var core = controller.CoreWebView2;
            core.Settings.IsScriptEnabled = false;
            core.AddWebResourceRequestedFilter(ViewPage.Host + "*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, e) => e.Response = e.Request.Uri == ViewPage.Host
                ? environment.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(html)), 200, "OK",
                    $"Content-Type: text/html; charset=utf-8\nContent-Security-Policy: {ViewPage.ContentPolicy(webPictures)}")
                : environment.CreateWebResourceResponse(null, 404, "Not found", "");
            core.NavigationStarting += (_, e) => e.Cancel = e.Uri != ViewPage.Host;
            var loaded = new TaskCompletionSource<bool>();
            core.NavigationCompleted += (_, e) => loaded.TrySetResult(e.IsSuccess);
            core.Navigate(ViewPage.Host);
            // A slow picture on the web must not hold everything up for ever.
            if (await Task.WhenAny(loaded.Task, Task.Delay(30_000)) == loaded.Task && !await loaded.Task)
                throw new InvalidOperationException("The page could not be prepared.");
            await print(core);
        }
        finally { controller.Close(); }
    }
}
