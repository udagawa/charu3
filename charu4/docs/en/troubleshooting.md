# Troubleshooting

## Hotkeys do not work

- A hotkey cannot be registered if another app already uses it. For any hotkey (popup key, stock mode key, stock mode paste key, an item's `HotKey=`), a tray notification appears when registration fails (once per key; again after pressing OK in Settings). Choose a different key in [Settings](settings.md#popup)
- A hotkey left empty is simply disabled, without a notification
- Over apps running as administrator, key input and hotkeys from a normally privileged Charu4 may not work (a Windows restriction). If needed, run Charu4 as administrator too

## Text is not pasted / wrong text is inserted

- If an app's paste key is not `Ctrl+V`, register [per-application key settings](settings.md#per-application-key-settings)
- For slow apps, increase "Paste wait"
- If that still fails, try setting the send method to "Message"

## `$SEL` does not get the selected text

- Try turning **Get selected text with UI Automation** (General settings) on or off (in some apps it may return a different range than copy)
- Increase "Copy wait" (the clipboard is checked up to 6 times at that interval)
- In apps where `Ctrl+C` is not copy, such as terminals, change the copy key in the per-application key settings

## The popup does not appear at the caret

Apps that do not expose the caret position (some browsers, Electron apps, etc.) show the popup at the mouse position.
Setting "Popup position" to a fixed position is another option.

## History is not recorded

- Check that a history folder exists (check "History folder" in a folder's properties)
- Check "Max size to record in history"
- Copies made while the popup is shown or during pasting are not recorded

## Data or settings from Charu3 are not picked up

Charu4 does not read `Charu3.ini` or `.c3d` files itself. Convert them to `Charu4.toml` / `Charu4.duckdb` with `charu4-migrate.exe`
and put them next to `Charu4.exe` or in `%APPDATA%\Charu4\` ([Migrating from Charu3](migration.md)).

## C# macros cause errors

Use **Validate C#** in the edit dialog to find the error. Runtime errors are shown as tray notifications.

## Collecting a log

Turn on **Write debug log** under "General" in Settings to write `charu4.log` (UTF-8) to the settings folder.
Please attach it when reporting a bug.
