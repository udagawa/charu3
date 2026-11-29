# Using the popup

The popup is the window that shows your snippets and history as a tree.

## Showing the popup

| Method | Default |
|---|---|
| Popup key | `Alt+X` |
| Left-click the tray icon | Shown up-left of the mouse cursor (the popup's bottom-right corner at the cursor) |
| Hotkey assigned to an item | Shown with that folder open (`HotKey=` in [Extended macros](macros.md#extended-macros)) |

The position can be chosen in [Settings](settings.md#popup): caret position / mouse position / a screen corner / center.
In apps where the caret position is not available, the popup appears at the mouse position.

You can resize the popup by dragging its border. The size is remembered for next time.

## Keyboard

| Key | Action |
|---|---|
| `↑` `↓` | Move between items |
| `←` `→` | Collapse / expand folder |
| `Enter` | Confirm and paste (toggles a folder) |
| `Shift+Enter` | Copy to the clipboard without pasting |
| Double-click | Confirm and paste |
| `Esc` / popup key | Close |
| `Space` / `Shift+Space` | Next / previous item (wraps around) |
| `Shift+↑` `Shift+↓` | Jump to previous / next folder (visible folders with contents only; empty folders are skipped) |
| `Shift+←` | Jump to the top-level parent |
| `Tab` | Check / uncheck (multiple paste) |
| `Ctrl+Space` | Check and move to the next item |
| `Delete` | Delete |
| `Ctrl+Z` | Undo a delete or folder clear (up to the last 20; not after Charu4 exits) |
| `F1` | Show contents (does nothing for image items) |
| `F2` | Rename |
| `Alt` (alone) / Application key / right-click | Menu |
| Character keys | Filter (below) |

### Filter

Typing while the popup is shown opens an input box at the top and filters items in place.

- Searches titles and bodies, best matches first (title matches rank higher)
- Fuzzy: matches if the characters appear in that order (`mlad` → `mail address`).
  Case, full/half width and hiragana/katakana are ignored
- To type Japanese, turn the IME on (the input box accepts IME input)
- `↑` `↓` to select, `Enter` to paste, `Tab` to check, `Esc` to clear the filter (`Esc` again closes)
- While filtering, folders are hidden and only data items are listed (up to 200 items)

### Multiple paste

Pressing `Tab` on an item checks it and shows checkboxes.
While items are checked, pressing `Enter` (or double-clicking) on any item pastes all checked items, from top to bottom
(in filter result order while filtering).
Checking a folder checks every item inside it.

## Mouse

- **Drag and drop** items to reorder them or move them into folders
- **Click the icon** of a one-time item to turn it into a locked item
- Hover over an item to see its title, contents, extended macros and dates in a tooltip (a thumbnail for image items)

## Context menu

| Menu | Description |
|---|---|
| Change icon | Change the item's icon type |
| Item → Lock / Make one-time | Change the item type |
| Item → Import / Export | Import a `.duckdb`, export the selected item and below |
| Multiple paste | Toggle check mode |
| Add data | Add below the selected item (or at the top of an open folder) |
| New folder | |
| Copy data / Paste data | Duplicate an item (a folder with its contents) |
| Delete / Clear folder contents | |
| Undo delete | Same as `Ctrl+Z` |
| Rename | |
| Settings | |
| Properties | Item edit dialog |
