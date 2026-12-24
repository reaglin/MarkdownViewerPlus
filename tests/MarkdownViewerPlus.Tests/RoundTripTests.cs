using MarkdownViewerPlus.Core;

namespace MarkdownViewerPlus.Tests;

/// <summary>Markdown → HTML → Markdown → HTML: the two pages must be the same.</summary>
public class RoundTripTests
{
    [Theory]
    [InlineData("# One\n\n## Two\n")]
    [InlineData("a **b** *c* ~~d~~ `e`\n")]
    [InlineData("- a\n  - b\n    1. c\n    2. d\n- e\n")]
    [InlineData("- [x] done\n- [ ] todo\n")]
    [InlineData("| L | C | R |\n|:--|:-:|--:|\n| a | b | c |\n")]
    [InlineData("| A | B |\n|---|---|\n| x \\| y | `z` |\n")]
    [InlineData("```python\nprint(\"<hi>\")\n\n\n\nx = 1\n```\n")]
    [InlineData("> a\n>\n> b\n")]
    [InlineData("![alt](pic.png \"T\")\n")]
    [InlineData("[x](https://e.com/a_b \"T\")\n")]
    [InlineData("Hi[^1]\n\n[^1]: Note\n")]
    [InlineData("Inline $x^2$\n\n$$\ny=1\n$$\n")]
    [InlineData("$$\na &= b_1 \\\\\nc &= d*e*f\n$$\n")]
    [InlineData("> [!NOTE]\n> Hello\n")]
    [InlineData("> [!WARNING]\n> Hello **you**\n>\n> - a\n> - b\n")]
    [InlineData("- item\n\n  ```\n  a\n\n\n  b\n  ```\n\n- next\n")]
    [InlineData("1. item\n\n   $$\n   y=1\n   $$\n\n2. next\n")]
    [InlineData("> quoted\n>\n> $$\n> y=1\n> $$\n")]
    [InlineData("```mermaid\ngraph TD; A-->B\n```\n")]
    [InlineData("2 \\* 3 \\* 4 and snake_case_name\n")]
    [InlineData("a  \nb\n")]
    [InlineData("Term\n:   Meaning\n")]
    [InlineData("One\n:   First\n:   Second\n\nTwo\n:   Third with $x$\n")]
    [InlineData("<details><summary>S</summary>\n\nBody\n\n</details>\n")]
    [InlineData("It costs \\$5/day to 6\\$/day.\n")]
    [InlineData("| f |\n|---|\n| $a+b$ |\n")]
    [InlineData("| A |\n|---|\n| `x \\| y` |\n")]
    [InlineData("In C:\\\\Books\\\\\\<name> and \\\\\\\\server\\\\x\n")]
    [InlineData("| Low (\\$) | High (\\$) |\n|---|---|\n| 1 | 2 |\n")]
    [InlineData("See https://e.com/a_b and [e.com/x](https://e.com/x).\n")]
    [InlineData("Write {name} and H<sub>2</sub>O.\n")]
    public void ComesBackTheSame(string markdown)
    {
        var html = MarkdownToHtml.Render(markdown).BodyHtml;
        var back = HtmlToMarkdown.Convert(html);
        Assert.Equal(html.Trim(), MarkdownToHtml.Render(back.Markdown).BodyHtml.Trim());
    }

    [Fact]
    public void DrawnFormulasAndDiagramsGiveTheirSourceBack()
    {
        const string page = """
            <p>So <span class="math"><span class="katex"><math><semantics><mi>x</mi><annotation encoding="application/x-tex">x^2</annotation></semantics></math></span></span> holds.</p>
            <div class="math"><span class="katex"><math display="block"><semantics><mi>y</mi><annotation encoding="application/x-tex">y=1</annotation></semantics></math></span></div>
            <figure data-mermaid="graph TD; A--&gt;B"><svg><text>A</text></svg></figure>
            """;
        Assert.Equal("So $x^2$ holds.\n\n$$\ny=1\n$$\n\n```mermaid\ngraph TD; A-->B\n```\n", HtmlToMarkdown.Convert(page).Markdown);
    }

    [Fact]
    public void ACaptionDoesNotReplaceThePicturesDescription() =>
        Assert.Equal("![A cat](c.png)\n\n### Tom\n\nAsleep\n\n![B](d.png)\n\nShort\n", HtmlToMarkdown.Convert(
            "<figure><img src='c.png' alt='A cat'><figcaption><h3>Tom</h3><p>Asleep</p></figcaption></figure><figure><img src='d.png' alt='B'><figcaption>Short</figcaption></figure>").Markdown);

    [Fact]
    public void PiecesOfCodeThatTouchBecomeOne() => Assert.Equal("`ab` c\n", HtmlToMarkdown.Convert("<code>a</code><code>b</code> c").Markdown);

    [Fact]
    public void AnEscapedBarInCodeInATableShowsWithoutItsBackslash() =>
        Assert.Contains("<code>x | y</code>", MarkdownToHtml.Render("| A |\n|---|\n| `x \\| y` |\n").BodyHtml);

    [Theory]
    [InlineData("costs $5 to $10")]
    [InlineData("costs $5-$10")]
    [InlineData("a {name} b")]
    public void OrdinaryTextStaysText(string markdown) =>
        Assert.Equal($"<p>{markdown}</p>", MarkdownToHtml.Render(markdown).BodyHtml.Trim());
}
