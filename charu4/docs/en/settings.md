# Settings

Open with **Settings** in the tray menu or the popup's context menu.
Press **OK** to save; changes take effect immediately.

## General

| Item | Description |
|---|---|
| Keep text chosen from the list on the clipboard | Off by default. When off, the clipboard is restored after pasting to its previous contents (including images, files and formatted text; up to 64 MB in total, text only beyond that). The clipboard used for `$SEL` and direct copy is always restored regardless of this setting |
| Record copied images in history | On by default. See [Images](data.md#images) |
| Get selected text with UI Automation | On by default. Gets `$SEL` without sending keys; falls back to the copy key when that fails |
| When the tray icon is clicked | Show popup / Toggle stock mode |
| Work around Word paste issue | Prevents duplicate records when pasting into Word in stock mode |
| Do not save data | For testing |
| Start Charu4 when Windows starts | Registers in `HKCU\...\Run` |
| Clipboard monitor reset interval | Periodically re-registers the clipboard monitor to keep it from stopping (0 to disable) |
| Stock mode target check interval | Interval for switching key settings based on the foreground window |
| Retries for getting selected text / pasting | For slow apps |
| Write debug log | Writes `charu4.log` to the settings folder |

## Popup

| Item | Description |
|---|---|
| Popup / Toggle stock mode | Hotkeys. Click the field and press a key (Back/Delete to clear) |
| Double-press modifier | Show the popup by quickly pressing `Shift` `Ctrl` or `Alt` twice. The detection time is configurable |
| Popup position | Caret / mouse / top-left, top-right, center, bottom-left, bottom-right of the screen |
| Caret position offset X / Y | Offset from the caret position |
| Keep within the screen | |
| Remember selection | Open with the previously chosen item selected |
| Remember folder expand state | When off, all folders are collapsed every time |
| Collapse other folders when opening a folder | |
| Turn off IME while the popup is shown | For quick access |
| When typing: filter in place | On by default. See [Filter](popup.md#filter). When off, quick access below is used |
| Quick access | Confirm after a delay / Case-insensitive / Delay before confirming |
| Show popup when the mouse is at a screen corner | Each of the four corners, check interval and area |

## Stock mode

See [Stock mode](stock-mode.md#settings).

## Visual

| Item | Description |
|---|---|
| Font / size | Tree text |
| Background / text / border color | |
| Tooltip | Title, contents, and date / contents only / none |

## Key settings

Charu4 works by sending the **copy key** (`Ctrl+C`) and **paste key** (`Ctrl+V`) to the target app.
For apps with different keys (terminals, editors with custom key bindings, etc.), change them here.

| Item | Description |
|---|---|
| Send method | Key input (standard) / Key input (Charu2Pro compatible) / Message (sends `WM_COPY`, `WM_PASTE`, etc. directly) |
| Copy key / paste key | |
| Copy wait / paste wait | Time to wait after sending the key |
| Copy message / paste message | Messages sent with the "Message" method (hex `msg,wParam,lParam`) |
| Max size to record in history | Copies larger than this are not recorded in history (KB, -1 for unlimited) |

### Per-application key settings

For apps matched by window title, these settings are used instead of the standard ones.

- **Match method**: starts with / ends with / contains / exact match
- If multiple settings match, pasting is done with all of them
- "Max size to record in history" can also be set per app

Example: paste with `Ctrl+Shift+V` in Windows Terminal

| Item | Value |
|---|---|
| Window title | `PowerShell` |
| Match method | Contains |
| Copy key | `Ctrl+Shift+C` |
| Paste key | `Ctrl+Shift+V` |

## Editing the settings file directly

`Charu4.ini` (UTF-8) can also be edited in a text editor. Exit Charu4 before editing.
Key names are the same as in Charu3's `Charu3.ini`. Macro templates can be added or changed in the `[MacroTemplate]` section
as `Macro_01=name@D@body` (D: data, F: folder, R: history folder, A: all).
