using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Tables;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace MarkdownViewerPlus.Core;

/// <summary>A document ready to show: safe HTML for the page's body, its contents list, and what was left out.</summary>
public sealed record RenderedPage(string BodyHtml, string? Title, IReadOnlyList<Heading> Headings, IReadOnlyList<string> Notes);

public static class MarkdownToHtml
{
    // Chosen one by one, not UseAdvancedExtensions: that set reads {name} in ordinary text as an attribute and deletes
    // it, and its heading ids become very slow when many headings are the same (HtmlCleaner.NumberHeadings does them).
    internal static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseYamlFrontMatter()
        .UseAlertBlocks()
        .UseAutoLinks()
        .UseFootnotes()
        .UsePipeTables()
        .UseTaskLists()
        .UseDefinitionLists()
        .UseMathematics()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UseEmojiAndSmiley(enableSmileys: false)
        .Build();

    public static RenderedPage Render(string markdown)
    {
        var syntax = Markdown.Parse(markdown, Pipeline);
        // In a table, \| inside code means a plain | (GitHub's rule); Markdig leaves the backslash showing.
        foreach (var code in syntax.Descendants<TableCell>().SelectMany(cell => cell.Descendants<CodeInline>()))
            code.Content = code.Content.Replace(@"\|", "|");
        var html = syntax.ToHtml(Pipeline);
        var frontMatter = syntax.Descendants<YamlFrontMatterBlock>().FirstOrDefault();
        var notes = new List<string>();
        if (frontMatter is not null)
            notes.Add("The settings block at the top of the file (between the --- lines) is not part of the page, so it was left out.");
        return Finish(html, notes, FrontMatterTitle(frontMatter));
    }

    /// <summary>An HTML file, made safe and shown the same way a Markdown file is.</summary>
    public static RenderedPage RenderHtml(string html)
    {
        var title = new HtmlParser().ParseDocument(html).Title;
        return Finish(html, [], string.IsNullOrWhiteSpace(title) ? null : title.Trim());
    }

    private static RenderedPage Finish(string html, List<string> notes, string? title)
    {
        notes.AddRange(LossReport.ActiveContent(new HtmlParser().ParseDocument(html)));
        var document = HtmlCleaner.Clean(html);
        var headings = HtmlCleaner.NumberHeadings(document);
        title ??= headings.FirstOrDefault(h => h.Level == 1)?.Text ?? headings.FirstOrDefault()?.Text;
        return new RenderedPage(document.Body!.InnerHtml, title, headings, notes);
    }

    private static string? FrontMatterTitle(YamlFrontMatterBlock? block)
    {
        if (block is null) return null;
        foreach (var line in block.Lines.ToString().Split('\n'))
        {
            if (!line.StartsWith("title:", StringComparison.OrdinalIgnoreCase)) continue;
            var value = line[6..].Trim().Trim('"', '\'').Trim();
            return value.Length == 0 ? null : value;
        }
        return null;
    }
}
