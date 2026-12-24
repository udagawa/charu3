# Security and privacy

## Macros that run things

The following macros run programs or open files and URLs when pasting.

| Macro | What it can do |
|---|---|
| `<charuCS>` / C# plug-ins (`.csx`) | Run arbitrary C# code with Charu4's privileges (including file access and networking) |
| `$SHELL<...>$SHELL` | Start a program |
| `$RELATE<...>$RELATE` | Open a file or URL with the associated app |
| `$PLUG-IN<...>$PLUG-IN` | Run a plug-in (`postMsg` can send any message to the target window) |

- When you import or switch to **data received from someone else** (`.duckdb`), Charu4 shows how many of these macros it contains and asks for confirmation.
  Only use data from trusted sources, or review it after importing
- Macros contained in the selected text or clipboard (`$SEL` / `$CLIP`), or in the results of plug-ins and C# macros, are never run.
  Even if crafted text contains `<charuCS>` `<charuMACRO_KEY>` `$SHELL<...>` `$RELATE<...>` `$PLUG-IN<...>` etc., it is pasted as plain text
- **Passing `$SEL` / `$CLIP` to `$SHELL`** puts the selected text straight into a command line.
  With an item like `$SHELL<cmd /c echo $SEL>$SHELL`, selecting crafted text and running it executes arbitrary commands.
  If you pass `$SEL`, limit it to `$RELATE` (opening as a URL) or processing in a C# macro
- C# macros time out after 5 seconds (up to 10 minutes with `// charu4: timeout=seconds`) and the paste is cancelled, but code that never stops (e.g. an infinite loop) **keeps running in the background**
  (.NET cannot forcibly abort threads). Restart Charu4 in that case

## Files read by plug-ins

- Only C# plug-ins (`.csx`) in the search folders (mainly their `plugins\`; [lookup](plugins.md#where-csx-files-are-looked-up)) are run.
  Even if the data says `$PLUG-IN<C:\somewhere\x.csx,...>` or `\\server\share\x.csx`, the path is ignored and only the name is used
- Dictionary files (e.g. for `repDic`) are also read only by relative paths inside the search folders. Absolute paths, `\\server\...` (UNC) and `..` are rejected
  (reading a UNC path sends your Windows credentials to that server)
- `.csx` files in the `plugins\` folders (under the settings folder, `%APPDATA%\Charu4` and the exe folder) get executed, so keep them where other users cannot write

## Clipboard history privacy

- Copies that password managers and the like mark as "do not keep in history" (`ExcludeClipboardContentFromMonitorProcessing`,
  `CanIncludeInClipboardHistory = 0`, `Clipboard Viewer Ignore`) are not recorded in history or stock
- Other copies are stored **unencrypted** in `Charu4.duckdb` if you have history folders.
  For apps you do not want recorded, set the per-app "maximum size to record in history" to `0` in [key settings](settings.md). To clear history on exit, use `ClearRec=yes` on the history folder
- The debug log (`debug = true`) does not contain clipboard or data contents. Warnings are logged with their first line only; `$SHELL` command lines, `$RELATE` targets and error details are not written

## What translation sends

- Translation is off by default. The check when you turn it on sends only a fixed sample (`Hello`). Even when it is on, only when you press a language key in the popup are the history items to [translate](popup.md#translate) (the latest 3 by default, if not translated yet) are sent to Anthropic through the `claude` command. Nothing is sent otherwise
- If recent history contains text you do not want to send, delete it from history first. Images, and copies marked "do not keep in history" as above, are never sent
- `claude` runs without tools (no file access or commands), in an empty temporary folder, and the conversation is not saved
- Translations are kept in memory only, never written to a file. The debug log records only counts, lengths and times

## Data files

- When opening a `.duckdb`, DuckDB extension auto-install/auto-load and external file access are disabled,
  so opening a received `.duckdb` causes no network access or reads/writes of other files
