# Managing data

## Item types

| Type | Description |
|---|---|
| **Folder** | Groups items |
| **History folder** | A folder that copied text is added to automatically |
| **Locked item** | A regular snippet. Stays after pasting |
| **One-time item** | Disappears after being pasted once. Created by history and stock mode. Not saved to the data file |

To turn a one-time item into a locked item, click its icon or right-click → "Lock".
"Lock all one-time items" in the tray menu converts them all at once.

## Adding and editing

Right-click → **Add data** or **Properties** opens the edit dialog.

- **Text** — What gets pasted. "Insert macro" inserts a macro template. `Ctrl+Shift+K` deletes the line and `Alt+↑` / `Alt+↓` moves it up or down (with a selection, every line it touches; `Ctrl+Z` undoes it)
- **Paste file name** — Choose a file and insert its path
- **Validate C#** — Shown when the text contains `<charuCS>`. Checks C# macros for compile errors
- **Extended macros** — Settings that change how an item or folder behaves ([Extended macros](macros.md#extended-macros))
- **Name** — If left blank, generated from the beginning of the text
- **Type** — Locked item / one-time item (for folders, the "History folder" checkbox)
- **Icon** — "Auto" picks it from the text content (the kind of macro)

## History folders

Check **History folder** in a folder's properties to have copied text added automatically
to the top of that folder. Adjust the behavior with extended macros.

| Extended macro | Meaning | Default |
|---|---|---|
| `Count=20` | Number of items to keep | 2 |
| `Lock=yes` | Add items as locked items and save them (no = one-time items: they disappear when pasted and are not saved, so they are lost on exit) | no |
| `DuplicationMove=no` | Keep duplicates (by default the older copy is removed and the new one added at the top, keeping its lock) | yes |
| `ClearRec=yes` | Do not save history (cleared on exit, even with `Lock=yes`) | no |

Charu3's `Number=` `TitleLen=` `ClassHistory=` (tiered history) and `DuplicationCheck=` have been removed.
If they remain in migrated data, the edit dialog warns that they are removed and ignored.

Text larger than **Max size to record in history** under "Key settings" is not recorded.

The "History" (`履歴`) folder created on first run has `Count=20` `Lock=yes` (20 items, saved as locked items).

### Images

Copied images are also recorded in history (General setting **Record copied images in history**, on by default).

- The title is `[Image] width×height` (`[画像]` in the app). Hover to see a thumbnail
- Choosing it pastes the image (`BeforKey` / `AfterKey` work; no macro expansion)
- Stored as PNG. Images over 16 MB as PNG or over **Max size to record in history**, and images whose clipboard bitmap is over 64 MB, are not recorded
- When both text and an image are copied, the text is recorded
- Images are not recorded in stock mode
- Files, HTML and RTF are not recorded

## Saving

Data is saved to `Charu4.duckdb`. It is saved:

- When the popup closes
- A few seconds after history is added or edited
- On exit

One-time items (including history in history folders without `Lock=yes`) and the contents of history folders with `ClearRec=yes` are not saved.

The data file in use is recorded as `[data]` → `data_file` in `Charu4.toml`. If it is in the same folder as `Charu4.toml` (or below it),
it is written as a relative path, so you can move or copy the whole folder. Settings stay in `Charu4.toml` (UTF-8 text) so you can edit them in a text editor.

## Import, export, and backup

- **Export** (right-click → Item) — Write the selected folder and below to a separate `.duckdb` file
- **Import** — Import a `.duckdb` as an "Import" folder (convert Charu3 `.c3d` data with the [migration tool](migration.md) first)
- **Save data as** (tray) — Back up everything
- **Switch data file** (tray) — Switch to another data file (`.duckdb` only)

A `.duckdb` saved by a newer Charu4, or one that is not Charu4 data, is not opened (nothing is written to the file).

## Icons

| Icon | Meaning |
|---|---|
| Document with a blue folded corner | Locked item |
| Dashed document (blue) | One-time item |
| Red calendar | Date/time macro |
| Green play button | `$SHELL` (run a file) |
| Yellow folder with an arrow | `$RELATE` (open with associated app) |
| Text selected in blue (ab) | `$SEL` (selected text) |
| Clipboard | `$CLIP` (clipboard) |
| Key cap (K) | Key macro |
| Purple hexagon (C#) | C# macro |
| Puzzle piece | Plug-in (`$PLUG-IN`) |
| Photo | Image item |

"Auto-detect icons" in the tray menu reassigns the icons of all items based on their contents.
