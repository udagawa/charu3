# Architecture

Charu4 reimplements Charu3 (MFC) in C#, keeping its behavior while separating the logic from the UI.

## Project structure

```mermaid
graph LR
    App["Charu4.App<br/>(WPF, net10.0-windows)"] --> Core["Charu4.Core<br/>(net10.0)"]
    App --> Scripting["Charu4.Scripting<br/>(Roslyn)"]
    Scripting --> Core
    Migrate["Charu4.Migrate<br/>(charu4-migrate.exe)"] --> Core
    Tests["Charu4.Core.Tests<br/>(xUnit)"] --> Core
    Tests --> Scripting
    Tests --> Migrate
    AppTests["Charu4.App.Tests<br/>(xUnit, Windows)"] -.->|links Interop sources| App
    Core --> DuckDB[("DuckDB.NET")]
```

| Project | Role | Depends on |
|---|---|---|
| `Charu4.Core` | Data model, tree operations, DuckDB storage, settings, macro expansion. **No dependency on the Windows API** | DuckDB.NET, Tomlyn |
| `Charu4.Scripting` | Runs C# macros (`<charuCS>`) | Microsoft.CodeAnalysis.CSharp.Scripting |
| `Charu4.App` | Resident process, tray, hotkeys, clipboard monitoring, key input, popup, dialogs | WPF (Fluent theme) |
| `Charu4.Migrate` | Migration CLI (`charu4-migrate.exe`): `.c3d` / other tools' formats → DuckDB and `Charu3.ini` → `Charu4.toml`. `C3dReader`, other tools' formats (`Formats/`, ports of the old `RW_*.dll`) and `Legacy` (replacing removed features and warning about them) live **only here, not in the app** | Core |
| `Charu4.Core.Tests` | Unit tests for Core / Scripting / Migrate (also run on Linux) | xUnit |
| `Charu4.App.Tests` | Tests for App's Win32 Interop (Windows only; links the `Interop` sources) | xUnit, Core |

Because Core is OS-independent, the logic tests can be run with just `dotnet test` on WSL/Linux.

## Layers (inside App)

```mermaid
graph TB
    subgraph UI["Views (WPF)"]
        Popup[PopupWindow]
        Edit[DataEditWindow]
        Settings[SettingsWindow]
    end
    Controller["AppController<br/>(formerly CCharu3App in Charu3)"]
    subgraph Interop["Interop (Win32 P/Invoke)"]
        Msg[MessageWindow]
        Hot[HotKeyManager]
        Clip[ClipboardService]
        Input[InputSender]
        Focus[FocusInfo]
        Tray[TrayIcon / NativeMenu]
    end
    subgraph CoreL["Charu4.Core"]
        Tree[DataTree]
        Store[DuckDbDataStore]
        Macro[MacroEngine]
        Conf[Charu4Settings]
    end
    UI --> Controller
    Controller --> Interop
    Controller --> CoreL
    UI --> CoreL
    Macro --> Runner["CSharpMacroRunner<br/>(Charu4.Scripting)"]
```

- **AppController** is the single controller that holds the application-wide state (phase, stock mode, paste target)
- **MessageWindow** is a hidden Win32 window that receives `WM_HOTKEY` `WM_CLIPBOARDUPDATE` `WM_TIMER` and tray notifications and turns them into AppController events. It runs on the WPF message loop (the UI thread)
- Processing runs synchronously on the **UI thread** (as in Charu3). Waits after sending keys also use `Thread.Sleep`, so the UI is blocked while pasting, but this is not a problem because the popup is already closed by then.
  The exception is items with C# macros, `$SHELL` or plug-ins: their macros are expanded on a background thread (`RunMacroAsync`) and pasting resumes on the UI thread

## Startup sequence

```mermaid
sequenceDiagram
    participant P as Program.Main
    participant A as App
    participant C as AppController
    P->>P: Check for multiple instances with a Mutex
    P->>A: Application.Start
    A->>A: DispatcherShutdownMode = OnExplicitShutdown<br/>(stay resident without a window)
    A->>C: Start()
    C->>C: Charu4Settings.LoadOrCreate (decide settings file location)
    C->>C: Create MessageWindow / Clipboard / HotKey / Tray
    C->>C: LoadData (DuckDB, or create the initial tree if missing)
    C->>C: Create PopupWindow (hidden)
    C->>C: Start clipboard monitoring, timers, register hotkeys
    C->>C: Phase = Idle
```

## Phases (state transitions)

Charu3's `PHASE_*` values are kept as the `Phase` enum. The phase decides which events are accepted,
preventing Charu4's own clipboard changes from being recorded and hotkeys from re-entering.

