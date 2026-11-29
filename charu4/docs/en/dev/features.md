# Features and implementation

A mapping of each feature described in the manual to the classes and methods that implement it, plus the flow of the main processes.
Paths are relative to `charu4/src/`.

## Mapping table

| Feature (manual) | Implementation | How it works |
|---|---|---|
| Resident process, tray icon | `Charu4.App/AppController.cs` `Start`, `Interop/TrayIcon.cs` | Stays resident with no window via `DispatcherShutdownMode.OnExplicitShutdown`. `Shell_NotifyIcon` |
| Single instance | `Charu4.App/Program.cs` | Named `Mutex` that includes the user name |
| Popup key (`Alt+X`) | `AppController.RegisterHotKeys` → `OnHotKey(Popup)` | `RegisterHotKey`. Pressed while shown → `CancelPopup` |
| Double-press modifier | `Interop/KeyboardHook.cs`, `AppController.OnModifierTapped` | A low-level hook detects "pressed and released only a modifier"; if the interval is within the setting, the second press counts as the hotkey. Self-injected input (`LLKHF_INJECTED`) is ignored |
| Position (caret/mouse/corners/center) | `AppController.GetPopupPos`, `Interop/FocusInfo.Capture` | Converts `rcCaret` from `GetGUIThreadInfo` to screen coordinates; falls back to the mouse position. Work area from `GetMonitorInfo` |
| Off-screen correction, DPI scaling of size | `Interop/ScreenHelper.Revise`, `PopupWindow.ScaleAt` | `GetDpiForMonitor` converts 96-dpi-based sizes to physical pixels |
| Popup at screen corners | `AppController.CornerPopup` (timer 607) | Checks the cursor position at a fixed interval and shows the popup if it is in a corner twice in a row |
| Tree display, remembering expand state | `Views/PopupWindow.xaml(.cs)`, `Views/NodeViewModel.cs` | `TreeView` + ViewModel. `IsExpanded` is synced to `DataItem.IsOpen` |
| Remember selection | `PopupWindow.ShowPopup/Close`, `Charu4Settings.SelectId` | Saves the selected ID to the ini on close and selects that item next time |
| Paste with Enter/double-click | `PopupWindow.Enter` → `AppController.OnPopupClosed` → `PlayData` | See "Paste flow" below |
| Copy only with `Shift+Enter` | `AppController.OnPopupClosed` (`isPaste`) → `PlayData` | If `Shift` is held, only puts the macro-expanded result on the clipboard |
| Space/Shift+↑↓/Shift+← navigation | `PopupWindow.Tree_PreviewKeyDown` | Moves through the display-order list (`Visible`) according to the expand state |
| Quick access | `PopupWindow.Tree_CharacterReceived`, `DataTree.SearchTitlePrefix` | Concatenates characters typed within `QuickTime` and does a prefix search. With `QuickEnter`, a timer confirms |
| Multiple paste (checks) | `PopupWindow.ToggleCheck`, `AppController.OnPopupClosed` | Shows `CheckBox`es in check mode. On confirm, runs `PlayData` on checked data items in display order |
| Drag and drop | `PopupWindow.Tree_DragItemsCompleted`, `DataTree.Insert` | Applies the TreeView's built-in reorder result to the model |
| Right-click/Alt menu | `PopupWindow.ShowMenu` | Builds a `MenuFlyout` dynamically. Alt only when KeyDown→KeyUp happened in this window |
| Rename (F2) | `PopupWindow.Rename` | `Flyout` + `TextBox` |
| Find (F3 / Shift+F3) | `Views/SearchWindow`, `DataTree.Search` | Space-separated AND/OR. Wraps around in depth-first order regardless of expand state (`TrueNext`) |
| Add/edit data | `Views/DataEditWindow`, `DataTree.Add/Edit` | Templates come from `Charu4Settings.MacroTemplates/DataMacroTemplates` |
| Auto-detect icons | `DataTree.DecideIcon/DecideAllIcons` | Decided by the kind of macro in the text (compatible with Charu3 `decideIcon`, plus C#) |
| One-time items | `DataKind.OneTime`, `AppController.PlayData` | `Tree.Delete` after pasting. Excluded by `ToRecords` when saving |
| History folders | `AppController.OnClipboardUpdate` → `DataTree.AddToHistoryFolders` | See "Clipboard recording flow" below |
| Tiered history (`ClassHistory=`) | `DataTree.ClassHistory` | When direct data children reach n, moves the last item to the top of the "tiered history" subfolder |
| History count (`Count=`) | `DataTree.DeleteExcessChildren` | Counts descendants from the top and deletes items after the remaining count drops to 1 or less (same algorithm as Charu3) |
| Max history size | `AppController.OnClipboardUpdate` | Not recorded if it exceeds `KeySettings.HistoryLimit` (per-app setting takes precedence) × 1024 characters |
| Stock mode | `AppController.ToggleStockMode/FifoPaste`, `DataTree.AddStock/GetOneTimeItem` | See "Stock mode flow" below |
| Macro expansion | `Charu4.Core/Macro/MacroEngine.cs` | [Architecture](architecture.md#macro-engine) |
| Key macros | `MacroEngine.SplitKeyMacros`, `KeyMacro.Parse`, `InputSender.ExecKeyMacro` | Splits into text and key operations, then alternates pasting and `SendInput` |
| `$SEL` | `AppController.GetSelection`, `Interop/UiaSelection` | Reads it with the UI Automation TextPattern (MTA thread, 1 s timeout). If that fails, empties the clipboard, sends the copy key, waits for the sequence number to change, then reads it. Runs **only for items containing `$SEL`** |
| `$SHELL` / `$RELATE` | `AppController.RunCommand/ShellOpen` (`IMacroHost`) | `Process.Start` (`WaitForInputIdle`) / `UseShellExecute` |
| C# macros | `Charu4.Scripting/CSharpMacroRunner.cs`, `ScriptGlobals.cs` | Roslyn Scripting. Cached by hash, 5-second timeout (`// charu4: timeout=seconds`, up to 10 minutes), Esc reaches the script as the `Cancel` token |
| Asynchronous macro execution | `AppController.RunMacroAsync/FinishMacro/SetBusy/CancelMacro`, `PlayDataAsync` | Items with C#, `$SHELL` or plug-ins are expanded with `Task.Run` and completed back on the UI via `DispatcherQueue`. Busy tray icon after 0.5 s, Esc (temporary hotkey) cancels. Paste is cancelled if focus moved to another app |
| `$PLUG-IN<>` (plug-ins) | `MacroEngine.ExpandPlugins`, `Scripting/CSharpPluginResolver`, `Core/Plugins/Macro/*Plugin.cs` | [Architecture](architecture.md#plug-ins-plug-in) |
| Input plug-in | `InputPlugin` → `IPluginHost.InputBox` → `Interop/InputBox` | Win32 dialog. Focus is restored before pasting (`PlayData`) |
| C# plug-ins (`.csx`) | `CSharpPluginResolver.FindScript`, `CSharpMacroRunner.RunFile` | The argument is `ScriptGlobals.Arg` |
| Validate C# button | `DataEditWindow.ValidateButton_Click` → `CSharpMacroRunner.Validate` | Compiles only and shows diagnostics |
| Extended macro inheritance | `DataTree.FindOptionOwner/GetInheritedOption`, `DataOptions` | Uses the value from the first item with the key: self → parent → … |
| `Move=yes` | `AppController.PlayData` → `DataTree.MoveToFolderTop` | |
| `BeforKey=` / `AfterKey=` | `AppController.ExecData` | `InputSender.ExecKeyMacro` before/after pasting |
| Item hotkeys `HotKey=` | `AppController.SetAppendHotKeys/PlayHotItem` | `RegisterHotKey` with ID 100 + n. For a folder, shows the popup with that folder open |
| Direct copy `DirectCopyKey=` | `AppController.PlayHotItem` | Gets the selected text and replaces the item's text / adds it to the folder |
| `Macro=no` | `AppController.PlayData` → `MacroEngine.Expand(macroName)` | |
| Per-application key settings | `KeySettings.Resolve/ResolveAll`, `AppController.UpdateKeySet` | Matched by the foreground window title. In stock mode, followed by timer 606 |
| Send method (key/Charu2Pro/message) | `AppController.PasteText/GetSelection`, `InputSender` | `SendInput` (with/without extended-key flag) / `PostMessage(WM_PASTE etc.)` |
| Restore the clipboard | `ClipboardService.Snapshot/Restore`, `Interop/ClipboardSnapshot`, `AppController.PlayData` (`ToClipboard=false`) | Saves and restores all formats (HGLOBAL and EMF). GDI handle formats and synthesized CF_TEXT are skipped. Text only beyond 64 MB in total |
| Image history | `AppController.RecordImageAsync/ExecImage`, `Interop/ImageCodec`, `ClipboardService.TryGetImage/SetImage`, `DataTree.AddImageToHistoryFolders` | Only when there is no text: reads PNG / CF_DIBV5 / CF_DIB and stores PNG. Pastes as CF_DIB + PNG |
| Clipboard monitor reset | Timer 605 → `ClipboardService.Reset` | Removes and re-adds the listener |
| IME off | `AppController.PopupTree/OnPopupClosed`, `Interop/Ime` | Turns off the popup's IME and restores it on close |
| Auto-save | `AppController.ScheduleSave` (timer 608), `SaveData` | Saves to DuckDB in one batch 3 seconds after a change |
| Switch data, backup, import/export | `AppController.SwitchDataFile/ExportAll/ExportItem/ImportFile`, `DataImporter`, `DataTree.Import` | `.c3d` is read with `C3dReader` |
| Migration from Charu3 | `AppController.LoadData/FindLegacyData`, `Storage/DataImporter.Migrate`, `Charu4.Migrate` | |
| Migration from other tools | `Charu4.Migrate/Formats/*Format.cs`, `FormatRegistry` | Not in the app. Opening an unsupported format in the app points to `DataImporter.MigrateToolName` |
| History exclusion (password managers) | `ClipboardService.TryGetText(out, out sensitive)` → `AppController.OnClipboardUpdate` | Not recorded if `ExcludeClipboardContentFromMonitorProcessing` etc. is present |
| Confirmation on import | `Macro/ActiveContentScanner`, `AppController.ConfirmActiveContent` | Counts `<charuCS>` `$SHELL` `$RELATE` `$PLUG-IN` and asks |
| Plug-in file restrictions | `PluginContext.FindFile/IsSafeRelativePath`, `CSharpPluginResolver.FindScript` | Rejects absolute, UNC and `..` paths. `.csx` is looked up by name only |
| DuckDB restrictions | `DuckDbDataStore.Open` | Extension auto-load and external access disabled |
| Popup filter | `PopupWindow.StartFilter/FilterBox_*`, `DataTree.Filter`, `Data/FuzzyMatch` | Normalizes with NFKC + lowercase + hiragana→katakana; substring > in-order match; title scores doubled |
| Extended macro validation | `Data/DataOptionValidator`, `DataEditWindow.UpdateMacroWarnings` | Checks against a table of known keys (value type, history-folder only) and suggests keys within edit distance 2 |
| Settings window | `Views/SettingsWindow.cs` | Edits `Charu4Settings.Clone()`, swaps it in on OK, re-registers hotkeys and timers |
| Start with Windows | `SettingsWindow.SetStartup` | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |
| Debug log | `Charu4.App/Log.cs` | Appends to the settings folder in UTF-8 |

## Paste flow

```mermaid
sequenceDiagram
    actor U as User
    participant T as Target app
    participant C as AppController
    participant P as PopupWindow
    participant M as MacroEngine
    U->>C: Alt+X (WM_HOTKEY)
    C->>C: FocusInfo.Capture (foreground window, focus, caret)
    C->>C: Phase=Popup, unregister item hotkeys
    C->>P: ShowPopup(position, size)
    U->>P: Select an item and press Enter
    P->>P: Hide
    P-->>C: OnPopupClosed(Ok, selected item) [via DispatcherQueue]
    C->>C: Phase=Lock, wait until modifiers are released
    C->>C: Save clipboard, resolve key settings by title
    C->>T: FocusInfo.Restore (bring to front, restore focus)
    opt Text contains $SEL
        C->>T: Send copy key → get selected text
    end
    C->>M: Expand(text, Sel, Clip, …)
    M-->>C: Expanded text
    loop Each part from SplitKeyMacros
        C->>C: Set text on the clipboard
        C->>T: Send paste key (SendInput) + wait
        C->>T: Send key macro
    end
    C->>C: Restore clipboard (per settings), Move / delete one-time item
    C->>C: Mark own clipboard changes, save to DuckDB
    C->>C: Re-register item hotkeys, Phase=Idle
```

## Clipboard recording flow

```mermaid
flowchart TD
    A[WM_CLIPBOARDUPDATE] --> B{Sequence number <= own change?<br/>or Phase != Idle}
    B -- yes --> X[Ignore]
    B -- no --> C[Get CF_UNICODETEXT]
    C --> D{Empty or over max size?}
    D -- yes --> X
    D -- no --> E{Stock mode?}
    E -- yes --> F{Duplicate check}
    F -- new --> G[Add one-time item at top of root<br/>sound effect]
    F -- duplicate --> H
    E -- no --> H[For every history folder<br/>AddToHistoryFolders]
    G --> H
    H --> I[Delete excess items / tiered history / numbering / title generation]
    I --> J[Schedule save in 3 seconds<br/>redraw if the popup is shown]
```

## Stock mode flow

```mermaid
sequenceDiagram
    actor U as User
    participant C as AppController
    participant T as Target
    U->>C: Ctrl+Muhenkan → ToggleStockMode
    C->>C: RegisterHotKey for the paste key (Ctrl+V), start monitor timer, change tray icon
    U->>T: Press Ctrl+C repeatedly
    T-->>C: WM_CLIPBOARDUPDATE → stored as one-time items
    U->>C: Ctrl+V (intercepted by Charu4)
    C->>C: Temporarily unregister the paste-key hotkey (prevents self-loop)
    C->>C: Take and delete the oldest (FIFO) / newest (LIFO) one-time item
    C->>C: Set it on the clipboard
    C->>T: Send the paste key
    C->>C: Re-register hotkey, end stock mode when no items remain
```
