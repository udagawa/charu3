# Charu4

Charu4 is a resident Windows tool that manages frequently used text (snippets) and your clipboard history in a tree,
lets you call it up with a single hotkey, and pastes into the app you are working in.
It is a rewrite in **C# + WPF** of **Charu3** (MFC/C++), which has been developed since 2002.

!!! note "Ported and developed only by AI"
    Charu4 has been ported and developed only by AI (Claude Code). All code, tests and documentation were written by AI,
    with no human code review.

!!! warning "Under development"
    Besides unit tests, the UI is covered by automated tests where possible, but it has not yet been tested by hand.
    Back up important data before using it.

## Features

- **Snippet pasting** — Press `Alt+X` to show the tree at the cursor, pick an item, and press `Enter`
- **Clipboard history** — Copied text is automatically recorded in a "history folder"
- **Stock mode** — Collect several copies in a row, then paste them in order with `Ctrl+V`
- **Multiple paste** — Check several items and paste them all at once
- **Macros** — Date/time, selected text, clipboard, launching external commands, automated key input
- **C# macros** — Write C# inside a snippet; it runs at paste time and the result is pasted
- **Per-item hotkeys** — Assign dedicated hotkeys to frequently used snippets or folders

## Main changes from Charu3

| | Charu3 | Charu4 |
|---|---|---|
| Implementation | MFC / C++ | C# / WPF (.NET 10) |
| Data | Proprietary binary (`.c3d`) | DuckDB (`Charu4.duckdb`) |
| Settings | `Charu3.ini` (Shift_JIS) | `Charu4.toml` (UTF-8, TOML) |
| Extensions | DLL plug-ins | C# ports of the bundled plug-ins, C# macros (`<charuCS>`), C# plug-ins (`.csx`) |
| Item icons | Document with a key for locked items, document for one-time items | Plain document for locked items, a picture for each kind of macro; only one-time items get a dashed document (blue) |

Charu3 data and settings can be converted with the migration tool `charu4-migrate.exe`. See [Migrating from Charu3](migration.md).
Some rarely used Charu3 features have been removed; the migration tool lists the ones your data and settings use.

## Start here

1. [Installation and startup](getting-started.md)
2. [Using the popup](popup.md)
3. [Macros](macros.md) / [C# macros](csharp-macros.md)
