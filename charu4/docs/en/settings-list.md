# Settings List (Charu3 Mapping)

How the settings and defaults of Charu3 (`Charu3.ini`) map to Charu4 (`Charu4.toml`).
Convert `Charu3.ini` to `Charu4.toml` with the [migration tool](migration.md#settings).

- **charu3**: `[Section] Key = default`
- **charu4**: `[table] key = default`. **Removed** means Charu4 has no such setting (the migration tool warns when the value differs from Charu4's behavior)
- **Reason**: why the name or default changed, or why it was removed. `I` and `R` numbers refer to items in the development plan (`PLAN.md`). "—" means only the name changed
- **Version**: the settings file version (`format_version`) in which the item took this form. When a key or a default changes, add or update the row with the new version

## General

|No|Setting|charu3|charu4|Reason|Version|
|---|---|---|---|---|---|
|1|Keep text chosen from the list on the clipboard|`[EtcSetting] ToClipBord = 1`|`[general] to_clipboard = true`|Same default as Charu3. When off, the clipboard is restored after pasting in all formats (images, files, formatted text, etc.) (I1)|1|
|2|Record copied images in history|none|`[general] record_image = true`|New. Images are recorded in history too (I7)|1|
|3|Get selected text with UI Automation|none|`[general] selection_by_uia = true`|New. Getting `$SEL` by sending the copy key and waiting was unreliable (I6)|1|
|4|When the tray icon is clicked|`[EtcSetting] IconClickAct = 0`|`[general] tray_click = 0`|—|1|
|5|Stock mode target check interval (ms)|`[EtcSetting] ActiveTime = 400`|`[general] stock_watch_ms = 400`|—|1|
|6|Do not save data|`[EtcSetting] DontSave = 0`|`[general] dont_save = false`|—|1|
|7|Debug log|`[Environment] Debug = 0`|`[general] debug = false`|—|1|
|8|Log file name|`[Environment] LogfileName = "charu3.log"`|`[general] log_file = "charu4.log"`|Matches the app name. The migration tool changes `charu3.log` to `charu4.log` if unchanged|1|
|9|Multi-user|`[EtcSetting] MulchUser = 1`|Removed|Only read and written; had no function (R1)|1|
|10|Fixed tray tooltip|`[EtcSetting] FixToolTip = 0`|Removed|Only read and written; had no function (R1)|1|
|11|Minimize|`[EtcSetting] Minimization = 1`|Removed|Only read and written; had no function (R1)|1|
|12|Work around the Word paste bug|`[EtcSetting] WordBug = 0`|Removed|Replaced by waiting for the clipboard owner to respond before opening the clipboard (R9)|1|
|13|Self-diagnosis timer|`[EtcSetting] SelfDiagnosisTime = 10000`|Removed|`AddClipboardFormatListener` does not drop the monitor (R10)|1|
|14|Copy / paste retry counts|`[EtcSetting] CopyWaitCnt = 5` `PasteWaitCnt = 10`|Removed|UI Automation and the wait times are enough. Selected text is checked up to 6 times at the copy wait interval (R11)|1|

## Data

|No|Setting|charu3|charu4|Reason|Version|
|---|---|---|---|---|---|
|15|Data file|`[Environment] DataFile = <exe folder>\<user name>\Charu3.c3d`|`[data] data_file = "Charu4.duckdb"` (settings file folder)|Data moved to DuckDB (I14). Paths relative to the settings file folder are allowed (I15)|1|
|16|Data format|`[Environment] DataFormat = "Charu3Data1.0"`|Removed|Charu4 handles only `.duckdb`; other formats are converted with the migration tool (R21)|1|
|17|Data compatibility plug-in folder|`[Environment] RwPluginFolder = <exe folder>\RW_Plugin`|Removed|Same as above (R21)|1|
|18|Macro|`[Environment] MacroPlugin = "Charu3Data1.0"`|`[data] macro = "Charu3Data1.0"`|—|1|
|19|Selected item (changes at runtime)|`[Environment] SelectID = -1`|`[data] select_id = -1`|—|1|
|20|ID numbering base (changes at runtime)|`[Environment] TreeID = <time of first launch>`|`[data] tree_id = 0`|Not recorded|1|
|21|Record number|`[Environment] RecNumber = 0`|Removed|Not recorded|1|
|22|Support BBS URL|`[Environment] SupportBBS = "http://8537.teacup.com/keiziweb/bbs"`|Removed|Not recorded|1|

## Popup

|No|Setting|charu3|charu4|Reason|Version|
|---|---|---|---|---|---|
|23|Popup hotkey|`[PouupSetting] PopupKey = 88` `PopupKeyM = 1`|`[popup] hotkey = "Alt+X"`|Written as a "modifier+key" string (R23)|1|
|24|Stock mode toggle hotkey|`[PouupSetting] FifoKey = 29` `FifoKeyM = 2` (Ctrl+Muhenkan)|`[popup] stock_key = ""` (none)|None by default (toggle from the tray menu). Muhenkan exists only on Japanese keyboards, and a rarely used feature should not take a hotkey (I10). Written as a "modifier+key" string (R23). The migration tool copies the Charu3 value as is|1|
|25|Popup position|`[PouupSetting] PopupPos = 0`|`[popup] position = 0`|—|1|
|26|Keep the selected item|`[PouupSetting] HoldSelect = 1`|`[popup] hold_select = true`|—|1|
|27|Popup size (changes at runtime)|`[Windows] PopupSizeX = 250` `PopupSizeY = 350`|`[popup] width = 250` `height = 350`|—|1|
|28|Tooltip delay (ms)|`[Environment] ToolTipDelay = 300`|`[popup] tooltip_delay = 300`|—|1|
|29|Tooltip display time (ms)|`[Environment] ToolTipTime = 30000`|Removed|Not recorded|1|
|30|Keep folders open/closed|`[PouupSetting] HoldFolder = 1`|Removed (always kept)|Fine-grained popup settings were trimmed (R18)|1|
|31|Close other folders when one opens|`[PouupSetting] SingleExpand = 0`|Removed|Same as above (R18)|1|
|32|Caret position offset|`[PouupSetting] CaretHoseiX = -20` `CaretHoseiY = 0`|Removed (fixed at X -20 / Y 0)|Same as above (R18)|1|
|33|Keep the popup on screen|`[PouupSetting] ReviseOutOfDesktop = 1`|Removed (always)|Same as above (R18)|1|
|34|Turn off IME while the popup is shown|`[PouupSetting] AutoImeOff = 0`|Removed|Same as above (R18)|1|
|35|Popup by double-pressing a modifier key|`[PouupSetting] PopupKeyDC = 0` `DCPopupKeyTime = 250`|Removed|Needs a keyboard hook watching all key input: complex and heavy for security (R12)|1|
|36|Stock mode toggle by double-pressing a modifier key|`[PouupSetting] FifoKeyDC = 0` `DCFifoKeyTime = 250`|Removed|Same as above (R12)|1|
|37|Popup at a screen corner|`[PouupSetting] CornerPopup = 0` `CornerPopupTime = 400` `CornerPopupPix = 2`|Removed|Watched the mouse position with a timer (R13)|1|
|38|Quick access|`[PouupSetting] QuickEnter = 0` `QuickTime = 400` `QuickChar = 0`|Removed|Overlaps with type-to-filter (I8) (R2)|1|
|39|Search dialog|`[Serch] SerchKind = 0` `SerchLogic = 0` `SerchKey = ""`|Removed|Overlaps with type-to-filter (I8) (R3)|1|

## Stock Mode

|No|Setting|charu3|charu4|Reason|Version|
|---|---|---|---|---|---|
|40|Skip text copied twice in a row|`[FifoSetting] Duplication = 1`|`[stock] skip_duplicate = true`|—|1|
|41|Paste order|`[FifoSetting] FifoSW = 1`|Removed (always FIFO)|Stock mode now has a single behavior (R15)|1|
|42|Do not empty the clipboard at the end|`[FifoSetting] NoClear = 1`|Removed (never emptied)|Same as above (R15)|1|
|43|End stock mode when empty|`[FifoSetting] AllClearOff = 1`|Removed (always ends)|Same as above (R15)|1|
|44|Delete one-time items when stock mode ends|`[FifoSetting] OffClear = 0`|Removed (not deleted)|Same as above (R15)|1|
|45|Sound effects|`[FifoSetting] CopySound = 1` `PasteSound = 0` `WaveName = "pu.wav"`|Removed|Probably rarely used (R14)|1|

## Visual

|No|Setting|charu3|charu4|Reason|Version|
|---|---|---|---|---|---|
|46|Font|`[VisualSetting] FontName = "ＭＳ Ｐゴシック"`|`[visual] font = "Yu Gothic UI"`|Not recorded. The migration tool changes `ＭＳ Ｐゴシック` to `Yu Gothic UI` if unchanged|1|
|47|Font size (1/10 pt)|`[VisualSetting] FontSize = 100`|`[visual] font_size = 100`|—|1|
|48|Border color|`[VisualSetting] BorderColor = 0xff9900`|`[visual] border_color = "#FF9900"`|Written as `#RRGGBB` (R23)|1|
|49|Background color|`[VisualSetting] BackColor = 0xffffe0`|`[visual] back_color = "#FFFFE0"`|Same as above (R23)|1|
|50|Text color|`[VisualSetting] TextColor = 0x663300`|`[visual] text_color = "#663300"`|Same as above (R23)|1|
|51|Tooltip contents|`[VisualSetting] ToolTip = 0`|Removed (title, text, extended macros, date)|Reduced to one kind (R17)|1|
|52|Translucency|`[VisualSetting] TransparentSW = 0` `Semitransparent = 50`|Removed|Only read and written; had no function (R1)|1|
|53|Icon skin|`[VisualSetting] ResourceName = "標準リソース"`|Removed|Only read and written; had no function (R1)|1|
|54|Rebuild the tree automatically|`[VisualSetting] ResetTree = 1`|Removed|Only read and written; had no function (R1)|1|
|55|Scroll bars|`[VisualSetting] Scrollbar = 3`|Removed|Only read and written; had no function (R1)|1|

## Key Settings

|No|Setting|charu3|charu4|Reason|Version|
|---|---|---|---|---|---|
|56|Send method|`[KeySetting] isMessage = 0`|`[keys] method = "Key"`|Written as `Key` / `Message`. "Charu2Pro compatible" (1) was removed; the migration tool uses key sending (R8)|1|
|57|Copy key|`[KeySetting] ModCopy = 2` `VkCopy = 67`|`[keys] copy = "Ctrl+C"`|Written as a "modifier+key" string (R23)|1|
|58|Paste key|`[KeySetting] ModPaste = 2` `VKPaste = 86`|`[keys] paste = "Ctrl+V"`|Same as above (R23)|1|
|59|Copy wait / paste wait (ms)|`[KeySetting] CopyWait = 50` `PasteWait = 50`|`[keys] copy_wait = 50` `paste_wait = 50`|—|1|
|60|Copy message / paste message|`[KeySetting] CopyMessage = "301,0,0"` `PasteMessage = "302,0,0"`|`[keys] copy_message = "301,0,0"` `paste_message = "302,0,0"`|—|1|
|61|Maximum size recorded in history (KB)|`[KeySetting] HistoryLimit = -1`|`[keys] history_limit = -1`|—|1|
|62|Per-application key settings|`[KeySetting] KeySetCount = 0`, `KeySetTitle_n` `KeySetMatch_n` `KeySetCode_n`, etc. (waits default to 100)|`[[app]]` array (`title` `match` `copy` `paste` `copy_wait` `paste_wait`, etc.; waits default to 100)|Numbered keys replaced by an array (I19)|1|

## Templates

|No|Setting|charu3|charu4|Reason|Version|
|---|---|---|---|---|---|
|63|Macro templates|`[MacroTemplate] Macro_01` … (`name@kind@text`)|`[[template.macro]]` array (`name` `target` `text`)|Numbered keys replaced by an array; multi-line C# macros can be written (I19). Defaults: "和暦" uses `$WG$WY` (I4, R5), DLL plug-in templates removed (R6), C# macros added|1|
|64|Extended macro templates|`[MacroTemplate] DataMacro_01` …|`[[template.data_macro]]` array|Same as above (I19). Defaults: `Number=` `ClassHistory=` `TitleLen=` (R16) and `DuplicationCheck=` (R4) removed, `DuplicationMove=no` (I9) added|1|

## Settings File

|No|Setting|charu3|charu4|Reason|Version|
|---|---|---|---|---|---|
|65|Settings file format version|none|`format_version = 1`|New. Older files are converted to the current version at startup|1|
