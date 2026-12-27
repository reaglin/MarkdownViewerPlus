# MarkdownViewer+ 1.0.0 — Microsoft Store submission

What Partner Center asks besides the listing (`STORE_LISTING.md`). Written 2026-12-24. Ron submits.

## Before submitting

| # | Step | State |
|---|---|---|
| 1 | Hand-tests 1 to 4 (`docs/MANUAL-TESTING.md`) | ⚠️ Ron |
| 2 | The license: MIT (Ron, 2026-12-24), in `LICENSE` | done |
| 3 | Make the GitHub repository public (the listing, About and the website link to it) | done 2026-12-24 (Ron) |
| 4 | Website: program page, help, privacy policy, home tile and feedback entry | live 2026-12-27 |
| 5 | Build the package from the released commit: `packaging/make-msixupload.ps1` | built 2026-12-27 from `e34277a` on the dev machine, 71 tests pass, family name matches: `artifacts/MarkdownViewerPlus_1.0.0.0_x64_bundle.msixupload`; uploaded by Ron, Validated |
| 6 | Windows App Certification Kit: `packaging/run-wack.ps1`, on a computer that has the Windows SDK | no report on the dev machine when it was submitted (2026-12-27) |
| 7 | Partner Center (2026-12-27): every section Complete: free, Productivity, 3+ / Everyone, listing with six captioned screenshots, MIT license text, testers' notes. The package's capabilities make Partner Center set "uses personal information" to Yes and require the privacy URL. The seven search terms were typed; the box is empty after a reload (a known quirk) | done; submitted for certification by Ron 2026-12-27, in certification |

## After it is live

Program page: Store link and version. Home page: "Free on the Store". `apps.json` entry, `tools/status/programs.json`,
`RELEASES.md`, tag `v1.0.0`.

## Identity

`DeanEaglin.MarkdownViewer`, Store ID 9PBDB6NZSKQQ; all values in `docs/PLAN.md` section 8 and `packaging/AppxManifest.xml`.

## `runFullTrust` justification

> MarkdownViewer+ is a WPF desktop application, and runFullTrust is required for any desktop application packaged this way. It
> uses it to read the Markdown and web page files the user opens, to write the file the user saves, to keep its settings and
> its list of recent files under %LOCALAPPDATA%\MarkdownViewerPlus, and to open a link or a folder in the user's own browser
> or File Explorer. It does not access other applications' data and never needs administrator rights.

## Notes for certification

> MarkdownViewer+ needs no account, sign-in or payment. To try it: press **Open the sample** on the start screen, which shows
> headings, a table, a formula and a diagram. **Save As…** saves it as a web page, a PDF or Markdown. **Source** shows the
> file's text. **Recent…** lists the files opened before. To try the file types, open any .md file from File Explorer; it
> becomes a tab in the window. **File ▸ Make this the default for .md files…** opens Windows Settings, where the user chooses;
> the program does not change the default itself.
>
> Pages are shown with Microsoft Edge WebView2. Scripts in documents are never run. The internet is used only when the user
> clicks to show pictures from the web, and by Help ▸ Check for a new version, which asks the Microsoft Store. Other links open
> in the default browser.

## Age rating (IARC)

Expected: 3+ / Everyone. Violence, fear, sexual content, profanity, drugs, gambling: none. Purchases, user interaction, sharing of
user content, personal information, location, advertising: no. Unrestricted internet access: no.

## Product declarations

| Declaration | Answer |
|---|---|
| Purchases outside the Microsoft Store | No |
| Tested to meet accessibility guidelines | Left unticked, as for the other programs (2026-12-27). Keyboard use and control names were checked; Narrator and 150 % scaling were not |
| Depends on non-Microsoft drivers or NT services | No |
| Runs in Windows S mode | Answer as for the other programs (No) |
| Contains cryptography | Answer as for the other programs; this one has none of its own |

## Pricing and availability

Free, no trial, all markets, public, as soon as it passes certification. Windows 10 version 2004 or later, x64.
