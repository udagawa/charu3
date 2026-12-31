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
| `Alt+E` / `Alt+J` | Translate recent history (off by default; [Translate](#translate)) |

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

### Translate

Translates your most recent history items (3 by default) in one go and lists each original with its translation, so you can pick one to paste.
It uses [Claude Code](https://claude.com/claude-code) (the `claude` command), so install it and log in first.
The history items being translated are sent to Anthropic ([What translation sends](security.md#what-translation-sends)).

It is off by default. Turn on **Use translation** under Translation in [Settings](settings.md#translation).

1. Copy the text to translate (a [history folder](data.md) is required)
2. Open the popup with `Alt+X`, keep holding `Alt` and press `E` (English) or `J` (Japanese)
3. Pick a row and press `Enter`

- Whatever language the original is in, it is translated into **every** registered language. For its own language, only obvious mistakes are fixed
- The default languages are English and the Windows display language. Change the languages and keys in [Settings](settings.md#translation)
- The modifier is the same as the popup key's (`Alt` when the popup key uses `Win`, for example)
- Translations are kept until Charu4 exits, so reopening the same history does not send it again
- Long items (over 2000 characters by default) are not translated automatically, except the newest one. Press `Enter` on the row to translate it. Items over 20,000 characters cannot be translated

| Key (translation list) | Action |
|---|---|
| `↑` `↓` | Move between rows |
| `E` / `J` | Switch language |
| `Enter` / double-click | Paste the translation (while translating, pastes as soon as it arrives) |
| `Ctrl+Enter` | Paste the original |
| `Shift+Enter` | Copy the translation to the clipboard without pasting |
| `F5` | Translate the selected row again |
| `F11` / top-right button | Maximize / restore (remembered until Charu4 exits) |
| `Esc` | Cancel and return to the tree |

After pasting from this list the clipboard is always restored, regardless of settings (except `Shift+Enter`). Macros in a translation are not run.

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
