using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using ReverseMarkdown;

namespace MarkdownViewerPlus.Core;

public sealed record MarkdownResult(string Markdown, IReadOnlyList<string> Notes)
{
    /// <summary>Pictures that were inside the web page, to be written beside the Markdown file: each path as the Markdown names it.</summary>
    public IReadOnlyList<(string Path, byte[] Bytes)> Pictures { get; init; } = [];
}

/// <summary>Turns HTML into GitHub-style Markdown. ReverseMarkdown does the ordinary parts. What it cannot do
/// (formulas, diagrams, note boxes, definition lists) is converted here first and stands in the page as a one-word
/// placeholder until it has finished.</summary>
public sealed partial class HtmlToMarkdown
{
    private readonly string _mark = "mvp" + Guid.NewGuid().ToString("N")[..12] + "x";
    private readonly List<string> _held = [];

    private HtmlToMarkdown() { }

    /// <param name="pictureFolder">The folder's name for pictures that are inside the page itself. As code in the Markdown
    /// they would be lines of a hundred thousand letters. Null leaves them out, with a note.</param>
    public static MarkdownResult Convert(string html, string? pictureFolder = null)
    {
        var original = new HtmlParser().ParseDocument(html);
        var notes = LossReport.ActiveContent(original).Concat(LossReport.MarkdownLimits(original)).ToList();
        KeepDrawnSources(original);

        // <head> holds the title and styles, which are not the document's text.
        var document = HtmlCleaner.Clean(original.Body?.InnerHtml ?? "");
        var pictures = TakePictures(document, pictureFolder, notes);
        var markdown = new HtmlToMarkdown().Block(document.Body!);
        markdown = OneBlankLine(markdown).Trim('\n');
        return new MarkdownResult(markdown.Length == 0 ? "" : markdown + "\n", notes) { Pictures = pictures };
    }

    private static List<(string, byte[])> TakePictures(IDocument document, string? folder, List<string> notes)
    {
        var pictures = new List<(string, byte[])>();
        var leftOut = 0;
        foreach (var img in document.QuerySelectorAll("img[src^='data:' i]").ToList())
        {
            var data = DataPicture().Match(img.GetAttribute("src")!);
            var bytes = new byte[data.Success ? data.Groups[2].Length : 0];
            if (folder is not null && data.Success && System.Convert.TryFromBase64String(data.Groups[2].Value, bytes, out var length))
            {
                var type = data.Groups[1].Value.ToLowerInvariant() switch { "jpeg" => "jpg", "svg+xml" => "svg", "x-icon" => "ico", var t => t };
                var path = $"{folder}/picture-{pictures.Count + 1}.{type}";
                pictures.Add((path, bytes[..length]));
                img.SetAttribute("src", path.Replace(" ", "%20"));
                continue;
            }
            leftOut++;
            if (img.GetAttribute("alt") is { Length: > 0 } alt) img.Replace(document.CreateTextNode($"[Picture: {alt}]"));
            else img.Remove();
        }
        if (pictures.Count > 0)
            notes.Add($"{(pictures.Count == 1 ? "1 picture that was inside the page is" : $"{pictures.Count} pictures that were inside the page are")} in the folder \"{folder}\" beside the new file. Keep them together.");
        if (leftOut > 0)
            notes.Add($"{(leftOut == 1 ? "1 picture that is inside the page itself was" : $"{leftOut} pictures that are inside the page itself were")} left out.");
        return pictures;
    }

