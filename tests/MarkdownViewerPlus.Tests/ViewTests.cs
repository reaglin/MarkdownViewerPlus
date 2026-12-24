using MarkdownViewerPlus.Core;

namespace MarkdownViewerPlus.Tests;

public class ViewTests
{
    private static ViewPage.Prepared Show(string markdown, bool web = false) => ViewPage.Build(MarkdownToHtml.Render(markdown), web);

    [Fact]
    public void PicturesFromTheWebWaitForTheClick()
    {
        const string text = "![A cat](https://e.com/cat.png) ![](//e.com/dog.png) ![here](../a%20b.png)";
        var before = Show(text);
        Assert.Equal(2, before.PicturesFromWeb);
        Assert.DoesNotContain("e.com", before.Html);
        Assert.Contains("Picture from the web: A cat", before.Html);
        Assert.Contains(ViewPage.PictureUrl + "..%2Fa%2520b.png", before.Html);
        Assert.Contains("https://e.com/cat.png", Show(text, web: true).Html);
        Assert.DoesNotContain(" https:;", ViewPage.ContentPolicy(false));
    }

    [Fact]
    public void ASavedPageHoldsItsDrawingsAndGivesTheSourceBack()
    {
        const string text = "A $x^2$ and $\\bad$.\n\n```mermaid\ngraph TD; A-->B\n```\n";
        var body = MarkdownToHtml.Render(text).BodyHtml;
        Assert.True(SavedPage.HasDrawings(body));
        var drawn = SavedPage.WithDrawings(body, new(
            ["<span class=\"katex\"><math><semantics><mi>x</mi><annotation encoding=\"application/x-tex\">x^2</annotation></semantics></math></span>", null],
            ["<svg onload=\"alert(1)\"><script>alert(2)</script><a href=\"javascript:alert(3)\"><text>A</text></a></svg>"]));
        Assert.Contains("<svg>", drawn);
        Assert.DoesNotContain("alert", drawn);
        Assert.Equal(text, HtmlToMarkdown.Convert(SavedPage.Complete(drawn, "T", null).Html).Markdown);
    }

    [Fact]
    public void PicturesInsideAPageBecomeFiles()
    {
        const string page = "<p><img alt='cat' src='data:image/png;base64,AQID'> <img alt='bad' src='data:image/png;base64,A'></p>";
        var saved = HtmlToMarkdown.Convert(page, "my page-pictures");
        Assert.Equal("![cat](my%20page-pictures/picture-1.png) [Picture: bad]", saved.Markdown.Trim().Replace("\\", ""));
        var (path, bytes) = Assert.Single(saved.Pictures);
        Assert.Equal("my page-pictures/picture-1.png", path);
        Assert.Equal([1, 2, 3], bytes);
        Assert.Equal(2, saved.Notes.Count);
        Assert.DoesNotContain("base64", HtmlToMarkdown.Convert(page).Markdown);
    }

    [Fact]
    public void PaperIsLightAndFetchesNothingUnasked()
    {
        var body = MarkdownToHtml.Render("![cat](https://e.com/cat.png)").BodyHtml;
        var paper = SavedPage.Complete(body, "T", null, PageUse.Paper);
        Assert.DoesNotContain("e.com", paper.Html);
        Assert.DoesNotContain("prefers-color-scheme", paper.Html);
        Assert.Contains("not in it", Assert.Single(paper.Notes));
        Assert.Contains("e.com", SavedPage.Complete(body, "T", null, PageUse.PaperWithWebPictures).Html);
        Assert.Contains("prefers-color-scheme", SavedPage.Complete(body, "T", null).Html);
    }

    [Fact]
    public void OnlyTheContentSaysWhichPicturesAreLeftBehind()
    {
        Assert.Contains("2 pictures are files", Assert.Single(SavedPage.ContentOnly(MarkdownToHtml.Render("![a](a.png) ![b](b.png) ![c](https://e.com/c.png)").BodyHtml).Notes));
        Assert.Empty(SavedPage.ContentOnly("<p>x</p>").Notes);
    }

    [Fact]
    public void DrawingScriptsAreLoadedOnlyWhenNeeded()
    {
        Assert.DoesNotContain("katex.js", Show("plain").Html);
        Assert.Contains("katex.js", Show("$x$").Html);
        Assert.Contains("mermaid.js", Show("```mermaid\ngraph TD; A-->B\n```").Html);
    }

    [Fact]
    public void LinksAreSortedOut()
    {
        var folder = Directory.CreateTempSubdirectory("mdv");
        try
        {
            foreach (var name in new[] { "a b.md", "tool.exe" }) File.WriteAllText(Path.Combine(folder.FullName, name), "x");
            LinkTarget To(string href) => LinkTarget.Resolve(href, folder.FullName);
            Assert.Equal(new(LinkKind.Place, "getting started"), To("#getting%20started"));
            Assert.Equal(LinkKind.Web, To("https://e.com/x").Kind);
            Assert.Equal(LinkKind.Web, To("mailto:a@e.com").Kind);
            Assert.Equal(new(LinkKind.Document, Path.Combine(folder.FullName, "a b.md"), "top"), To("./a%20b.md#top"));
            Assert.Equal(LinkKind.OtherFile, To("tool.exe").Kind);
            Assert.Equal(LinkKind.OtherFile, To(".").Kind);
            Assert.Equal(LinkKind.Missing, To("none.md").Kind);
            foreach (var bad in new[] { "ms-settings:x", "javascript:x", @"\\server\share\a.md", "%5C%5Cserver%5Cshare%5Ca.md", "file://server/share/a.md", "file:///C:/a.exe", "" })
                Assert.Equal(LinkKind.Refused, To(bad).Kind);
        }
        finally { folder.Delete(true); }
    }
}
