# MarkdownViewer+ — development plan

The design is in `PLAN.md`. Started 2026-12-24. **Phases 1 (the conversion code), 2 (the viewer, with tabs) and 3 (Save As and Print) were built the same day.** ⚠️ Ron: hand-tests 1 to 3 in `MANUAL-TESTING.md`. Phase 4 was built the same day. Phase 5, the Store, is under way: the icon, the package and the default for .md files are built; the website pages and the listing are written and wait for Ron.

**What it is for (Ron, 2026-12-24):** a tool Ron made to read the Markdown files of the active projects (`CLAUDE.md`, plans), all day long. Ron adds
features as they are needed. So names that repeat in every project must always show which project they are from.

## How an item is marked

| Mark | Means |
|---|---|
| ⬜ | to do |
| ⚠️ | action needed from Ron: look at it, or answer a question (the row says which) |
| ✅ | done, and verified by Ron |

## Open questions for Ron

All asked 2026-12-24; Ron answered all six the same day.

| # | Question | Proposed | Answer |
|---|---|---|---|
| 1 | View only, or edit too? | View only | **View only, with Save As** (2026-12-24) |
| 2 | Which formats? | HTML and PDF | **HTML and PDF** (2026-12-24) |
| 3 | Load pictures from the web automatically? | No; one click shows them | **The single click** (2026-12-24) |
| 4 | Draw formulas and Mermaid diagrams? | Not in 1.0 | **Draw them** (2026-12-24): tasks 1.7, 2.7, 3.1 |
| 5 | Free, like most of the family? | Yes | **Yes, free** (2026-12-24) |
| 6 | From Partner Center: the Package/Identity/Name and the Store ID | — | **`DeanEaglin.MarkdownViewer`, 9PBDB6NZSKQQ** (2026-12-24); all of it in `PLAN.md` §8 |

## Phase 0 — the design and the repository

| # | Task | Done when |
|---|---|---|
| 0.1 | ⚠️ The design (`PLAN.md`): Ron to review | Ron agrees, or his changes are in |
| 0.2 | ⚠️ Built: GitHub repo `reaglin/MarkdownViewerPlus` (private), solution, Core, App and Tests | builds clean with warnings as errors |
| 0.3 | ⚠️ A line in `..\CLAUDE.md`'s Store index: in the shared repo on GitHub | in the shared repo on GitHub |

## Phase 1 — the core: reading and converting

⚠️ here means built and tested; Ron sees it through the window, hand-test 1.

**Tried on real files (1.6):** 138 Markdown files from ten repos and 60 pages of softwareplus.ai, each converted and back. All 198 kept
every word. 134 of the 138 Markdown files also kept their exact structure; the other four have small differences (an italic inside bold
is lost, for example). A 155 KB plan is ready to show in 0.1 s. The 7.4 s in the first test came from
thousands of identical headings, which the program now numbers itself. The try-out program was not kept in the repo.

| # | Task | Done when |
|---|---|---|
| 1.1 | ⚠️ Read a file: encodings, front matter, title | tests for each encoding |
| 1.2 | ⚠️ Markdown → HTML, sanitized; the contents list from the headings | scripts, event attributes and `javascript:` links removed; task-list boxes, note boxes and heading links kept |
| 1.3 | ⚠️ HTML → Markdown, with our converters for formulas, note boxes and definition lists | all 19 samples in `PLAN.md` §4 come back the same (front matter by its own test) |
| 1.4 | ⚠️ The loss report: front matter, merged cells, scripts, forms, embedded video | each has a test and a plain sentence |
| 1.5 | ⚠️ A complete page or only the content; local pictures put inside the file | the file still shows its pictures after it is moved to another folder |
| 1.6 | ⚠️ Real files: this folder's own READMEs and plans, and saved web pages; time large ones | converted and read through; the 7.4 s result explained |
| 1.7 | ⚠️ Recognise formulas and Mermaid blocks, and turn drawn ones back into their source | "$5 to $10" stays text; a saved page returns the same formulas and diagrams |

## Phase 2 — the viewer

⚠️ here means built and tried by driving the real window: opening, links and Back, Find, refresh after a save, a deleted file, light
and dark, pictures from the web, and the keyboard with the focus in the page. The tests cover the core, not the window.
Not tried: dragging files in, opening the browser, changing colors in an open window, Ctrl+wheel; they are in hand-test 1.

| # | Task | Done when |
|---|---|---|
| 2.1 | ⚠️ The window, the page view, Open, drag and drop, recent files, the empty screen, the sample | a first-time user can open and read a file |
| 2.2 | ⚠️ Local pictures; links: web → browser, local Markdown → here, with Back | a README with pictures in `../images` shows them |
| 2.3 | ⚠️ Contents list, Find, zoom, light and dark | keyboard works for all of it |
| 2.4 | ⚠️ Page / Source switch | |
| 2.5 | ⚠️ Refresh when the file changes on disk, keeping the place; a deleted file is explained | works with editors that save by replacing the file |
| 2.6 | ⚠️ Pictures from the web after a single click | nothing goes to the network before the click |
| 2.7 | ⚠️ Draw formulas (KaTeX) and diagrams (Mermaid), in light and dark, with no internet | a mistake in one shows its source and a message; a script in the document never runs |
| 2.8 | ⚠️ Tabs (Ron, 2026-12-24: "a tabbed file list at the top so we can open multiple files at the same time in different tabs"): every file opens in a tab, also one double-clicked in File Explorer while the program runs; an open file comes to the front; files with one name show their folders | several files open, switch and close by mouse and keyboard |

## Phase 3 — Save As

