using System.Net;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace MarkdownViewerPlus.Core;

public sealed record SavedHtml(string Html, IReadOnlyList<string> Notes);

/// <summary>The formulas (MathML) and diagrams (SVG) as the page view drew them, in the document's order. One that has
/// a mistake in it is null, and its source stays.</summary>
public sealed record Drawings(IReadOnlyList<string?> Formulas, IReadOnlyList<string?> Diagrams);

public enum PageUse
{
    /// <summary>An HTML file: light and dark, and pictures from the web stay links to the web.</summary>
    File,
    /// <summary>A PDF or paper: light only, with the pictures from the web that the person chose to show.</summary>
    PaperWithWebPictures,
    /// <summary>A PDF or paper when the pictures from the web were not shown: nothing is fetched for it.</summary>
    Paper,
}

/// <summary>Writes the page as an HTML file: a complete page with its style and pictures inside, or only the content.</summary>
public static class SavedPage
{
    public static string PictureType(string path) => PictureTypes[Path.GetExtension(path)];

    private static readonly Dictionary<string, string> PictureTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".gif"] = "image/gif",
        [".webp"] = "image/webp", [".svg"] = "image/svg+xml", [".bmp"] = "image/bmp", [".ico"] = "image/x-icon", [".avif"] = "image/avif",
    };

    public static string Style { get; } = ReadStyle("page.css");
    public static string DarkStyle { get; } = ReadStyle("page-dark.css");

    public static bool HasDrawings(string bodyHtml)
    {
        var document = new HtmlParser().ParseDocument(bodyHtml);
        return document.QuerySelector(".math, code.language-mermaid") is not null;
    }

    /// <summary>Puts the drawn formulas and diagrams into the page, each with its source inside it, so that
    /// <see cref="HtmlToMarkdown"/> can turn the saved page back.</summary>
    public static string WithDrawings(string bodyHtml, Drawings drawings)
    {
        var document = new HtmlParser().ParseDocument(bodyHtml);
        foreach (var (element, drawn) in document.QuerySelectorAll(".math").Zip(drawings.Formulas).ToList())
        {
            if (drawn is null) continue;
            element.InnerHtml = drawn;
            Scrub(element);
        }
        foreach (var (code, drawn) in document.QuerySelectorAll("code.language-mermaid").Zip(drawings.Diagrams).ToList())
        {
            if (drawn is null) continue;
            var figure = document.CreateElement("figure");
            figure.SetAttribute("data-mermaid", code.TextContent);
            figure.InnerHtml = drawn;
            Scrub(figure);
            (code.ParentElement!.LocalName == "pre" ? code.ParentElement : code).Replace(figure);
        }
        return document.Body!.InnerHtml;
    }

    /// <summary>The drawing programs already refuse scripts. A saved file leaves this program's protection, so check again.</summary>
    private static void Scrub(IElement drawing)
    {
        foreach (var element in drawing.QuerySelectorAll("*").ToList())
        {
            if (element.LocalName is "script" or "iframe" or "object" or "embed") { element.Remove(); continue; }
            foreach (var attribute in element.Attributes.ToList())
            {
                var link = attribute.LocalName == "href" && !attribute.Value.StartsWith('#')
                    && !attribute.Value.StartsWith("http:", StringComparison.OrdinalIgnoreCase) && !attribute.Value.StartsWith("https:", StringComparison.OrdinalIgnoreCase);
                if (link || attribute.Name.StartsWith("on", StringComparison.OrdinalIgnoreCase)) element.RemoveAttribute(attribute.Name);
            }
        }
    }

    public static SavedHtml ContentOnly(string bodyHtml)
    {
        var pictures = new HtmlParser().ParseDocument(bodyHtml).QuerySelectorAll("img[src]")
            .Count(i => i.GetAttribute("src") is { } s && !IsWeb(s) && !s.StartsWith("data:", StringComparison.OrdinalIgnoreCase));
        string[] notes = pictures == 0 ? [] :
            [$"{(pictures == 1 ? "1 picture is a file" : $"{pictures} pictures are files")} on this computer. Only {(pictures == 1 ? "its name is" : "their names are")} in the content, so add {(pictures == 1 ? "it" : "them")} yourself where you paste it."];
        return new SavedHtml(bodyHtml.Trim() + "\n", notes);
    }

    /// <param name="folder">The document's folder, where its pictures are looked for.</param>
    public static SavedHtml Complete(string bodyHtml, string title, string? folder, PageUse use = PageUse.File)
    {
        var document = new HtmlParser().ParseDocument(bodyHtml);
        var notes = new List<string>();
        var fromWeb = 0;
        foreach (var img in document.QuerySelectorAll("img[src]"))
        {
            var source = img.GetAttribute("src")!;
            if (source.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
            if (IsWeb(source))
            {
                fromWeb++;
                if (use == PageUse.Paper) ViewPage.Hide(img);
                continue;
            }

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
        if (fromWeb > 0 && use == PageUse.Paper)
            notes.Add($"{(fromWeb == 1 ? "1 picture from the web is" : $"{fromWeb} pictures from the web are")} not in it, because you have not shown {(fromWeb == 1 ? "it" : "them")}. Show the pictures first, then save again.");
        else if (fromWeb > 0 && use == PageUse.File)
            notes.Add($"{(fromWeb == 1 ? "1 picture is" : $"{fromWeb} pictures are")} on the web, so the page needs the internet to show {(fromWeb == 1 ? "it" : "them")}.");

        var html = $"""
            <!DOCTYPE html>
            <html>
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data: https: http:">
            <title>{WebUtility.HtmlEncode(title)}</title>
            <style>
            {Style}
            {(use == PageUse.File ? DarkStyle + "\n@media (prefers-color-scheme: dark) { figure[data-mermaid] { background: #fff; padding: 1em; border-radius: 6px; } }" : "")}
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

    private static string ReadStyle(string name)
    {
        using var reader = new StreamReader(typeof(SavedPage).Assembly.GetManifestResourceStream(name)!, Encoding.UTF8);
        return reader.ReadToEnd().Trim();
    }
}
