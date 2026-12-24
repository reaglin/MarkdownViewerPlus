using System.Diagnostics;
using System.Text;
using MarkdownViewerPlus.Core;

namespace MarkdownViewerPlus.Tests;

public class PageTests
{
    [Theory]
    [InlineData("<script>alert(1)</script>ok")]
    [InlineData("<p onclick=\"alert(1)\">ok</p>")]
    [InlineData("<a href=\"javascript:alert(1)\">ok</a>")]
    [InlineData("<a href=\"data:text/html,<script>alert(1)</script>\">ok</a>")]
    [InlineData("<a href=\"file:///C:/alert.exe\">ok</a>")]
    [InlineData("<img src=\"data:text/html,alert\">ok")]
    [InlineData("<svg onload=\"alert(1)\"></svg>ok")]
    [InlineData("<iframe src=\"https://e.com/alert\"></iframe>ok")]
    [InlineData("<form action=\"https://e.com/alert\">ok<input name=\"alert\"></form>")]
    [InlineData("<style>alert{}</style>ok")]
    [InlineData("<custom-tag onclick=\"alert(1)\">ok</custom-tag>")]
    public void NothingActiveGetsThrough(string html)
    {
        foreach (var body in new[] { MarkdownToHtml.Render(html).BodyHtml, MarkdownToHtml.RenderHtml(html).BodyHtml })
        {
            Assert.DoesNotContain("alert", body);
            Assert.Contains("ok", body);
        }
    }

    [Fact]
    public void HeadingsGetGitHubIdsAndAContentsList()
    {
        var page = MarkdownToHtml.Render("# Getting started!\n\n## Use `it`\n\n## Use it\n\n### Ünï\n");
        Assert.Equal([new(1, "Getting started!", "getting-started"), new(2, "Use it", "use-it"), new(2, "Use it", "use-it-1"), new(3, "Ünï", "ünï")], page.Headings);
        Assert.Contains("id=\"use-it-1\"", page.BodyHtml);
        Assert.Equal("Getting started!", page.Title);
    }

    [Fact]
    public void FrontMatterIsLeftOutAndReported()
    {
        var page = MarkdownToHtml.Render("---\ntitle: \"My page\"\n---\n\n# X\n");
        Assert.Equal("My page", page.Title);
        Assert.DoesNotContain("My page", page.BodyHtml);
        Assert.Contains("settings block", Assert.Single(page.Notes));
    }

    [Fact]
    public void LossesAreReported()
    {
        var notes = HtmlToMarkdown.Convert("""
            <html><head><title>T</title><style>p{}</style></head><body><p>Hi</p><script>a()</script><iframe src="x"></iframe>
            <input type="text"><input type="checkbox"><table><tr><td colspan="2">x</td></tr><tr><td>1</td><td>2</td></tr></table></body></html>
            """);
        Assert.Equal(["1 script was left out.", "1 embedded video, sound or page was left out.", "1 form field or button was left out.",
            "1 merged table cell became an ordinary cell."], notes.Notes);
        Assert.StartsWith("Hi", notes.Markdown);
        Assert.DoesNotContain("a()", notes.Markdown);
        Assert.Empty(HtmlToMarkdown.Convert("<p>plain</p>").Notes);
    }

    [Fact]
    public void ACompletePageCarriesItsPictures()
    {
        var root = Directory.CreateTempSubdirectory("mvp");
        try
        {
            var docs = root.CreateSubdirectory("docs").FullName;
            root.CreateSubdirectory("images");
            File.WriteAllBytes(Path.Combine(root.FullName, "images", "a b.png"), [1, 2, 3]);
            File.WriteAllText(Path.Combine(root.FullName, "secret.txt"), "secret");
            var body = MarkdownToHtml.Render("![p](../images/a%20b.png) ![w](https://e.com/w.png) ![t](../secret.txt) ![s](//server/s.png)").BodyHtml;

            var saved = SavedPage.Complete(body, "A < B", docs);
            Assert.Contains("data:image/png;base64,AQID", saved.Html);
            Assert.Contains("<title>A &lt; B</title>", saved.Html);
            Assert.DoesNotContain("<script", saved.Html);
            Assert.Equal(2, saved.Notes.Count);
            Assert.Contains("secret.txt", saved.Notes[0]);
            Assert.StartsWith("2 pictures are on the web", saved.Notes[1]);
        }
        finally { root.Delete(true); }
    }

    [Theory]
    [InlineData("\\\\server\\share\\a.png")]
    [InlineData("%5C%5Cserver%5Cshare%5Ca.png")]
    [InlineData("file://server/share/a.png")]
    [InlineData("https://e.com/a.png")]
    public void PicturesNeverComeFromAnotherComputer(string source) => Assert.Null(SavedPage.FindPicture(source, Path.GetTempPath()));

    [Fact]
    public void EncodingsAreRecognised()
    {
        const string text = "naïve – “quoted”";
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        foreach (var encoding in new[] { new UTF8Encoding(false), new UTF8Encoding(true), Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF32, Encoding.GetEncoding(1252) })
            Assert.Equal(text, SourceFile.Decode([.. encoding.GetPreamble(), .. encoding.GetBytes(text)]).Text);
        var greek = Encoding.GetEncoding("iso-8859-7").GetBytes("<meta charset=\"iso-8859-7\"><p>αβγ</p>");
        Assert.Contains("αβγ", SourceFile.Decode(greek, DocumentKind.Html).Text);
    }

    [Fact]
    public void OnlyKnownFilesAreOpened()
    {
        Assert.Equal(DocumentKind.Markdown, SourceFile.KindOf("a.MD"));
        Assert.Equal(DocumentKind.Html, SourceFile.KindOf("a.htm"));
        Assert.Throws<NotSupportedException>(() => SourceFile.Read("a.docx"));
    }

    [Fact]
    public void ManyEqualHeadingsStayFast()
    {
        MarkdownToHtml.Render("warm up");
        var watch = Stopwatch.StartNew();
        var page = MarkdownToHtml.Render(string.Concat(Enumerable.Repeat("# One\n\ntext\n\n", 8000)));
        Assert.Equal("one-7999", page.Headings[^1].Id);
        Assert.True(watch.ElapsedMilliseconds < 5000, $"took {watch.ElapsedMilliseconds} ms");
    }
}
