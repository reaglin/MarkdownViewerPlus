# MarkdownViewer+ — hand-testing

The program to test is `manual-test\MarkdownViewerPlus.exe` (one file, nothing to install). To make it again, close any
copy that is open and run this in the repo's folder:

```
dotnet publish src/MarkdownViewerPlus.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o manual-test
```

Record each step as ✅ / ❌ with a note; ❌ and notes go back into `DEVELOPMENT-PLAN.md`.

## Hand-test 1 — the viewer (phase 2, 2026-12-24)

Not in it yet: the Store version, and the web pages that Help links to and About (phase 4), the icon (phase 5).

1. Start it. Does the first screen say what the program is for and what to do first?
2. **Open the sample.** Headings, a table, a formula and a diagram show. Click a heading in Contents: the page goes there.
3. Open one of your own Markdown files with **Open…**: it opens in a second tab.
4. **Drag a file** from File Explorer onto the start screen, and another onto an open page. Each opens. *(Not tested by Claude.)*
5. Press **Ctrl+F**, type a word, press Enter a few times: it goes from one to the next and counts them. Do the same in **Source**.
6. Leave a file open, change it in another editor and save: the page changes and stays at the same place.
7. Click a link to another Markdown file, then **Back**. Click a web link: your browser opens. *(The browser was not tested by Claude.)*
8. Open a file with pictures from the web: they wait for the one click.
9. **View ▸ Colors: dark**, then light. Zoom with Ctrl++, Ctrl+- and **Ctrl+mouse wheel**. *(Changing colors in an open window and the wheel were not tested by Claude.)*
10. Open an `.html` file. It shows its text and pictures in MarkdownViewer+'s own plain style. Is that what you expect?

## Hand-test 2 — tabs, Save As and Print (phases 2.8 and 3, 2026-12-24)

1. In **Open…**, choose three files at once: three tabs. Switch with the mouse and with **Ctrl+Tab**.
2. With the program running, open a `.md` file from File Explorer with *Open with ▸ MarkdownViewerPlus.exe*: it becomes a tab here.
3. Close tabs with **×**, **Ctrl+W** and the middle mouse button. After the last one the start screen is back.
4. Open so many files that the tabs do not fit. Turn the mouse wheel over them. *(Not tested by Claude.)*
5. **Save As…** a Markdown file as *Web page, complete*. **Open it**: does it look right in your browser?
6. Save it as *PDF, Letter paper*. Look at the page breaks. Try *A4* if you use it. *(A4 was not tested by Claude.)*
7. Save it as *Web page, only the content* and paste that into an LMS page's HTML view. *(Not tested by Claude.)*
8. Open an `.html` file and save it as Markdown: you see the Markdown first. Is it what you hoped for?
9. Try to save a file under its own name: it is refused, and the file is unchanged.
10. **File ▸ Print…** on your printer. *(Not tested by Claude.)*
11. **Edit ▸ Copy as HTML** and **Copy as Markdown**, then paste into another program. *(Not tested by Claude.)*

## Hand-test 3 — recent files and Help (phase 4, 2026-12-24)

1. Read a few `CLAUDE.md` and plan files from different projects, then close all the tabs. Does each row say which project it is from?
2. Press **Ctrl+R**, type parts of a project and a file, such as `plc plan`, and press Enter.
3. Mark several files with Ctrl+click and press Enter: each opens in a tab.
4. Remove one with **Delete**. Rename a file in File Explorer, then try to reopen it from the list. *(Clear the list was not tested by Claude.)*
5. **F1**: is the help what you would want to read? **Help ▸ About**: are the words about you right?
6. If you use 150 % scaling or Narrator, look at each screen once. *(Not tested by Claude.)*
7. Maximize the window and drag its edge while a file is open: the page fills the width each time.

## Hand-test 4 — the icon and the double-click (5.1, 5.2a, 2026-12-24)

1. Look at the icon (B, your choice) in the window, on the taskbar and in File Explorer.
2. **File ▸ Make this the default for .md files…**, OK. In Settings click **.md**, choose MarkdownViewer+ and press **Set default**. Do the same for **.markdown**.
3. Double-click a `.md` file with the program closed, and another with it open: the second becomes a tab, and the window comes to the front.
4. Choose the command again: it says that the program is already the default.

The default points at this copy, `manual-test\MarkdownViewerPlus.exe`; do not move it. When the Store version is installed, choose the default once more, there.

For whoever tests by script: set `MARKDOWNVIEWER_DATA` to another folder, so that Ron's own list and open window are left alone.
