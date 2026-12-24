using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace MarkdownViewerPlus.Core;

/// <summary>The page as the window shows it. The window answers every request for <see cref="Host"/> itself; nothing
/// is fetched from the internet unless the person asked for the pictures from the web.</summary>
public static class ViewPage
{
    public const string Host = "https://mdv.invalid/";
    public const string PictureUrl = Host + "picture?";

    public sealed record Prepared(string Html, int PicturesFromWeb, int Words);

    /// <summary>Only the program's own scripts run, and pictures come from the window, or also from the web.</summary>
    public static string ContentPolicy(bool showWebPictures) =>
        $"default-src 'none'; script-src {Host}app/; style-src 'unsafe-inline'; img-src {Host} data:{(showWebPictures ? " https: http:" : "")}; "
        + "base-uri 'none'; form-action 'none'";

    public static Prepared Build(RenderedPage page, bool showWebPictures)
    {
        var document = new HtmlParser().ParseDocument(page.BodyHtml);
        var fromWeb = 0;
        foreach (var img in document.QuerySelectorAll("img").ToList())
        {
            var source = img.GetAttribute("src") ?? "";
            img.RemoveAttribute("srcset");
            if (SavedPage.IsWeb(source))
            {
                fromWeb++;
                if (!showWebPictures) Hide(img);
            }
            else if (!source.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                img.SetAttribute("src", PictureUrl + Uri.EscapeDataString(source));
        }

        var words = document.Body!.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        var scripts = "";
        if (document.QuerySelector(".math") is not null) scripts += $"<script src=\"{Host}app/katex.js\"></script>\n";
        if (document.QuerySelector("code.language-mermaid") is not null) scripts += $"<script src=\"{Host}app/mermaid.js\"></script>\n";
        var html = $"""
            <!DOCTYPE html>
            <html>
            <head>
            <meta charset="utf-8">
            <title>{WebUtility.HtmlEncode(page.Title ?? "")}</title>
            <style>
            {SavedPage.Style}
            {SavedPage.DarkStyle}
            main {"{"} max-width: none; {"}"}  /* the page is as wide as the window; saved pages keep their column */
            .drawing-problem {"{"} display: inline-block; border: 1px dashed var(--quiet); border-radius: 4px; padding: .2em .6em; color: var(--quiet); {"}"}
            :target, h1, h2, h3, h4, h5, h6 {"{"} scroll-margin-top: 1rem; {"}"}
            </style>
            </head>
            <body>
            <main>
            {document.Body!.InnerHtml}
            </main>
            {scripts}<script src="{Host}app/page.js"></script>
            </body>
            </html>
            """;
        return new Prepared(html, fromWeb, words);
    }

    /// <summary>Puts a labelled box where a picture from the web would be.</summary>
    internal static void Hide(IElement img)
    {
        var box = img.Owner!.CreateElement("span");
        box.ClassName = "web-picture";
        var alt = img.GetAttribute("alt");
        box.TextContent = string.IsNullOrWhiteSpace(alt) ? "Picture from the web" : $"Picture from the web: {alt}";
        img.Replace(box);
    }
}
