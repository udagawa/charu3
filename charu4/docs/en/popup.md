# Using the popup

The popup is the window that shows your snippets and history as a tree.

## Showing the popup

| Method | Default |
|---|---|
| Popup key | `Alt+X` (can also be a double press of a modifier key, e.g. `Ctrl` `Ctrl`) |
| Left-click the tray icon | Shown at the mouse position |
| Move the mouse to a screen corner | When enabled in Settings |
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
| `Shift+↑` `Shift+↓` | Jump to previous / next folder |
| `Shift+←` | Jump to the top-level parent |
| `Tab` | Check / uncheck (multiple paste) |
| `Ctrl+Space` | Check and move to the next item |
| `Delete` | Delete |
| `Ctrl+Z` | Undo a delete or folder clear (up to the last 20; not after Charu4 exits) |
| `F1` | Show contents |
| `F2` | Rename |
| `F3` / `Shift+F3` | Find next / Find dialog |
| `Alt` (alone) / Application key / right-click | Menu |
| Character keys | Filter (below) |

### Filter

Typing while the popup is shown opens an input box at the top and filters items in place.

- Searches titles and bodies, best matches first (title matches rank higher)
- Fuzzy: matches if the characters appear in that order (`mlad` → `mail address`).
  Case, full/half width and hiragana/katakana are ignored
- To type Japanese, turn the IME on (the input box accepts IME input)
- `↑` `↓` to select, `Enter` to paste, `Tab` to check, `Esc` to clear the filter (`Esc` again closes)
- While filtering, folders are hidden and only data items are listed

### Quick access

Turn off the setting "When typing → filter in place" to get Charu3-style quick access.
Typing a character while the popup is shown jumps to an item whose title starts with that character.
Keep typing to narrow down by prefix (resets after a short pause).

If you turn on the setting "Confirm when there is no input for a while", the item you jumped to is pasted directly.

### Multiple paste

Pressing `Tab` on an item checks it and shows checkboxes.
Press `Enter` on a checked item to paste all checked items, from top to bottom.
Checking a folder checks every item inside it.

## Mouse

- **Drag and drop** items to reorder them or move them into folders
- **Click the icon** of a one-time item to turn it into a locked item
- Hover over an item to see its contents in a tooltip (a thumbnail for image items)

## Context menu

| Menu | Description |
|---|---|
| Change icon | Change the item's icon type |
| Item → Lock / Make one-time | Change the item type |
| Item → Find | Find dialog |
| Item → Import / Export | Import `.duckdb` / `.c3d`, export the selected item and below |
| Multiple paste | Toggle check mode |
| Add data | Add below the selected item (or at the top of an open folder) |
| New folder | |
| Copy data / Paste data | Duplicate an item (a folder with its contents) |
| Delete / Clear folder contents | |
| Undo delete | Same as `Ctrl+Z` |
| Rename | |
| Settings | |
| Properties | Item edit dialog |
