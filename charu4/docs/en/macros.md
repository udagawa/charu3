# Macros

When you put "macros" in a snippet, they are replaced with the date, the selected text, etc. at paste time.
The same syntax as Charu3 works as-is. Use **Insert macro** in the edit dialog to insert templates.

## Text macros `<charuMACRO>`

Only the part enclosed in `<charuMACRO>` and `</charuMACRO>` is replaced
(the old `<charu2MACRO>` form also works).

```
今日は <charuMACRO>$Y年$M月$D日 ($d)</charuMACRO> です。
```
→ `今日は 2025年03月08日 (土) です。`

### Date and time

| Macro | Meaning | Example |
|---|---|---|
| `$Y` | Year, 4 digits | 2025 |
| `$y` | Year, 2 digits | 25 |
| `$WG` | Japanese era name (follows era changes) | 令和 |
| `$WY` | Japanese era year, 2 digits (01 for the first year) | 07 |
| `$M` | Month, 2 digits | 03 |
| `$MM` | Month (English) | Mar |
| `$D` | Day, 2 digits | 08 |
| `$d` | Day of week (Japanese character) | 土 |
| `$dd` | Day of week (English, abbreviated) | Sat |
| `$ddd` | Day of week (English) | Saturday |
| `$H` | Hour (24-hour) | 21 |
| `$h` | Hour (12-hour, 01–12; 0 and 12 o'clock are 12) | 09 |
| `$m` | Minute | 05 |
| `$s` | Second | 09 |
| `$ampm` | AM / PM in Japanese (午前 / 午後) | 午後 |
| `$AMPM` | AM / PM | PM |

Charu3's `$WR` (Reiwa year) and `$WH` (Heisei year) have been removed; use `$WG$WY` (era name + era year) instead.
The [migration tool](migration.md) converts `$WR` to `$WY` and `令和$WR` to `$WG$WY`, and warns about `$WH`.

### Selected text and clipboard

| Macro | Meaning |
|---|---|
| `$SEL` | Text that was selected in the target app when the popup was shown |
| `$CLIP` | Clipboard contents |

```
<charuMACRO>「$SEL」</charuMACRO>
```
→ Replaces the selected text with itself wrapped in Japanese quotation marks

!!! note
    Only when pasting an item that uses `$SEL` does Charu4 get the selected text. It first reads it through UI Automation,
    and sends the copy key (`Ctrl+C`) to the target app only when that fails (or nothing is selected).

Text inserted by `$SEL` and `$CLIP` is never interpreted as macros. Even if the selected text or clipboard contains `<charuMACRO>` `<charuCS>`
`<charuMACRO_KEY>` `$SHELL<...>` `$RELATE<...>` `$PLUG-IN<...>` etc., they are pasted as plain text, not executed.
The same applies to the results of plug-ins and C# macros.

### External programs

| Macro | Meaning |
|---|---|
| `$SHELL<command line>$SHELL` | Launch a program (waits for it to start, then continues pasting) |
| `$RELATE<file or URL>$RELATE` | Open with the associated app |

```
<charuMACRO>$RELATE<https://www.google.com/search?q=$SEL>$RELATE</charuMACRO>
```
→ Searches Google for the selected text (pastes nothing)

### Plug-ins

`$PLUG-IN<DLL name,argument>$PLUG-IN` calls a C# port of a DLL plug-in bundled with Charu3.
The folder and extension of the DLL name are ignored, so Charu3 data (`$PLUG-IN<.\plugin\input.dll,...>`) works as-is.
They are listed as **プラグイン: …** ("Plug-in: …") under **Insert macro** in the edit dialog (with a description tooltip; `.csx` files in the `plugins` folder appear as **C# プラグイン: …**).

Built-in plug-ins:

| DLL name | Argument | Result |
|---|---|---|
| `input` | `title` | Text entered in an input dialog (empty on Cancel / Esc) |
| `repDic` | `dictionary file,text` | Replace using a dictionary (`before<TAB>after` per line, applied top to bottom). `rep.dic` (full-width alphanumerics/symbols → half-width) is built in; a file with the same name takes precedence |
| `convText` | `type,text` | Convert line endings, case, full/half width, kana, tabs, remove blank lines, Base64 (types below) |
| `URLencode` | `text` | URL-encode (UTF-8). `charset=shift_jis,text` selects an encoding (Charu3 always used Shift_JIS) |
| `postMsg` | `s\|p,c\|a,message,wParam,lParam` (hex) | SendMessage / PostMessage to the target window (c = focus, otherwise active) |

`convText` types:

| Type | Conversion |
|---|---|
| 111–116 | Line endings: 111 CRLF→LF, 112 CRLF→CR, 113 LF→CRLF, 114 LF→CR, 115 CR→CRLF, 116 CR→LF |
| 141 / 142 | Upper → lower case / lower → upper case |
| 151–156 | 151 half→full width, 152 full→half width, 153 half→full-width katakana, 154 full→half-width katakana, 155 hiragana→katakana, 156 katakana→hiragana |
| 171–176 | 171/172/173 spaces→tabs (width 2/4/8), 174/175/176 tabs→spaces (width 2/4/8) |
| 211 | Remove blank lines |
| 414 / 416 | Base64 decode / encode |

Other Charu3 types (kanji code, box drawing, hex, comment removal, HTML 311–356, uudecode 411, quoted-printable 412, MIME header 413) have been removed; using them shows a warning.

The following Charu3 plug-ins are no longer built in. They are provided as [sample C# plug-ins](plugins.md#samples) in `samples/plugins`;
copy the `.csx` to the `plugins` folder to use them. Old calls such as `$PLUG-IN<.\plugin\countText.dll,$SEL>$PLUG-IN` then work as-is
(the DLL name resolves to `<name>.csx`).

| DLL name | Sample | Argument | Result |
|---|---|---|---|
| `countText` | `countText.csx` | `text` | Number of characters |
| `addBR` | `addBR.csx` | `text` | `<br>` at the end of each line |
| `addQuotation` | `addQuotation.csx` | `quote,text` | Prefix each line with the quote |
| `seline` / `sline` | `seline.csx` | `line number,text` | The given line (for data that calls `sline`, copy it as `sline.csx`) |

```
<charuMACRO>$PLUG-IN<repDic,rep.dic,$SEL>$PLUG-IN</charuMACRO>
<charuMACRO>Dear $PLUG-IN<input,Name>$PLUG-IN,</charuMACRO>
```

Files such as dictionaries are looked up in the settings folder → `%APPDATA%\Charu4` → the exe folder (each directly, then `plugin\`, then `plugins\`).
Your own DLL plug-ins can be rewritten in C# ([Writing plug-ins](plugins.md)).

## Key macros `<charuMACRO_KEY>`

Presses keys in the middle of pasting. The format is `key,key,...;count;wait(ms)`.

```
株式会社〇〇<charuMACRO_KEY>enter</charuMACRO_KEY>営業部<charuMACRO_KEY>tab;2</charuMACRO_KEY>
```

- Up to 16 keys, pressed together (e.g. `ctrl,s`)
- Count up to 256, wait up to 10000ms

Available key names: single characters such as `A`–`Z` `0`–`9`, `ENTER` `TAB` `ESC` `SPACE` `BS` `DEL` `INSERT` `HOME` `END`
`PAGEUP` `PAGEDOWN` `LEFT` `UP` `RIGHT` `DOWN` `SHIFT` `CTRL` `ALT` `WIN` `APPS` `F1`–`F24`
`NUM0`–`NUM9` `NUM*` `NUM+` `NUM-` `NUM.` `NUM/` `CAPSLOCK` `NUMLOCK` `SCROLLLOCK` `PAUSE` `PRINTSCREEN`
`SEMICOLON` `COMMA` `NONCONVERT` `CONVERT` `KANA` `KANJI`, and hex codes such as `0x41`.

## Extended macros

Write `key=value` lines, one per line, in the **Extended macros** field of an item's or folder's properties to change its behavior.
Settings on a folder also apply to the items inside it (the nearest parent wins).

While you type, unknown keys (typos, with a suggested key), value formats, and keys that have no effect on that kind of item are checked and shown as warnings below the field.
Pressing OK with warnings asks for confirmation. `BeforKey` is Charu3's spelling, but `BeforeKey` also works.

| Extended macro | Applies to | Meaning |
|---|---|---|
| `Macro=no` | All | Paste the text exactly as written, without expanding macros |
| `Move=yes` | Folder, item | Move a pasted item to the top of the folder (frequently used items rise to the top) |
| `BeforKey=key;count;wait` | All | Press keys before pasting (spelling kept for Charu3 compatibility) |
| `AfterKey=key;count;wait` | All | Press keys after pasting |
| `HotKey=ctrl+shift+1` | All | Item: paste in one step / Folder: show the popup with that folder open |
| `DirectCopyKey=ctrl+alt+c` | All | Item: replace its text with the selected text / Folder: add the selected text as a new item |
| For history folders | History folder | See [Managing data](data.md#history-folders) |

Hotkey syntax: `ctrl+alt+x`, `shift+F1`, `ctrl+0x41`. Charu3's double press of a modifier (`ctrl*2` `alt*2` etc.) has been removed and shows a warning.

## Disabling macros

- Write `Macro=no` on an item or folder
- Turn them off globally with **Macros → Do not expand macros** in the tray menu (this overrides `Macro=` on items and folders)

Either way the text is pasted exactly as written: `<charuMACRO_KEY>` key presses are not executed either, and `$SEL` does not send the copy key.
