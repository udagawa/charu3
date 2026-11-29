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

- **Text** — What gets pasted. "Insert macro" inserts a macro template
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
| `Lock=yes` | Add items as locked items (no = one-time) | no |
| `Number=yes` | Add a sequence number to titles | no |
| `TitleLen=40` | Title length in characters | 32 |
| `ClassHistory=10` | Tiered history: when more than 10 items are directly inside, move them to a "tiered history" subfolder | none |
| `DuplicationCheck=yes` | Skip text identical to the previous entry | no |
| `DuplicationMove=no` | Keep duplicates (by default the older copy is removed and the new one added at the top, keeping its lock) | yes |
| `ClearRec=yes` | Do not save history (cleared on exit) | no |

Text larger than **Max size to record in history** under "Key settings" is not recorded.

### Images

Copied images are also recorded in history (General setting **Record copied images in history**, on by default).

- The title is `[Image] width×height` (`[画像]` in the app). Hover to see a thumbnail
- Choosing it pastes the image (`BeforKey` / `AfterKey` work; no macro expansion)
- Stored as PNG. Images over 16 MB as PNG, or over **Max size to record in history**, are not recorded
- When both text and an image are copied, the text is recorded
- Images are not recorded in stock mode
- Files, HTML and RTF are not recorded

## Saving

Data is saved to `Charu4.duckdb`. It is saved:

- When the popup closes
- A few seconds after history is added or edited
- On exit

One-time items and the contents of history folders with `ClearRec=yes` are not saved.

The data file in use is recorded as `[Environment]` → `DataFile` in `Charu4.ini`. If it is in the same folder as `Charu4.ini` (or below it),
it is written as a relative path, so you can move or copy the whole folder. Settings stay in `Charu4.ini` (UTF-8 text) so you can edit them in a text editor.

## Import, export, and backup

- **Export** (right-click → Item) — Write the selected folder and below to a separate `.duckdb` file
- **Import** — Import a `.duckdb` or Charu3 `.c3d` as an "Import" folder
- **Save data as** (tray) — Back up everything
- **Switch data file** (tray) — Switch to another data file

## Icons

| Icon | Meaning |
|---|---|
| Key | Locked item |
| Document | One-time item |
| Calendar | Date/time macro |
| Command | `$SHELL` (run a file) |
| Open file | `$RELATE` (open with associated app) |
| Select all | `$SEL` (selected text) |
| Paste | `$CLIP` (clipboard) |
| Keyboard | Key macro |
| Code | C# macro |

"Auto-detect icons" in the tray menu reassigns the icons of all items based on their contents.
