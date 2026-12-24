using System.Net;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace MarkdownViewerPlus.Core;

public sealed record SavedHtml(string Html, IReadOnlyList<string> Notes);

/// <summary>Writes the page as an HTML file: a complete page with its style and pictures inside, or only the content.</summary>
public static class SavedPage
{
    public static string PictureType(string path) => PictureTypes[Path.GetExtension(path)];

    private static readonly Dictionary<string, string> PictureTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".gif"] = "image/gif",
        [".webp"] = "image/webp", [".svg"] = "image/svg+xml", [".bmp"] = "image/bmp", [".ico"] = "image/x-icon", [".avif"] = "image/avif",
    };

    public static string Style { get; } = ReadStyle();

    public static string ContentOnly(string bodyHtml) => bodyHtml.Trim() + "\n";

    /// <param name="folder">The document's folder, where its pictures are looked for.</param>
    public static SavedHtml Complete(string bodyHtml, string title, string? folder)
    {
        var document = new HtmlParser().ParseDocument(bodyHtml);
        var notes = new List<string>();
        var fromWeb = 0;
        foreach (var img in document.QuerySelectorAll("img[src]"))
        {
            var source = img.GetAttribute("src")!;
            if (source.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
            if (IsWeb(source)) { fromWeb++; continue; }

            var path = FindPicture(source, folder);
            if (path is null) { notes.Add($"The picture \"{source}\" was not found, so it is missing from the page."); continue; }
            try
            {
                img.SetAttribute("src", $"data:{PictureTypes[Path.GetExtension(path)]};base64,{Convert.ToBase64String(File.ReadAllBytes(path))}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                notes.Add($"The picture \"{source}\" could not be read, so it is missing from the page.");
            }
        }
        if (fromWeb > 0)
            notes.Add($"{(fromWeb == 1 ? "1 picture is" : $"{fromWeb} pictures are")} on the web, so the page needs the internet to show {(fromWeb == 1 ? "it" : "them")}.");

        var html = $"""
            <!DOCTYPE html>
            <html>
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{WebUtility.HtmlEncode(title)}</title>
            <style>
            {Style}
            </style>
            </head>
            <body>
            <main>
            {document.Body!.InnerHtml.Trim()}
            </main>
            </body>
            </html>

            """;
        return new SavedHtml(html, notes);
    }

    /// <summary>The picture file a document's link means, or null when there is none this program will read. Only
    /// picture files, and never a network share: opening one would send the person's Windows sign-in to it.</summary>
    public static string? FindPicture(string source, string? folder)
    {
        if (IsWeb(source)) return null;
        try
        {
            string path;
            if (source.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                path = new Uri(source).LocalPath;
            else
            {
                if (folder is null) return null;
                var name = Uri.UnescapeDataString(source.Split('?', '#')[0]);
                if (IsShare(name)) return null;
                path = Path.GetFullPath(Path.Combine(folder, name));
                // A document that is itself on a share may use the pictures beside it there.
                if (IsShare(path) && !IsShare(folder)) return null;
                return PictureTypes.ContainsKey(Path.GetExtension(path)) && File.Exists(path) ? path : null;
            }
            return !IsShare(path) && PictureTypes.ContainsKey(Path.GetExtension(path)) && File.Exists(path) ? Path.GetFullPath(path) : null;
        }
        catch (Exception e) when (e is ArgumentException or UriFormatException or NotSupportedException or IOException)
        {
            return null;
        }
    }

    internal static bool IsShare(string path) => path.Length > 1 && path[0] is '\\' or '/' && path[1] is '\\' or '/';

    internal static bool IsWeb(string source) =>
        source.StartsWith("http:", StringComparison.OrdinalIgnoreCase) || source.StartsWith("https:", StringComparison.OrdinalIgnoreCase)
        || source.StartsWith("//", StringComparison.Ordinal);

    private static string ReadStyle()
    {
        using var reader = new StreamReader(typeof(SavedPage).Assembly.GetManifestResourceStream("page.css")!, Encoding.UTF8);
        return reader.ReadToEnd().Trim();
    }
}
