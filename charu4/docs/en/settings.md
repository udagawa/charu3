# Settings

Open with **Settings** in the tray menu or the popup's context menu.
Press **OK** to save; changes take effect immediately.

## General

| Item | Description |
|---|---|
| Keep text chosen from the list on the clipboard | On by default (same as Charu3). When off, the clipboard is restored after pasting to its previous contents (including images, files and formatted text; up to 64 MB in total, text only beyond that). The clipboard used for `$SEL` and direct copy is always restored regardless of this setting |
| Record copied images in history | On by default. See [Images](data.md#images) |
| Get selected text with UI Automation | On by default. Gets `$SEL` without sending keys; falls back to the copy key when that fails |
| When the tray icon is clicked | Show popup / Toggle stock mode |
| Do not save data | For testing |
| Start Charu4 when Windows starts | Registers in `HKCU\...\Run` |
| Stock mode target check interval | Interval for switching key settings based on the foreground window |
| Write debug log | Writes `charu4.log` to the settings folder |

## Popup

| Item | Description |
|---|---|
| Popup / Toggle stock mode | Hotkeys. Click the field and press a key (Back/Delete to clear) |
| Popup position | Caret / mouse / top-left, top-right, center, bottom-left, bottom-right of the screen. The popup is always kept within the screen |
| Remember selection | Open with the previously chosen item selected |

Folder expand state is always remembered. Typing in the popup always [filters in place](popup.md#filter).

## Stock mode

See [Stock mode](stock-mode.md#settings).

## Visual

| Item | Description |
|---|---|
| Font / size | Tree text |
| Background / text / border color | |

Tooltips always show the title, contents, extended macros and dates.

## Key settings

Charu4 works by sending the **copy key** (`Ctrl+C`) and **paste key** (`Ctrl+V`) to the target app.
For apps with different keys (terminals, editors with custom key bindings, etc.), change them here.

| Item | Description |
|---|---|
| Send method | Key input (standard) / Message (sends `WM_COPY`, `WM_PASTE`, etc. directly) |
| Copy key / paste key | |
| Copy wait / paste wait | Time to wait after sending the key. When getting selected text, the clipboard is checked up to 6 times at the copy wait interval |
| Copy message / paste message | Messages sent with the "Message" method (hex `msg,wParam,lParam`) |
| Max size to record in history | Copies larger than this are not recorded in history (KB, -1 for unlimited). Text is counted in characters (1 KB = 1024 characters), images by PNG bytes |

### Per-application key settings

For apps matched by window title, these settings are used instead of the standard ones.

- Edit these on the **アプリごとの設定** ("Per-application settings") tab. Edits are kept when you move to another entry or tab. **OK** saves them all, and **キャンセル** (Cancel) discards them all
- **Match method**: starts with / ends with / contains / exact match
- If multiple settings match, pasting from the popup uses all of them. Stock mode paste uses only the first match
- **履歴に記録する最大サイズ (KB, -1 で無制限)** ("Max size to record in history (KB, -1 for unlimited)") can also be set per app. When the app matches, its value is used instead of the global one (default -1 = unlimited)

Example: paste with `Ctrl+Shift+V` in Windows Terminal

| Item | Value |
|---|---|
| Window title | `PowerShell` |
| Match method | Contains |
| Copy key | `Ctrl+Shift+C` |
| Paste key | `Ctrl+Shift+V` |

## Translation

Settings for [Translate](popup.md#translate). Off by default, because the history items being translated are sent to Anthropic.

| Item | Description |
|---|---|
| Use translation | Off by default. Turning it on tries the `claude` command with a short sample (no history is sent), and it stays on only if that works. Otherwise the reason is shown |
| Languages | Target languages and the key pressed in the popup (one letter or digit). The name is passed to the AI as is, so `British English` also works. An empty key becomes the first letter of the name (or the next one if taken). Clashing keys show a warning |
| Items translated together | 3 by default (1-10) |
| Automatic limit for items after the first | 2000 characters by default |
| Model | `haiku` by default (fast and cheap). Empty uses the `claude` command's default |
| Time to wait | 60 seconds by default |
| Command location | Full path of the `claude` command. Empty searches `PATH` and other usual places |

## Editing the settings file directly

`Charu4.toml` (UTF-8) can also be edited in a text editor. Exit Charu4 before editing.
The format is [TOML](https://toml.io/en/v1.0.0) (it differs from Charu3's `Charu3.ini`; convert an old `Charu3.ini` to `Charu4.toml` with the [migration tool](migration.md#settings)).

```toml
# version of the settings file format (written by Charu4; do not change)
format_version = 1

[general]
# also keep the chosen text on the clipboard
to_clipboard = true
# record copied images in history
record_image = true
# get the selection via UI Automation
selection_by_uia = true
# tray icon click (0: popup, 1: toggle stock mode)
tray_click = 0
# stock mode target watch interval (ms)
stock_watch_ms = 400
debug = false
log_file = "charu4.log"

[data]
# may be relative to the Charu4.toml folder
data_file = "Charu4.duckdb"

[popup]
# hotkeys are "Modifiers+Key" (empty = none)
hotkey = "Alt+X"
# no stock mode key by default (e.g. "Ctrl+NONCONVERT" for Ctrl+Muhenkan)
stock_key = ""
# 0: caret 1: mouse 2: top-left 3: top-right 4: center 5: bottom-left 6: bottom-right
position = 0
hold_select = true
width = 250
height = 350

[stock]
# don't record the same text copied twice in a row
skip_duplicate = true

[visual]
font = "Yu Gothic UI"
# 1/10 pt
font_size = 100
# colors are #RRGGBB
back_color = "#FFFFE0"

[keys]
# Key: send keys / Message: send messages
method = "Key"
copy = "Ctrl+C"
paste = "Ctrl+V"
copy_wait = 50
paste_wait = 50

# per-app key settings (repeat [[app]] as needed)
[[app]]
title = "Terminal"
# Forward / Backward / Include / Phrase (exact)
match = "Include"
copy = "Ctrl+Shift+C"
paste = "Ctrl+Shift+V"

# translation (uses the claude command)
[translate]
# use translation
enabled = false
# number of history items translated together (1-10)
recent = 3
# items after the first are sent automatically up to this many characters
max_chars = 2000
model = "haiku"
# time to wait (seconds)
timeout = 60
# full path of the claude command (empty = find it automatically)
command = ""

# target languages (repeat [[translate.language]] as needed; if there are none, English and the Windows display language)
[[translate.language]]
name = "English"
key = "E"
[[translate.language]]
name = "Japanese"
key = "J"

# macro templates (repeat [[template.macro]] as needed; if there are none, the default templates are used)
[[template.macro]]
name = "C#: date"
# data / folder / history (history folder) / all
target = "data"
# multi-line text goes in '''
text = '''
<charuCS>
DateTime.Now.ToString("yyyy/MM/dd")
</charuCS>'''

# templates for extended macros are [[template.data_macro]] (same format)
```

- Everything from `#` to the end of the line is a comment. When Charu4 saves, your comments and ordering are kept (only changed values are rewritten). Deleting a per-app key setting or a template in the settings dialog removes the comments inside that entry
- Strings go in `"…"`. If a string contains `\` or `"`, `'…'` lets you write it as is (e.g. `data_file = 'D:\Charu4\my.duckdb'`)
- Missing entries use their defaults. An entry with the wrong type (e.g. `width = "300"`) also uses its default
- If the file has a syntax error (an unclosed `"`, nothing after `=`, …), Charu4 shows a notification at startup and runs with the default settings. It does not overwrite the settings file in that case. The location (line, column) of the error is shown in the notification and the debug log. Restart Charu4 after fixing it
- `format_version` at the top is the version of the file format. A file in an older format is converted at startup, one version at a time up to the current one, and saved (missing entries get their defaults). The original file is kept as `Charu4.toml.v<old version>.bak`
- A file written by a newer Charu4 (newer `format_version`) is read as far as possible, but Charu4 does not overwrite it