⚠️ here means built and tried in the real window: web page, PDF (Letter) and Markdown saved, from a light and a dark window; a web
page made from Markdown turned back with its formulas and diagrams; saving over an open file refused. 67 tests pass. Not tried:
printing on a printer, A4, "only the content" and the two Copy commands in the window; they are in hand-test 2.

| # | Task | Done when |
|---|---|---|
| 3.1 | ⚠️ Save As… with its types; Web page, with formulas and diagrams already drawn; Copy as HTML | the saved page looks like the window in a browser, offline, and has no scripts |
| 3.2 | ⚠️ Open HTML; Save As Markdown, with a preview; Copy as Markdown | the file being viewed cannot be overwritten |
| 3.3 | ⚠️ The result: where it was saved, Open it, Show in folder, what was not carried over | |
| 3.4 | ⚠️ Save As PDF, and Print | light colours; tables, code and diagrams not cut off at the page edge |

## Phase 4 — the family's rules, usability and hand-testing

| # | Task | Done when |
|---|---|---|
| 4.0 | ⚠️ Recent files (Ron, 2026-12-24: "reopen recent files (and a lot of them, as in at least 100)"): 500 are kept, on the start screen and with Ctrl+R; type parts of a name or folder to find one; several open at once | a file read weeks ago is open again in seconds |
| 4.1 | ⚠️ Built (the web pages it links to come with 5.3). Help menu: Help for this screen (F1), Help on the web, Send feedback, Check for a new version, About (Dr. Ron Eaglin's card, the links) | matches `USABILITY-CHECKLIST.md` 6.3–6.5 and `PROGRAM-RULES.md` |
| 4.2 | ⚠️ Done by Claude except 150 % scaling and a real screen reader (hand-test 3); findings below. UX review of every screen (walkthrough and heuristics), at 150 % scaling and with a screen reader | fixes recorded here |
| 4.3 | ⚠️ `docs/MANUAL-TESTING.md` and `manual-test\MarkdownViewerPlus.exe` | Ron's hand-test |
| 4.4 | ⚠️ The page grows and shrinks with the window (Ron, 2026-12-24: "make sure active viewing page expands when changing screen size"). Saved web pages keep a column of 50rem | maximize, drag, go back |

**UX review, 2026-12-24** (light and dark, normal and smallest window, keyboard only), all fixed: with the keyboard in the page, Alt+F and the
other menu keys did nothing; the recent list disappeared in the smallest window; the Find box stretched there; `docs\release` did not say which
project; both Find boxes and the splitter had no name for a screen reader; controls that are off did not say why.

**Blank page after a forced stop, 2026-12-24, fixed:** when the program was stopped by force with a dialog open, the next start showed an empty
page with no message, and a PDF failed with 0x800700AA ("in use"). The program now tries the page viewer first, uses a second folder
(`WebView2-2`) when the first is busy, and says so when neither works. The same steps failed 3 of 3 times before and passed 3 of 3 after.

## Phase 5 — the Microsoft Store

| # | Task | Done when |
|---|---|---|
| 5.1 | ⚠️ The icon: the Markdown "M and down arrow" with the family's plus. **Ron chose it, 2026-12-24** ("I like the M icon (Icon B)"), from `resources/images/icon-options.png`. Drawn by `packaging/make-icon.py` | Ron has seen it in the program and on the taskbar |
| 5.2 | ⚠️ Built: the Store package (`packaging/make-msixupload.ps1`; the family name matches Partner Center). `.md` and `.markdown` open with it, `.html` is offered under "Open with". Not installed or run as a package yet: that needs a trusted certificate or the Store | a double-click on a `.md` file opens it in the installed copy |
| 5.2a | ⚠️ File ▸ Make this the default for .md files (Ron, 2026-12-24: "make sure it can be used as a default for md files"). Works for the hand-test copy too, without the Store: it adds itself to Windows' list for this user, and Ron chooses it in Settings | a double-click opens a tab |
| 5.3 | ⚠️ Approved by Ron 2026-12-24, live 2026-12-27: program page, help and privacy policy, on `main` of SoftwarePlus; the deploy command is in `docs/release/STORE_SUBMISSION.md`, step 4. A copy to look at: `artifacts/site-preview/markdownviewer/index.html`. `apps.json` waits for the Store | Ron has read them; deployed; live |
| 5.4 | ⚠️ Written: the listing, six screenshots and the submission answers (`docs/release/`). The licenses of the open-source parts are in Help ▸ About. Submitted by Ron 2026-12-27, in certification | Ron submits; `RELEASES.md` has its row |
| 5.5 | ⚠️ Free and open source (Ron, 2026-12-24). MIT license chosen by Ron and the GitHub repository made public the same day. All commits were searched for keys, passwords and private paths: none found | the repository is public and has a `LICENSE` |

## Next version

| # | Task | Done when |
|---|---|---|
| N.1 | Splash screen with the softwareplus.ai band (Ron, 2026-12-27; `..\docs\PROGRAM-RULES.md`), at least 3 seconds. **Never when a file is double-clicked** (Ron). Model: `..\GamifyPlus\src\GamifyPlus.App\ProgramSplash.cs`; picture `..\docs\program-splash\samples\markdownviewer.png` . ⚠️ Built 2026-12-27, for the version after 1.0.0: started and timed both ways, 71 tests pass. **The tag `v1.0.0` belongs on the submitted commit, not on this one** | Ron has seen both ways of starting it |

## References

- `MANUAL-TESTING.md` — the hand-tests, and how to make the program to test
- `PLAN.md` — the design, the measurements and the decisions
- `..\..\USABILITY-CHECKLIST.md` — what every screen must meet, and the manual-test template
- `..\..\docs\PROGRAM-RULES.md` — the rules every program follows (in the shared repo on GitHub; pull to get it)
- `..\..\AccessibilityPlus\` — the model for About, the update check, WebView2 and packaging
