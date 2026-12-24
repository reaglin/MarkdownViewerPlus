# MarkdownViewer+

A Windows program that shows Markdown files as finished pages, and saves them as HTML or PDF. It also turns HTML into Markdown.
It only reads: your files are never changed.

![A plan shown as a page, with a flow chart and a table](docs/release/screenshots/01-page.png)

- Many files open at once, in tabs, and the last 500 files are easy to find again
- Formulas (KaTeX) and Mermaid diagrams, drawn without the internet
- The page follows the file when another program changes it
- Scripts in documents never run, and pictures from the web wait for a click

More about it, with help: [softwareplus.ai/markdownviewer](https://softwareplus.ai/markdownviewer/)

## Build it

Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build MarkdownViewerPlus.slnx
dotnet test tests/MarkdownViewerPlus.Tests --no-build
dotnet run --project src/MarkdownViewerPlus.App
```

`src/MarkdownViewerPlus.Core` has the conversions and the sanitizer, `src/MarkdownViewerPlus.App` the window (WPF and WebView2). The design and
its decisions are in [docs/PLAN.md](docs/PLAN.md). The licenses of the parts it uses are in
[Open-source parts](src/MarkdownViewerPlus.App/Sample/Open-source%20parts.md).

## License

[MIT](LICENSE). It covers the code. It does not cover Dr. Ron Eaglin's name and picture, or the MarkdownViewer+ name and icon: please
use your own in a version you publish.

Created by Dr. Ron Eaglin.
