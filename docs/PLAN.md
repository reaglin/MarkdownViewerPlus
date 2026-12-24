# MarkdownViewer+ — design

Draft of 2026-12-24, revised the same day with Ron's answers (D7–D11). Tasks and open questions: `DEVELOPMENT-PLAN.md`.

## 1. What it is

Double-click a `.md` file and read it as a finished page, not as text full of `#` and `*`. When it is needed somewhere
else, save it as HTML. Going the other way, open a web page file (`.html`) and save it as Markdown.

Ron, 2026-12-24: *"a simple viewer for Markdown. I also want the ability to save Markdown to other formats, specifically
HTML (and vice versa)."*

**For:** people who are sent Markdown files (READMEs, notes, what AI assistants write) and have nothing that shows them
properly; and teachers and writers who move text between Markdown and web pages.

## 2. What 1.0 does

| Area | In 1.0 |
|---|---|
| Open | File ▸ Open, drag a file onto the window, double-click in File Explorer, recent files; `.md`, `.markdown`, `.html`, `.htm` |
| Read | headings, lists, task lists, tables, code, quotes, footnotes, note boxes, local pictures, **formulas and Mermaid diagrams drawn**; light and dark; zoom |
| Find your way | a Contents list made from the headings; Find (Ctrl+F); links between local Markdown files open in the window, with Back |
| Stay current | the page refreshes, keeping its place, when another program saves the file |
| See the source | a Page / Source switch; the source is read-only |
| Save As | one **Save As…** (Ctrl+Shift+S) with the type to choose: Web page (HTML), PDF, or Markdown; also Copy as HTML / Copy as Markdown |
| Print | Print |

**View only** (Ron): nothing in the window edits the document. **Not in 1.0:** Word, converting a whole folder, live web addresses.

## 3. The window

One window, with the open files as tabs (Ron, 2026-12-24). A link to another document opens in the same tab, with Back.

```
+-----------------------------------------------------------------------------+
| File   Edit   View                                                          |
| [ readme.md x ]  notes.md x   index.html x                                  |
| [Open...]  [Save As...]  [Back]  (•) Page ( ) Source       Find [____] Next |
+------------------+----------------------------------------------------------+
| Contents         |                                                          |
|  Introduction    |   Introduction                                           |
|  Installing      |   The file, shown as a finished page, as wide as the     |
|    Windows       |   window (Ron, 2026-12-24).                              |
|  Questions       |                                                          |
+------------------+----------------------------------------------------------+
| C:\Notes\readme.md                     Updated 10:42    1,240 words    100% |
+-----------------------------------------------------------------------------+
```

- **Save As starts on the useful type:** Web page for a Markdown file, Markdown for an HTML file. PDF works for both.
- **Nothing open:** the window says what the program does, with *Open a file…*, *Open the sample*, "or drop a file here",
  and the recent files.
- **Help menu** in the family's order: Help for this screen (F1), Help on the web, Send feedback, Check for a new version, About.

## 4. Save As

**Markdown → HTML.** One self-contained `.html` file: the style is inside it. One choice before saving: *a complete web
page* (default) or *only the content*, to paste into an LMS or website editor. For a complete page, local pictures are put
inside the file, so it can be emailed; the window says how large that makes it. Formulas and
diagrams are saved already drawn, so the file needs no scripts and no internet, with their source kept inside so the page
can be turned back into Markdown.

**HTML → Markdown.** GitHub-style Markdown. A preview of the Markdown is shown before it is saved. Scripts and styles are left out. Pictures that
are inside the page become files in a folder beside the Markdown file.

**PDF.** The page as shown, always in the light colours, with the paper size to choose (Letter by default).

**After any of them:** where the file was saved, with *Open it* and *Show in folder*, and a plain list of what could not be
carried over ("2 merged table cells became ordinary cells"). The file being viewed is
never overwritten: Save As refuses its own name and says why.

### What the libraries do today (measured 2026-12-24)

19 small samples: Markdown → HTML → Markdown → HTML, comparing the two HTML results.

| Result | Samples |
|---|---|
| Identical (16) | headings, emphasis, nested lists, task lists, tables, `\|` in a cell, fenced code, quotes, pictures, links, footnotes, mermaid code blocks, escapes, front matter\*, line breaks, `<details>` |
| Changed (3) | **formulas** lose their `$`; **note boxes** (`> [!NOTE]`) become an icon's SVG code and loose text; **definition lists** become bullets |

\* The comparison cannot see front matter: it is not in the HTML at all, so going to HTML loses it. We must say so.

Also seen: a merged table cell loses its merge, and a page's navigation menu is kept as ordinary text. So we write our own
handling for the three changed cases and report the other losses. **Built 2026-12-24:** all 19 now come back the same; the
results on real files are in `DEVELOPMENT-PLAN.md`, phase 1.

## 5. How it is built