```mermaid
stateDiagram-v2
    [*] --> Start
    Start --> Idle: Start() completed
    Idle --> Popup: Popup key / tray / folder hotkey
    Popup --> Lock: Confirm or cancel (OnPopupClosed)
    Lock --> Idle: Paste and save completed
    Idle --> Lock: History recording / stock paste / item hotkey
    Idle --> Option: Settings
    Popup --> Option: Settings (from the popup)
    Option --> Idle
    Option --> Popup
```

| Phase | Accepts |
|---|---|
| `Idle` | All hotkeys, clipboard recording, timers |
| `Popup` | Only the popup key (= close). Item hotkeys are unregistered |
| `Lock` | Nothing (processing) |
| `Option` | Nothing (all hotkeys are unregistered while the settings window is shown) |

## Data model

```mermaid
classDiagram
    class DataTree {
        List~DataItem~ Roots
        int MaxId
        Add() Delete() Edit() MoveByDrop() PasteCopy()
        AddToHistoryFolders() GetOneTimeItem() AddStock()
        Filter() TrueNext()
        FromRecords() ToRecords()
    }
    class DataItem {
        int Id
        DataKind Kind
        IconKind Icon
        string Title
        string Data
        string Macro
        DateTime Created / Updated
        DataItem Parent
        List~DataItem~ Children
    }
    class FlatRecord {
        Id, ParentId, Kind, Icon, Title, Data, Macro, Created, Updated
    }
    DataTree "1" o-- "*" DataItem
    DataItem "1" o-- "*" DataItem : Children
    DataTree ..> FlatRecord : save/load
```

- Charu3 managed both a `list<STRING_DATA>` (a flat list linked by parent ID) and the Win32 TreeView's `HTREEITEM`s. In Charu4, **the `DataItem` tree itself is the source of truth**, and the order is the order of `Children`
- It is converted to parent-ID-based `FlatRecord`s only for saving and migration
- `DataKind` uses the same bit values as Charu3 (`OneTime=1 Lock=2 Folder=4 History=8 FolderOpen=0x10`); `IconKind` uses the same values plus `CSharp=8` and `Image=9`

### DuckDB schema

```sql
CREATE TABLE items (
  id          INTEGER PRIMARY KEY,
  parent_id   INTEGER NOT NULL,   -- -1 for root
  sort_order  INTEGER NOT NULL,   -- display order (depth-first sequence)
  type        VARCHAR NOT NULL CHECK (type IN ('data', 'onetime', 'folder', 'history')),
  expanded    BOOLEAN NOT NULL DEFAULT false,   -- whether the folder is open
  icon        VARCHAR NOT NULL DEFAULT 'default',  -- default / date / exe / relate / select / clip / plugin / key / csharp / image
  title       VARCHAR NOT NULL,
  data        VARCHAR NOT NULL,
  options     VARCHAR NOT NULL DEFAULT '',  -- extended macro (key=value lines, same text as the edit dialog)
  created_at  TIMESTAMP,
  updated_at  TIMESTAMP,
  image       BLOB                -- PNG of an image item
);
CREATE TABLE meta (key VARCHAR PRIMARY KEY, value VARCHAR);  -- schema_version (3), saved_at
```

- Schema version 3 (I14) drops Charu3's bit flags (`kind`) and numbers (`icon`) for columns readable from the DuckDB CLI and other tools. `DuckDbDataStore.TypeName/KindOf/IconName/IconOf` convert to and from the in-memory `DataKind` / `IconKind`
- v1/v2 files are migrated to v3 automatically when opened (`MigrateFromV2`: convert-copy into a new table → drop the old one → rename, in one transaction)
- Extended macros (`options`) are stored as text, not split into columns (so they come back exactly as written, including comments and unknown keys)

- Saving writes **only the difference from what was last loaded/saved** in a transaction (`DELETE` for removed rows, `INSERT OR REPLACE` for new/changed rows, `UPDATE` of `sort_order` for order-only changes). Nothing is opened when nothing changed. Only the first save to a database that was not loaded (export, etc.) DELETEs all rows and bulk-INSERTs with the Appender
- Loading uses `ORDER BY sort_order` → `DataTree.FromRecords` to build the parent-child structure. Duplicate IDs are renumbered, and items whose parent is not found are placed at the root
- One-time items and children of `ClearRec=yes` folders are excluded by `ToRecords(forSave: true)`

### Legacy `.c3d` format

Read by `C3dReader` in `Charu4.Migrate` (the app does not read `.c3d`).

```
"Charu3Data1.0" (Shift_JIS) | "Charu3Data1.1" (UTF-16LE)
repeated: kind(1) icon(1) id(4) parentId(4) created(time_t) edited(time_t)
          titleLen(4) title  dataLen(4) data  macroLen(4) macro   * Len is in bytes
```

