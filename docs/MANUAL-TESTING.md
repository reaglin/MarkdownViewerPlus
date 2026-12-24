# MarkdownViewer+ — hand-testing

The program to test is `manual-test\MarkdownViewerPlus.exe` (one file, nothing to install). To make it again, close any
copy that is open and run this in the repo's folder:

```
dotnet publish src/MarkdownViewerPlus.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o manual-test
```

Record each step as ✅ / ❌ with a note; ❌ and notes go back into `DEVELOPMENT-PLAN.md`.

## Hand-test 1 — the viewer (phase 2, 2026-12-24)

Not in it yet: Save As and Print (phase 3), the Help menu and About (phase 4), the icon (phase 5).

1. Start it. Does the first screen say what the program is for and what to do first?
2. **Open the sample.** Headings, a table, a formula and a diagram show. Click a heading in Contents: the page goes there.
3. Open one of your own Markdown files with **Open…**: it opens in a second window.
4. **Drag a file** from File Explorer onto the start screen, and another onto an open page. Each opens. *(Not tested by Claude.)*
5. Press **Ctrl+F**, type a word, press Enter a few times: it goes from one to the next and counts them. Do the same in **Source**.
6. Leave a file open, change it in another editor and save: the page changes and stays at the same place.
7. Click a link to another Markdown file, then **Back**. Click a web link: your browser opens. *(The browser was not tested by Claude.)*
8. Open a file with pictures from the web: they wait for the one click.
9. **View ▸ Colors: dark**, then light. Zoom with Ctrl++, Ctrl+- and **Ctrl+mouse wheel**. *(Changing colors in an open window and the wheel were not tested by Claude.)*
10. Open an `.html` file. It shows its text and pictures in MarkdownViewer+'s own plain style. Is that what you expect?
