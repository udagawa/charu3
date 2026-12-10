# Installation and startup

## Requirements

- Windows 10 (1809 or later) / Windows 11, x64 / ARM64
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)

## Installation

There is no installer. Copy the distribution folder anywhere you like (e.g. `C:\Tools\Charu4`) and run `Charu4.exe`.

To start it automatically with Windows, turn on **Start Charu4 when Windows starts** under "General" in
[Settings](settings.md).

## Uninstallation

1. Right-click the tray icon → **Exit**
2. Delete the folder
3. Delete the settings and data (`%APPDATA%\Charu4`) too if you no longer need them
4. If you enabled auto-start, turn it off in Settings first, or delete `Charu4` from
   the registry key `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`

## Where settings and data are stored

| Condition | Location |
|---|---|
| `Charu4.toml` exists in the same folder as `Charu4.exe` | The exe folder ("portable mode", e.g. carried on a USB drive) |
| Otherwise | `%APPDATA%\Charu4\` |

Stored files:

- `Charu4.toml` — Settings (UTF-8)
- `Charu4.duckdb` — Snippets, history, and other data
- `charu4.log` — Debug log (only when enabled in Settings)

**Open settings folder** in the tray menu opens this folder in Explorer.

## Basic usage

1. Run `Charu4.exe`; an icon appears in the system tray
2. While typing in Notepad or any other app, press **`Alt+X`** to show the tree (the popup) at the cursor
3. Select an item with `↑` `↓` and press **`Enter`** (or double-click) to paste it into the original app
4. Press `Esc` or `Alt+X` again to close without doing anything

!!! tip "Copy to the clipboard without pasting"
    Press `Shift+Enter` to only copy the item to the clipboard without pasting.

## Tray icon

| Action | Result |
|---|---|
| Left-click | Show the popup (can be changed to "Toggle stock mode" in Settings) |
| Right-click | Menu |

Tray menu:

- **Help** (opens this manual) / **About** / **Settings**
- **Data** — Add data / Clear one-time items / Lock all one-time items / Auto-detect icons
- **Stock mode** — On/off ([Stock mode](stock-mode.md))
- **Save data as** — Save the current data to another `.duckdb` (backup)
- **Switch data file** — Use another `.duckdb`
- **Open settings folder**
- **Macros** — Whether to expand macros
- **Exit**

## First launch

- Without `Charu4.toml`, Charu4 starts with the defaults. Without a data file, it creates a "History" folder (`Count=20` `Lock=yes`: keeps 20 items, saved as locked items) containing a sample date macro
- Charu3 settings and data are not read automatically. Convert them first with `charu4-migrate.exe` ([Migration](migration.md))