`time_t` is 4 bytes in VC6 builds and 8 bytes in VS2005 and later, so the reader first tries **whether the file reads exactly to the end with 4 bytes**, and if not, reads it again with 8 bytes.

## Settings

`Charu4Settings` reads and writes `Charu4.toml` (TOML: `[general]` `[popup]` `[keys]` `[[app]]` `[[template.macro]]` etc.; hotkeys like `"Ctrl+Shift+F1"`, colors as `"#RRGGBB"`). `Charu3.ini` (with original spellings such as `[PouupSetting]`) is read only by the migration tool's `Charu3Ini`.

- `TomlDoc` edits Tomlyn's syntax tree (including comments and whitespace) in place. Saving re-reads the file, replaces only the keys whose values changed, and writes only if something changed, so the user's comments, ordering and unknown keys are kept. New keys go at the end of their table; new tables go in a fixed place (`[[app]]` after `[keys]`, etc.)
- On a syntax error the settings go to `LoadError` and defaults are used; `Save` / `SaveEnv` write nothing and return false (the app shows a tray notification)
- A key with the wrong value type uses its default. Saved as UTF-8 (no BOM) with LF line endings. Multi-line strings (templates) are written as `'''…'''` and read back with CRLF
- `IniFile` (INI that can also read cp932) exists only in the migration tool, for reading Charu3.ini
- The settings window edits a `Clone()`d copy and swaps it in on OK (cancel has no effect)
- The location is decided in `LoadOrCreate` (portable if `Charu4.toml` is in the exe folder, otherwise `%APPDATA%\Charu4`)
- Keys of removed settings are neither read nor written. Converting `Charu3.ini` and warning about removed settings is done by `Charu4.Migrate/Legacy.ConvertIni`

## Macro engine

```mermaid
flowchart LR
    D[Item text] --> E{macro=no?}
    E -- yes --> R[As-is]
    E -- no --> M["Expand &lt;charuMACRO&gt;<br/>date / $SEL / $CLIP /<br/>$RELATE / $SHELL"]
    M --> CS["Run &lt;charuCS&gt;<br/>(CSharpMacroRunner)"]
    CS --> S["SplitKeyMacros<br/>split at &lt;charuMACRO_KEY&gt;"]
    S --> P[Alternate text paste and key input]
```

- `MacroEngine.Expand` is a faithful port of Charu3's `convertMacro`. To avoid accidentally expanding tags contained in `$SEL` `$CLIP`, it uses the same `@c3m` escaping as Charu3
- External operations (`$SHELL` `$RELATE`, warning notifications) are delegated to App through the `IMacroHost` interface, so Core stays testable
- `<charuCS>` runs via `ICSharpMacroRunner` after normal macro expansion. Its result is not expanded again

### Plug-ins (`$PLUG-IN<>`)

```mermaid
flowchart LR
    T["$PLUG-IN&lt;dll,arg&gt;"] --> E["MacroEngine.ExpandPlugins"]
    E --> R["IMacroPluginResolver<br/>(CSharpPluginResolver)"]
    R -- "plugins\name.csx exists" --> CSX["CSharpMacroRunner.RunFile<br/>(Arg = argument)"]
    R -- otherwise --> B["PluginRegistry.FindMacro<br/>(built-in IMacroPlugin)"]
```

- Of Charu3's DLL plug-ins, input / repDic / convText / URLencode / postMsg are ported to C# in `Charu4.Core/Plugins/Macro/*Plugin.cs` (`IMacroPlugin`), enumerated by reflection in `PluginRegistry`. countText / addBR / addQuotation / seline are not built in but are `samples/plugins/*.csx` (the DLL name resolves to `<name>.csx`, so old data works as-is)
- DLL references are matched by name without path or extension (`PluginRegistry.DllNameOf`), so Charu3 data works as-is
- External operations (input dialog, SendMessage, warnings) go through `IPluginHost` (implemented by AppController). Files are found by `PluginContext.FindFile` in the search folders
- `ExpandPlugins` undoes the `@c3m` escaping of the argument before the call and escapes the result so it is not expanded again. Unknown plug-ins produce a warning and the tag is removed
- `CSharpPluginResolver` lives in Scripting and gives user `.csx` files priority over built-ins

### C# macros (`CSharpMacroRunner`)

