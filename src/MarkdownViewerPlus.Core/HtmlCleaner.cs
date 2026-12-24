using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Ganss.Xss;

namespace MarkdownViewerPlus.Core;

public sealed record Heading(int Level, string Text, string Id);

/// <summary>Makes a document's HTML safe to show and to save, and gives its headings ids. Everything the program
/// shows or saves passes through here: a document is untrusted.</summary>
public static class HtmlCleaner
{
    public static IHtmlDocument Clean(string html)
    {
        var sanitizer = new HtmlSanitizer { KeepChildNodes = false };
        foreach (var tag in new[] { "form", "button", "select", "textarea", "option", "optgroup", "fieldset", "legend", "datalist", "output" })
            sanitizer.AllowedTags.Remove(tag);
        foreach (var attribute in new[] { "id", "class", "open", "start", "data-tex", "data-mermaid" })
            sanitizer.AllowedAttributes.Add(attribute);
        foreach (var scheme in new[] { "mailto", "tel", "data", "file" })
            sanitizer.AllowedSchemes.Add(scheme);

        // A form or an unknown tag is dropped, but the words inside it are the document's: keep them.
        sanitizer.RemovingTag += (_, e) =>
        {
            if (e.Tag.LocalName is "script" or "style" or "template" or "noscript" or "svg" or "math"
                or "iframe" or "object" or "embed" or "video" or "audio" or "canvas" or "title" or "select" or "textarea")
                return;
            if (e.Tag.Parent is null) return;
            e.Cancel = true;
            Unwrapped.Add(e.Tag);
        };

        Unwrapped = [];
        var document = sanitizer.SanitizeDom(html);
        foreach (var element in Unwrapped) Unwrap(element);
        Unwrapped = [];

        foreach (var input in document.QuerySelectorAll("input").ToList())
        {
            if (!string.Equals(input.GetAttribute("type"), "checkbox", StringComparison.OrdinalIgnoreCase)) input.Remove();
            else input.SetAttribute("disabled", "disabled");
        }

        // "data:" and "file:" are for pictures only. A link with either could open a page of its own, or run a program.
        foreach (var element in document.QuerySelectorAll("*"))
        {
            foreach (var attribute in element.Attributes.ToList())
            {
                var value = attribute.Value.Trim();
                var isPicture = element.LocalName == "img" && attribute.Name == "src";
                if (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                    ? !(isPicture && value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                    : value.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && !isPicture
                      && attribute.Name is "href" or "src" or "background" or "action" or "cite" or "longdesc")
                    element.RemoveAttribute(attribute.Name);
            }
        }
        return document;
    }

    [ThreadStatic] private static List<IElement>? _unwrapped;
    private static List<IElement> Unwrapped { get => _unwrapped ??= []; set => _unwrapped = value; }

    internal static void Unwrap(IElement element)
    {
        if (element.Parent is null) return;
        while (element.FirstChild is { } child) element.Parent.InsertBefore(child, element);
        element.Remove();
    }

    /// <summary>Gives every heading an id the way GitHub does ("Getting started" → getting-started, then -1, -2 …),
    /// so links written for GitHub work here, and returns the contents list.</summary>
    public static IReadOnlyList<Heading> NumberHeadings(IDocument document)
    {
        var used = document.QuerySelectorAll("[id]").Select(e => e.Id!).ToHashSet(StringComparer.Ordinal);
        var next = new Dictionary<string, int>(StringComparer.Ordinal);
        var headings = new List<Heading>();
        foreach (var element in document.QuerySelectorAll("h1,h2,h3,h4,h5,h6"))
        {
            var text = string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrEmpty(element.Id))
            {
                var slug = Slug(text);
                var id = slug;
                // The next number is remembered per heading, so thousands of equal headings stay fast.
                var n = next.GetValueOrDefault(slug);
                while (!used.Add(id = n == 0 ? slug : $"{slug}-{n}")) n++;
                next[slug] = n + 1;
                element.Id = id;
            }
            if (text.Length > 0) headings.Add(new Heading(element.LocalName[1] - '0', text, element.Id!));
        }
        return headings;
    }

    private static string Slug(string text)
    {
        var slug = new StringBuilder();
        foreach (var c in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_') slug.Append(c);
            else if (c == ' ') slug.Append('-');
        }
        return slug.Length == 0 ? "section" : slug.ToString();
    }
}
