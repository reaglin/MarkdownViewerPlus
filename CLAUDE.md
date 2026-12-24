# CLAUDE.md

The portfolio's shared guidance is in `..\CLAUDE.md` (loaded automatically); the rules every program follows are in
`..\docs\PROGRAM-RULES.md`, `..\USABILITY-CHECKLIST.md` and `..\RELEASES.md`.

## What this is

**MarkdownViewer+** (repo folder `MarkdownViewerPlus`; name reserved on the Microsoft Store by Ron, 2026-12-24): a simple
view-only program for Markdown files, with Save As: HTML and PDF, and HTML back to Markdown. Free. WPF on .NET 10, offline, no AI.

**Status, 2026-12-24:** the design is agreed in its main points and phase 1 is built: `src/MarkdownViewerPlus.Core` (reading files,
both conversions, the sanitizer, the saved page) with 63 tests. Phase 2 is built too: `src/MarkdownViewerPlus.App`, the viewer window; ⚠️ Ron's hand-test 1. Phase 3, Save As, is next.
**Build with `dotnet build MarkdownViewerPlus.slnx` before `dotnet test`: the tests alone do not build the window.** Read `docs/PLAN.md` (the design and its decisions), then
`docs/DEVELOPMENT-PLAN.md` (tasks, and the open questions for Ron).

## Rules for this program

- **Keep it simple.** It is a viewer first. A feature that is not opening, reading, finding, printing or converting needs
  Ron's yes before it is planned.
- **A document is untrusted.** Everything shown goes through the sanitizer; only the program's own scripts (KaTeX,
  Mermaid) run, never one from a document.
- **Never overwrite the file being viewed.** Save As always writes a new file, and says what could not be carried over.
