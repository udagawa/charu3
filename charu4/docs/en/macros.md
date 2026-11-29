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
| `$WR` | Japanese era year (Reiwa), 2 digits | 07 |
| `$WH` | Japanese era year (Heisei), 2 digits (for compatibility) | 37 |
| `$M` | Month, 2 digits | 03 |
| `$MM` | Month (English) | Mar |
| `$D` | Day, 2 digits | 08 |
| `$d` | Day of week (Japanese character) | 土 |
| `$dd` | Day of week (English, abbreviated) | Sat |
| `$ddd` | Day of week (English) | Saturday |
| `$H` | Hour (24-hour) | 21 |
| `$h` | Hour (12-hour) | 09 |
| `$m` | Minute | 05 |
| `$s` | Second | 09 |
| `$ampm` | AM / PM in Japanese (午前 / 午後) | 午後 |
| `$AMPM` | AM / PM | PM |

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
    Only when pasting an item that uses `$SEL` does Charu4 send the copy key (`Ctrl+C`) to the target app to get the selected text.

### External programs

| Macro | Meaning |
|---|---|
| `$SHELL<command line>$SHELL` | Launch a program (waits for it to start, then continues pasting) |
| `$RELATE<file or URL>$RELATE` | Open with the associated app |

```
<charuMACRO>$RELATE<https://www.google.com/search?q=$SEL>$RELATE</charuMACRO>
```
→ Searches Google for the selected text (pastes nothing)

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

| Extended macro | Applies to | Meaning |
|---|---|---|
| `Macro=no` | All | Paste as-is without expanding macros |
| `Move=yes` | Folder | Move a pasted item to the top of the folder (frequently used items rise to the top) |
| `BeforKey=key;count;wait` | All | Press keys before pasting (spelling kept for Charu3 compatibility) |
| `AfterKey=key;count;wait` | All | Press keys after pasting |
| `HotKey=ctrl+shift+1` | All | Item: paste in one step / Folder: show the popup with that folder open |
| `DirectCopyKey=ctrl+alt+c` | All | Item: replace its text with the selected text / Folder: add the selected text as a new item |
| `TitleLen=40` | Folder | Title length of added items |
| For history folders | History folder | See [Managing data](data.md#history-folders) |

Hotkey syntax: `ctrl+alt+x`, `shift+F1`, `ctrl+0x41`; a double press of a modifier is `ctrl*2` `shift*2` `alt*2`.

## Disabling macros

- Write `Macro=no` on an item or folder
- Turn them off globally with **Macros → Do not expand macros** in the tray menu