    [GeneratedRegex(@"^\s*data:image/(png|jpeg|gif|webp|svg\+xml|bmp|x-icon|avif);base64,([A-Za-z0-9+/=]+)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex DataPicture();

    /// <summary>A saved page holds formulas and diagrams already drawn. Their source is inside them; put it back in
    /// the form Markdig writes, before the cleaner removes the drawing.</summary>
    private static void KeepDrawnSources(IDocument document)
    {
        foreach (var math in document.QuerySelectorAll("math").ToList())
        {
            var source = math.QuerySelector("annotation[encoding='application/x-tex']")?.TextContent;
            if (source is null) continue;
            var block = math.GetAttribute("display") == "block";
            var plain = document.CreateElement(block ? "div" : "span");
            plain.ClassName = "math";
            plain.TextContent = block ? $"\\[{source}\\]" : $"\\({source}\\)";
            // Replace the outermost element that is only there to hold this drawing.
            IElement outer = math;
            while (outer.ParentElement is { } parent && (parent.ClassList.Contains("katex") || parent.ClassList.Contains("katex-display")
                   || parent.ClassList.Contains("math")))
                outer = parent;
            outer.Replace(plain);
        }
        foreach (var diagram in document.QuerySelectorAll("[data-mermaid]").ToList())
        {
            var pre = document.CreateElement("pre");
            var code = document.CreateElement("code");
            code.ClassName = "language-mermaid";
            code.TextContent = diagram.GetAttribute("data-mermaid")!;
            pre.AppendChild(code);
            diagram.Replace(pre);
        }
    }

    /// <summary>Converts what is inside an element. Called again for the inside of note boxes and definitions.</summary>
    private string Block(IElement root)
    {
        foreach (var code in root.QuerySelectorAll("code").Where(c => string.IsNullOrWhiteSpace(c.TextContent)).ToList()) code.Remove();
        // `a``b` is not two pieces of code in Markdown, so pieces that touch become one.
        foreach (var code in root.QuerySelectorAll("code + code").Reverse().ToList())
        {
            if (code.PreviousSibling is not IElement { LocalName: "code" } before) continue;
            while (code.FirstChild is { } child) before.AppendChild(child);
            code.Remove();
        }
        // ReverseMarkdown writes a caption in place of the picture's description. As ordinary blocks, both are kept.
        foreach (var part in root.QuerySelectorAll("figure,figcaption").ToList())
        {
            var block = part.Owner!.CreateElement("div");
            while (part.FirstChild is { } child) block.AppendChild(child);
            part.Replace(block);
        }
        HoldFormulas(root);
        // Innermost first, so a note box inside a definition is already held when the definition is converted.
        foreach (var element in root.QuerySelectorAll("div.markdown-alert, dl").Reverse().ToList())
        {
            if (element.Closest("table") is not null) continue;
            Hold(element, element.LocalName == "dl" ? Definitions(element) : NoteBox(element));
        }
        HoldBareLinks(root);
        HoldBackslashes(root);
        HoldDollars(root);

        var converter = new Converter(Settings());
        return Restore(converter.Convert(root.InnerHtml).Replace("\r\n", "\n")).Trim('\n');
    }

    private static Config Settings()
    {
        var config = new Config { GithubFlavored = true };
        config.Tags.Unknown = Config.UnknownTagsOption.Bypass;
        // Markdown allows these tags as they are, and has no way of its own to write them.
        foreach (var tag in new[] { "details", "summary", "kbd", "sub", "sup" }) config.Tags.PassThrough.Add(tag);
        config.Formatting.RemoveComments = true;
        return config;
    }

    private void HoldFormulas(IElement root)
    {
        foreach (var math in root.QuerySelectorAll(".math").ToList())
        {
            var text = math.TextContent.Trim();
            if (text.StartsWith(@"\[") && text.EndsWith(@"\]") && math.Closest("table") is null)
                Hold(math, $"$$\n{text[2..^2].Trim()}\n$$");
            else if (text.Length > 4 && (text.StartsWith(@"\(") && text.EndsWith(@"\)") || text.StartsWith(@"\[") && text.EndsWith(@"\]")))
            {
                var tex = text[2..^2].Trim();
                // In a table a | would end the cell.
                if (math.Closest("table") is not null) tex = tex.Replace(@"\|", @"\Vert ").Replace("|", @"\vert ");
                math.Replace(math.Owner!.CreateTextNode(Placeholder($"${tex}$")));
            }
        }
    }

    /// <summary>A link that shows its own address is written &lt;address&gt;.</summary>
    private void HoldBareLinks(IElement root)
    {
        foreach (var link in root.QuerySelectorAll("a[href]").ToList())
        {
            var address = link.GetAttribute("href")!;
            if (address.StartsWith("http", StringComparison.OrdinalIgnoreCase) && link.TextContent == address && link.ChildElementCount == 0
                && !link.HasAttribute("title") && !address.AsSpan().ContainsAny(" <>|"))
                link.Replace(link.Owner!.CreateTextNode(Placeholder($"<{address}>")));
        }
    }

    /// <summary>A backslash in front of a sign (as in C:\Books\&lt;name&gt;) would be read as Markdown's own, so it is doubled.</summary>
    private void HoldBackslashes(IElement root)
    {
        foreach (var text in root.Descendants<IText>().Where(t => t.Data.Contains('\\')).ToList())
            if (text.ParentElement?.Closest("code,pre") is null)
                text.Data = BackslashBeforeSign().Replace(text.Data, _ => Placeholder(@"\\"));
    }

    [GeneratedRegex(@"\\(?=[!-/:-@\[-`{-~]|$)")]
    private static partial Regex BackslashBeforeSign();

    /// <summary>Two dollar signs in one paragraph could be read as a formula, so ordinary ones are written \$.</summary>
    private void HoldDollars(IElement root)
    {
        foreach (var text in root.Descendants<IText>().Where(t => t.Data.Contains('$')).ToList())
        {
            if (text.ParentElement?.Closest("code,pre") is not null) continue;
            var block = text.ParentElement;
            while (block?.ParentElement is { } parent && Inline.Contains(block.LocalName)) block = parent;
            // A formula can even be read across the cells of a table row.
            block = block?.Closest("table") ?? block;
            if (block!.TextContent.Count(c => c == '$') < 2) continue;
            text.Data = text.Data.Replace("$", Placeholder(@"\$"));
        }
    }

    private static readonly HashSet<string> Inline = ["a", "b", "strong", "i", "em", "span", "u", "s", "del", "small", "sub", "sup", "font", "mark"];

    private string NoteBox(IElement box)
    {
        var kind = box.ClassList.FirstOrDefault(c => c.StartsWith("markdown-alert-"))?["markdown-alert-".Length..].ToUpperInvariant() ?? "NOTE";
        box.QuerySelector(".markdown-alert-title")?.Remove();
        var lines = Block(box).Split('\n').Select(l => l.Length == 0 ? ">" : "> " + l);
        return $"> [!{kind}]\n" + string.Join('\n', lines);
    }

    private string Definitions(IElement list)
    {
        var text = new StringBuilder();
        var afterDefinition = false;
        // HTML allows <div> round each group.
        foreach (var item in list.QuerySelectorAll("dt,dd").Where(e => e.Closest("dl") == list))
        {
            var inner = Block(item);
            if (item.LocalName == "dt")
            {
                if (afterDefinition) text.Append('\n');
                text.Append(inner.Replace('\n', ' ')).Append('\n');
            }
            else
                text.Append(":   ").Append(string.Join('\n', inner.Split('\n').Select((l, i) => i == 0 || l.Length == 0 ? l : "    " + l))).Append('\n');
            afterDefinition = item.LocalName == "dd";
        }
        return text.ToString().TrimEnd('\n');
    }

    private void Hold(IElement element, string markdown)
    {
        var paragraph = element.Owner!.CreateElement("p");
        paragraph.TextContent = Placeholder(markdown);
        element.Replace(paragraph);
    }

    private string Placeholder(string markdown)
    {
        _held.Add(markdown);
        return $"{_mark}{_held.Count - 1}z";
    }

    /// <summary>Puts the held Markdown back. Its later lines get the indent or "&gt; " that the first one stands
    /// behind, so a note box inside a list item stays in that item.</summary>
    private string Restore(string markdown)
    {
        if (_held.Count == 0) return markdown;
        var result = new StringBuilder(markdown.Length);
        foreach (var line in markdown.Split('\n'))
        {
            var restored = Regex.Replace(line, _mark + @"(\d+)z", match =>
            {
                var held = _held[int.Parse(match.Groups[1].Value)];
                if (!held.Contains('\n')) return held;
                var before = ListMarks().Replace(line[..match.Index], m => new string(' ', m.Length));
                return held.Replace("\n", "\n" + before);
            });
            result.Append(restored).Append('\n');
        }
        return result.ToString(0, result.Length - 1);
    }

    [GeneratedRegex(@"[^\s>]")]
    private static partial Regex ListMarks();

    /// <summary>Never two blank lines together, except inside a code block, where they are the document's.</summary>
    private static string OneBlankLine(string markdown)
    {
        var result = new StringBuilder(markdown.Length);
        string? fence = null;
        var blank = false;
        foreach (var line in markdown.Split('\n'))
        {
            var mark = Fence().Match(line);
            if (mark.Success)
            {
                var ticks = mark.Groups[1].Value;
                if (fence is null) fence = ticks;
                else if (ticks[0] == fence[0] && ticks.Length >= fence.Length && mark.Groups[2].Value.Trim().Length == 0) fence = null;
            }
            var empty = string.IsNullOrWhiteSpace(line);
            if (empty && blank && fence is null) continue;
            result.Append(line).Append('\n');
            blank = empty;
        }
        return result.ToString();
    }

    [GeneratedRegex(@"^[\s>]*(?:(?:[-*+]|\d+\.)\s+)*(`{3,}|~{3,})(.*)$")]
    private static partial Regex Fence();
}
