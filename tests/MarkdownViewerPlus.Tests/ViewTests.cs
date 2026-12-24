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