| Part | Choice | Why |
|---|---|---|
| App | WPF, .NET 10, `net10.0-windows10.0.19041.0`, WPF's own Windows 11 light and dark theme | the family's stack; the Store update check needs that target. One window needs no MVVM toolkit, so there is none |
| Markdown → HTML | **Markdig** 1.8.0 (BSD-2-Clause) | tables, task lists, footnotes and note boxes built in |
| HTML → Markdown | **ReverseMarkdown** 6.5.1 (MIT) plus our own converters | see the measurements above |
| Safety | **HtmlSanitizer** 11.0.103 (MIT) | Markdig passes `<script>` and `javascript:` links through; the sanitizer removed both in the test |
| Showing the page | **WebView2**, already used in Accessibility+, Gamify+ and TrafficLab+ | the page on screen and the saved HTML come from the same HTML and style |
| Formulas | **KaTeX** 0.19.1 (MIT), as MathML | the browser draws it with no extra fonts, and it keeps the formula's source |
| Diagrams | **Mermaid** 13.0.0 (MIT) | the format GitHub uses; adds about 2.7 MB to the program |
| Store packaging, About, updates | copied from `AccessibilityPlus` | the model for all three |

**Not reused:** `Learning.Wpf`'s `MarkdownView`. It draws lessons with the learning features and makes no HTML, so what a
person saw and what they saved would come from two different renderers.

Two projects and a test project:

```
src/MarkdownViewerPlus.Core    no window: reading files, both conversions, sanitizer, contents list, loss report
src/MarkdownViewerPlus.App     the window
tests/MarkdownViewerPlus.Tests
```

### Points to get right

- **An HTML file shows in the program's own plain style**, not its original layout: its styles and scripts are removed with
  everything else that is not trusted. The words, pictures, tables and links stay.
- **Only the program's own scripts run.** Drawing needs KaTeX and Mermaid, both shipped inside the program. The document is
  sanitized first, and the content policy lets only our scripts run, so a script in a document stays dead. Tried in Edge
  (WebView2's engine) on 2026-12-24: a formula and a flowchart were drawn, and the document's own script was blocked.
- **A formula or diagram with a mistake in it** shows its source with a short message, and the rest of the page is fine.
- **`$` is also money.** "$5 to $10" must not become a formula; this needs its own tests.
- **Web links** open in the person's browser, never in the window.
- **Pictures from the web** tell a server the file was opened. They are not loaded until the person clicks *Show pictures
  from the web* (Ron).
- **Serving the page:** through WebView2's request handler, not `NavigateToString`, which has a 2 MB limit and cannot reach
  pictures beside the file. The handler serves only picture files.
- **Text encoding:** read UTF-8 with or without a BOM, UTF-16 and older Windows text; write UTF-8.
- **Large files:** fast on real ones (155 KB in 0.1 s). Convert off the window's thread all the same.
- **Markdig's features are chosen one by one.** Its "advanced" set deletes text such as `{name}`.
- **How a drawn formula or diagram keeps its source** (the page script must write these, and `HtmlToMarkdown` reads them):
  KaTeX's own `<annotation encoding="application/x-tex">`, and `<figure data-mermaid="source">` round the diagram.

## 6. Privacy

No accounts, no AI, nothing collected. The program uses the network only when asked: pictures from the web, Check for a new
version, and links that open the browser. The privacy policy (`softwareplus.ai/markdownviewer/privacy/`) says exactly that.

## 7. Decisions

| # | Decision | By |
|---|---|---|
| D1 | The name is MarkdownViewer+, reserved on the Microsoft Store | Ron, 2026-12-24 |
| D2 | A simple viewer; Markdown → HTML and HTML → Markdown | Ron, 2026-12-24 |
| D3 | WebView2 shows the page; Markdig and ReverseMarkdown convert | proposed |
| D4 | Conversion always writes a new file and reports what was lost | proposed |
| D5 | Code name `MarkdownViewerPlus`; website folder `markdownviewer` | proposed |
| D6 | Icon: a white "M" with a down arrow and a "+", on the program's own colour | proposed |
| D7 | View only, with Save As | Ron, 2026-12-24 |
| D8 | Save As makes HTML and PDF (and Markdown from HTML, D2) | Ron, 2026-12-24 |
| D9 | Pictures from the web load after a single click | Ron, 2026-12-24 |
| D10 | Formulas and diagrams are drawn, in 1.0 | Ron, 2026-12-24 |
| D11 | Free | Ron, 2026-12-24 |
| D12 | Store identity as in §8 | Ron, 2026-12-24 |
| D13 | The open files are tabs in one window | Ron, 2026-12-24 |
| D14 | 500 recent files, found by parts of their name or folder | Ron asked for at least 100, 2026-12-24 |
| D15 | The icon: a white M and down arrow on plum, with the plus | Ron, 2026-12-24 |
| D16 | Free and open source, under the MIT license | Ron, 2026-12-24 |

## 8. The Microsoft Store identity

From Partner Center (Ron, 2026-12-24). The package manifest must match these exactly.

| | |
|---|---|
| Package/Identity/Name | `DeanEaglin.MarkdownViewer` |
| Package/Identity/Publisher | `CN=E88392BA-A722-4B3A-8372-04403A55AA63` |
| PublisherDisplayName | `Dean Eaglin` |
| DisplayName | `MarkdownViewer+` (the reserved name) |
| Package Family Name | `DeanEaglin.MarkdownViewer_xs303fgqvwdg8` |
| Store ID | `9PBDB6NZSKQQ` |
| Store page | https://apps.microsoft.com/detail/9PBDB6NZSKQQ |
