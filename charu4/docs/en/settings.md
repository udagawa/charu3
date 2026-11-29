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

## Editing the settings file directly

`Charu4.ini` (UTF-8) can also be edited in a text editor. Exit Charu4 before editing.
The format is Charu4's own (it differs from Charu3's `Charu3.ini`; convert an old `Charu3.ini` to `Charu4.ini` with the [migration tool](migration.md#settings)).

```ini
[General]
; also keep the chosen text on the clipboard (1/0)
ToClipboard=0
; record copied images in history
RecordImage=1
; get the selection via UI Automation
SelectionByUIA=1
; tray icon click (0: popup, 1: toggle stock mode)
TrayClick=0
; stock mode target watch interval (ms)
StockWatchMs=400
Debug=0
LogFile=charu4.log
[Data]
; may be relative to the Charu4.ini folder
DataFile=Charu4.duckdb
[Popup]
; hotkeys are "Modifiers+Key" (empty = none)
HotKey=Alt+X
StockKey=Ctrl+NONCONVERT
; 0: caret 1: mouse 2: top-left 3: top-right 4: center 5: bottom-left 6: bottom-right
Position=0
HoldSelect=1
Width=250
Height=350
[Stock]
; don't record the same text copied twice in a row
SkipDuplicate=1
[Visual]
Font=Yu Gothic UI
; 1/10 pt
FontSize=100
; colors are #RRGGBB
BackColor=#FFFFE0
[Keys]
; Key: send keys / Message: send messages
Method=Key
Copy=Ctrl+C
Paste=Ctrl+V
CopyWait=50
PasteWait=50
; per-app key settings (App1, App2, ...)
[App1]
Title=Terminal
; Forward / Backward / Include / Phrase (exact)
Match=Include
Copy=Ctrl+Shift+C
Paste=Ctrl+Shift+V
[Templates]
; D: data, F: folder, R: history folder, A: all
Macro01=name@D@body
```

Lines starting with `;` or `#` are comments (Charu4 removes them when it saves). Comments cannot follow a value on the same line.