- Compiles with `CSharpScript.Create<object>(code, options, typeof(ScriptGlobals))` and **caches the `CreateDelegate()` result keyed by the SHA-256 of the code**
- The globals object `ScriptGlobals` provides `Arg` `ScriptDir` `Sel` `Clip` `Title` `Data` `WindowTitle` `Now` `Cancel` `Keys.Send` `Shell` `Open`. External operations go through `IScriptActions` (implemented by App)
- 5-second timeout with `Task.Run` + `Wait(Timeout)` (extended with `// charu4: timeout=seconds`). Errors become `MacroScriptException`; AppController shows a notification and cancels the paste

## Win32 Interop

| Class | API | Purpose |
|---|---|---|
| `MessageWindow` | `CreateWindowEx` + custom `WndProc` | Hidden window for receiving messages. Top-level (not message-only) so it can receive `TaskbarCreated` |
| `HotKeyManager` | `RegisterHotKey` (`MOD_NOREPEAT`) | Popup, stock, paste, and item hotkeys (IDs 100 and up) |
| `ClipboardService` | `AddClipboardFormatListener`, `OpenClipboard`, etc. | Change monitoring, reading/writing `CF_UNICODETEXT` and images (with retries), saving/restoring all formats (`ClipboardSnapshot`) |
| `InputSender` | `SendInput` | Key input with modifiers, key macros, sending `WM_KEYDOWN` |
| `FocusInfo` | `GetGUIThreadInfo`, `AttachThreadInput`, `SetForegroundWindow` | Getting and restoring the target window, focus, and caret position |
| `TrayIcon` / `NativeMenu` | `Shell_NotifyIcon`, `TrackPopupMenuEx` | Tray icon, balloon notifications, tray menu |
| `ScreenHelper` | `MonitorFromPoint`, `GetMonitorInfo` | Multi-monitor-aware position correction |
| `Win32Dialogs` | `MessageBox`, `GetOpenFileName` | Confirmations and file selection |
| `InputBox` | `DialogBoxIndirectParam` (in-memory template) | Synchronous modal input dialog for the input plug-in |
| `UiaSelection` | UI Automation `TextPattern` | Getting the selected text for `$SEL` without sending keys |
| `ImageCodec` | `Windows.Graphics.Imaging` (WIC) | Converting clipboard images (CF_DIB ⇔ PNG) |

### Not recording Charu4's own clipboard operations

`WM_CLIPBOARDUPDATE` is **posted**, so unlike Charu3 (synchronous `WM_DRAWCLIPBOARD` from the clipboard viewer chain),
checking the processing phase alone cannot exclude Charu4's own changes. Instead:

1. At the end of pasting or getting the selected text, `GetClipboardSequenceNumber()` is recorded (`MarkOwnClipboardChanges`)
2. `OnClipboardUpdate` ignores the update if the current sequence number is less than or equal to the recorded value

This way, changes made by Charu4 itself, or by the `Ctrl+C` it sends, are not recorded.

## Popup (WPF)

- `PopupWindow` is created once at startup and reused with `Show/Hide`. `WindowStyle=None` + `WindowChrome` give it a border only and no title bar (resizable by the border); `Topmost`, and `WS_EX_TOOLWINDOW` keeps it out of the taskbar and Alt+Tab
- Position and size are set in physical pixels with `SetWindowPos`. WPF rescales the size when the window moves to a monitor with a different DPI, so it is moved first and sized after
- The `NodeViewModel` tree is rebuilt from `DataTree` each time it is shown (`TreeView.ItemsSource`). The expand state is synced both ways between `NodeViewModel.IsExpanded` ⇔ `DataItem.IsOpen` (the `FolderOpen` bit) and saved.
  WPF's `TreeView` cannot set `SelectedItem`, so selection goes through `NodeViewModel.IsSelected` (⇔ `TreeViewItem.IsSelected`)
- Keys are intercepted in `PreviewKeyDown` (Enter/Space/Tab/F1/F2, etc.); typed characters start the filter via `PreviewTextInput` (which gives characters accounting for the IME and keyboard layout)
- WPF's `TreeView` has no reordering, so drag and drop is implemented by hand. The top/bottom quarter of an item drops before/after it, the middle of a folder drops at the top of the folder, and the move is applied with `DataTree.MoveTo`. `NodeViewModel.DropHint` draws the drop line/frame
- Closes when it loses focus (`Deactivated`). Suppressed by `_modal` / `_menuOpen` while a dialog or menu is shown
- On close, after `Hide()`, `AppController.OnPopupClosed` is called via `Dispatcher.BeginInvoke`, so focus returns to the target after the window is gone
- Dialogs use the Fluent theme (`Application.ThemeMode="System"`). Controls that WinUI has but WPF lacks are replaced by a placeholder (`Placeholder`, drawn with an Adorner), a number box (TextBox with range clamping) and a color picker (Win32 `ChooseColor`)
