using System.Diagnostics;
using Charu4.Core.Data;
using Charu4.Core.Macro;
using Charu4.Core.Plugins;
using Charu4.Core.Settings;
using Charu4.Core.Storage;
using Charu4.Core.Translation;
using Charu4.Interop;
using Charu4.Scripting;
using Charu4.Views;

namespace Charu4;

/// <summary>動作フェーズ (旧 PHASE_*)。</summary>
internal enum Phase
{
    Start,
    Idle,
    Popup,
    Option,
    Lock,
}

/// <summary>ポップアップを閉じたときの結果。</summary>
/// <param name="CopyOnly">Shift+Enter (Shift+ダブルクリック): 貼り付けずにクリップボードへコピーするだけ。</param>
/// <param name="Text">翻訳の一覧で決めた文字列。項目の代わりに、マクロを展開せずそのまま貼り付ける。</param>
internal sealed record PopupResult(bool Ok, DataItem? Selected, IReadOnlyList<DataItem> Checked, bool CopyOnly = false, string? Text = null);

/// <summary>
/// アプリ本体 (旧 CCharu3App)。常駐・ホットキー・履歴記録・ストックモード・貼り付けを担当する。
/// すべて UI スレッドで動作する。
/// </summary>
internal sealed class AppController : IMacroHost, IScriptActions, IPluginHost, IDisposable
{
    public const string AppName = "Charu4";
    public const string ManualUrl = "https://udagawa.github.io/charu3/";
    /// <summary>版 + ビルドしたコミット (例 <c>1.0.0+a558116</c>、未コミットの変更ありは <c>1.0.0+a558116-dirty</c>)。</summary>
    public static string Version
    {
        get
        {
            var asm = typeof(AppController).Assembly;
            var ver = asm.GetName().Version?.ToString(3) ?? "0.0.0";
            var commit = asm.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
                .OfType<System.Reflection.AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "Commit")?.Value;
            return string.IsNullOrEmpty(commit) ? ver : $"{ver}+{commit}";
        }
    }

    private const nuint TimerActive = 606, TimerSave = 608;

    public static AppController Current { get; private set; } = null!;

    public Charu4Settings Settings { get; private set; } = null!;
    public DataTree Tree { get; private set; } = new();
    public DuckDbDataStore Store { get; private set; } = null!;
    public MacroEngine Macro { get; }
    public CSharpMacroRunner CSharp { get; }
    public Phase Phase { get; private set; } = Phase.Start;
    public bool StockMode { get; private set; }
    public string ExeDir { get; } = AppContext.BaseDirectory;
    public string AppDataDir { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName);

    private readonly UiThread _dispatcher;
    private MessageWindow _msg = null!;
    private ClipboardService _clip = null!;
    private HotKeyManager _hotKeys = null!;
    private TrayIcon _tray = null!;
    private readonly FocusInfo _focus = new();
    private PopupWindow? _popup;

    private string _clipBackup = "";
    private CopyPasteKey _keySet = new();
    private nint _activeKeyWnd;
    private uint _ignoreClipSeqUpTo;
    private DataItem? _selectBackup;

    private sealed class HotItem
    {
        public required DataItem Item { get; init; }
        public required string OptionKey { get; init; }
        public required HotKeySpec Spec { get; init; }
    }

    private readonly List<HotItem> _hotItems = new();

    /// <summary>起動時にデータファイルを読めなかった。空のツリーで上書きしないよう保存しない (データファイルを切り替えれば解除)。</summary>
    private bool _loadFailed;

    public AppController()
    {
        Current = this;
        _dispatcher = new UiThread();
        Macro = new MacroEngine(this);
        CSharp = new CSharpMacroRunner(this);
        Macro.CSharpRunner = CSharp;
        Macro.Plugins = new CSharpPluginResolver(CSharp, () => new PluginContext(null, "", "", _focus.ActiveTitle, this, PluginSearchDirectories()));
    }

    /// <summary>プラグインの辞書ファイルや plugins\*.csx を探すフォルダ (設定フォルダ → exe フォルダ)。</summary>
    public IReadOnlyList<string> PluginSearchDirectories()
    {
        var list = new List<string>();
        if (Settings?.FilePath is { } settingsPath && Path.GetDirectoryName(settingsPath) is { Length: > 0 } d)
        {
            list.Add(d);
        }
        list.Add(AppDataDir);
        list.Add(ExeDir);
        return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    // =====================================================================
    // 起動・終了
    // =====================================================================

    public void Start()
    {
        Directory.CreateDirectory(AppDataDir);
        Settings = Charu4Settings.LoadOrCreate(ExeDir, AppDataDir);
        Log.Enabled = Settings.Debug;
        Log.FilePath = Path.Combine(Path.GetDirectoryName(Settings.FilePath) ?? AppDataDir, Settings.LogFileName);
        Log.Info($"Start {AppName} {Version} settings={Settings.FilePath}");
        if (Settings.UpgradedFrom is { } from)
        {
            Log.Info($"設定ファイルを {Charu4Settings.FormatVersionKey} = {from} から {Charu4Settings.FormatVersion} に書き直しました (元のファイルは {Path.GetFileName(Settings.FilePath)}.v{from}.bak)");
        }
        if (Settings.LoadError is not null)
        {
            Log.Info($"設定ファイルを保存しない ({(Settings.IsNewerFormat ? "新しい版" : "誤りがあり既定値で起動")}): {Settings.LoadError}");
        }

        KeyNames.CharResolver = c =>
        {
            short code = Native.VkKeyScanEx(c, Native.GetKeyboardLayout(0));
            return code == -1 ? 0 : code & 0xff;
        };

        _msg = new MessageWindow();
        _msg.HotKey += OnHotKey;
        _msg.ClipboardUpdate += OnClipboardUpdate;
        _msg.Timer += OnTimer;
        _msg.TrayEvent += OnTrayEvent;
        _msg.TaskbarCreated += () => _tray.Readd();
        _clip = new ClipboardService(_msg.Handle);
        _hotKeys = new HotKeyManager(_msg.Handle);
        _tray = new TrayIcon(_msg.Handle);
        _tray.Show(TrayIconName(false), TrayTip());
        if (Settings.LoadError is not null)
        {
            // 既定値で動き、設定ファイルは上書きしない
            _tray.Notify(AppName, Settings.IsNewerFormat ? Settings.LoadError
                : $"設定ファイルに誤りがあるため、既定の設定で起動しました (設定は保存しません)。\n{Settings.LoadError.Split('\n')[0]}", error: true);
        }

        LoadData();
        Settings.Save();

        _popup = new PopupWindow(this);
        _clipBackup = _clip.GetText();
        _keySet = Settings.Keys.Default;
        _clip.StartListening();
        StartTimers();
        RegisterHotKeys();
        SetAppendHotKeys();
        Phase = Phase.Idle;
    }

    /// <summary>データの読み込み。Charu3 のデータ・設定の移行は別の移行ツール (charu4-migrate.exe) で行う。</summary>
    private void LoadData()
    {
        Store = new DuckDbDataStore(Settings.DataFile);
        try
        {
            Tree = Store.Exists ? Store.Load(Settings.TreeId) : CreateInitialTree();
        }
        catch (Exception ex)
        {
            Log.Error("LoadData", ex);
            Win32Dialogs.Error($"データファイルを読み込めませんでした。\n{Store.FilePath}\n{ex.Message}\n\n" +
                "元のデータを空で上書きしないよう、このまま終了するまで保存しません。");
            Tree = new DataTree();
            _loadFailed = true;
        }
        Tree.MaxId = Math.Max(Tree.MaxId, Settings.TreeId);
        if (!Store.Exists)
        {
            SaveData();
        }
    }

    private static DataTree CreateInitialTree()
    {
        var t = new DataTree();
        var h = t.Add(new DataItem { Kind = DataKind.History, Title = "履歴", Macro = "Count=20\r\nLock=yes" });
        t.Add(new DataItem { Kind = DataKind.Lock, Title = "今日の日付", Data = "<charuMACRO>$Y/$M/$D</charuMACRO>", Icon = IconKind.Date }, h, asChild: true);
        return t;
    }

    public void SaveData()
    {
        if (Settings.Etc.DontSave || _loadFailed)
        {
            return;
        }
        try
        {
            Store.Save(Tree);
            Settings.TreeId = Tree.MaxId;
        }
        catch (Exception ex)
        {
            Log.Error("SaveData", ex);
            _tray.Notify(AppName, $"データの保存に失敗しました: {ex.Message}", error: true);
        }
    }

    /// <summary>少し後に保存 (履歴記録などで連続して変更される場合にまとめる)。</summary>
    public void ScheduleSave()
    {
        _msg.SetTimer(TimerSave, 3000);
    }

    public void Exit()
    {
        try
        {
            _msg.KillTimer(TimerSave);
            SaveData();
            Settings.SaveEnv();
        }
        finally
        {
            Dispose();
            UiThread.ExitApp();
        }
    }

    public void Dispose()
    {
        CancelTranslation();
        _hotKeys?.Dispose();
        _clip?.Dispose();
        _tray?.Dispose();
        _popup?.DestroyPopup();
        _msg?.Dispose();
    }

    private void StartTimers()
    {
        if (StockMode && Settings.Etc.ActiveTime > 0)
        {
            _msg.SetTimer(TimerActive, Settings.Etc.ActiveTime);
        }
    }

    private static string TrayIconName(bool stock)
    {
        return stock ? AppIcons.TrayStock : AppIcons.TrayNormal;
    }

    private string TrayTip()
    {
        return StockMode ? $"{AppName} - ストックモード" : AppName;
    }

    // =====================================================================
    // ホットキー
    // =====================================================================

    /// <summary>ポップアップキー・ストックモードキーを登録 (旧 registerHotkey)。</summary>
    public void RegisterHotKeys()
    {
        var p = Settings.Popup;
        _hotKeyFailures.Clear();
        RegisterOrNotify(HotKeyManager.Popup, "ポップアップキー", p.PopupKeyMod, p.PopupKey);
        RegisterOrNotify(HotKeyManager.Fifo, "ストックモードキー", p.FifoKeyMod, p.FifoKey);
    }

    /// <summary>通知済みの登録失敗 (同じ失敗を何度も通知しない。設定の OK で消す)。</summary>
    private readonly HashSet<string> _hotKeyFailures = new();

    /// <summary>ホットキーを登録し、失敗したらトレイで通知する。キーが空 (未設定) なら何もしない。</summary>
    private void RegisterOrNotify(int id, string name, HotKeyModifiers mod, uint vk, bool noRepeat = true)
    {
        if (vk == 0)
        {
            _hotKeys.Unregister(id);
            return;
        }
        if (_hotKeys.Register(id, mod, vk, noRepeat))
        {
            return;
        }
        var msg = $"{name} ({new HotKeySpec(mod, (int)vk)}) を登録できませんでした。他のアプリが使っている可能性があります。";
        if (_hotKeyFailures.Add(msg))
        {
            _tray.Notify(AppName, msg, true);
        }
    }

    public void StopHotKeys()
    {
        _hotKeys.Unregister(HotKeyManager.Popup);
        _hotKeys.Unregister(HotKeyManager.Fifo);
    }

    /// <summary>ストックモードの貼り付けキーと、項目ごとのホットキーを登録 (旧 setAppendHotKey)。</summary>
    public void SetAppendHotKeys()
    {
        StopAppendHotKeys();
        if (StockMode)
        {
            RegisterOrNotify(HotKeyManager.Paste, "ストックモードの貼り付けキー", _keySet.PasteMod, _keySet.PasteVk, noRepeat: false);
        }
        foreach (var (item, key, text) in Tree.HotKeyItems())
        {
            var spec = HotKeySpec.Parse(text);
            _hotItems.Add(new HotItem { Item = item, OptionKey = key, Spec = spec });
            RegisterOrNotify(HotKeyManager.ItemBase + _hotItems.Count - 1, $"「{item.Title}」のホットキー", spec.Modifiers, (uint)spec.Vk);
        }
    }

    public void StopAppendHotKeys()
    {
        _hotKeys.Unregister(HotKeyManager.Paste);
        _hotKeys.UnregisterItems();
        _hotItems.Clear();
    }

    private void OnHotKey(int id)
    {
        try
        {
            // Alt+X などの Alt を離したとき、前面のアプリがメニューを開かないようにする
            InputSender.MaskMenuKey();
            switch (id)
            {
                case HotKeyManager.Popup:
                    if (Phase == Phase.Idle)
                    {
                        var pos = GetPopupPos(Settings.Popup.Position);
                        PopupTree(pos, Settings.Popup.HoldSelect);
                    }
                    else if (Phase == Phase.Popup)
                    {
                        _popup?.CancelPopup();
                    }
                    break;
                case HotKeyManager.Fifo:
                    ToggleStockMode();
                    break;
                case HotKeyManager.CancelMacro:
                    // input プラグインの入力ダイアログが出ていれば、Esc はダイアログのキャンセル (空文字) にする
                    if (!Interop.InputBox.CancelOpen())
                    {
                        CancelMacro();
                    }
                    break;
                case HotKeyManager.Paste:
                    FifoPaste();
                    break;
                default:
                    if (Phase == Phase.Idle && id >= HotKeyManager.ItemBase)
                    {
                        PlayHotItem(id - HotKeyManager.ItemBase);
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Error($"OnHotKey {id}", ex);
            Phase = Phase.Idle;
        }
    }

    // =====================================================================
    // タイマー・トレイ
    // =====================================================================

    private void OnTimer(nuint id)
    {
        if (id == TimerSave)
        {
            _msg.KillTimer(TimerSave);
            if (Phase == Phase.Idle)
            {
                SaveData();
            }
            else
            {
                ScheduleSave();
            }
            return;
        }
        if (Phase != Phase.Idle)
        {
            return;
        }
        if (id == TimerActive && StockMode)
        {
            if (UpdateKeySet(Native.GetForegroundWindow()))
            {
                RegisterOrNotify(HotKeyManager.Paste, "ストックモードの貼り付けキー", _keySet.PasteMod, _keySet.PasteVk, noRepeat: false);
            }
        }
    }

    private const int MenuHelp = 1, MenuAbout = 2, MenuOption = 3, MenuAddData = 10, MenuClearOneTime = 11, MenuLockAll = 12,
        MenuDecideIcon = 13, MenuStock = 20, MenuExport = 30, MenuSwitchData = 31,
        MenuMacroCharu = 40, MenuMacroNone = 41, MenuOpenFolder = 50, MenuExit = 99;

    private void OnTrayEvent(uint mouseMsg)
    {
        if (mouseMsg == 0x0200 /* WM_MOUSEMOVE */)
        {
            // トレイをクリックするとフォーカスが移るので、カーソルが乗った時点の貼り付け先を覚えておく
            var fg = Native.GetForegroundWindow();
            if (Phase == Phase.Idle && fg != _msg.Handle && (_popup is null || fg != _popup.Hwnd))
            {
                _focus.Capture();
            }
            return;
        }
        if (_macroCts is not null && (mouseMsg == Native.WM_LBUTTONUP || mouseMsg == Native.WM_RBUTTONUP))
        {
            using var m = new NativeMenu();
            m.Item(1, "実行中のマクロを中止(&C)");
            Native.SetForegroundWindow(_msg.Handle);
            if (m.Track(_msg.Handle) == 1)
            {
                CancelMacro();
            }
            return;
        }
        if (Phase != Phase.Idle)
        {
            return;
        }
        if (mouseMsg == Native.WM_LBUTTONUP)
        {
            if (Settings.Etc.IconClickAction == 0)
            {
                PopupAtMouse();
            }
            else
            {
                ToggleStockMode();
            }
        }
        else if (mouseMsg == Native.WM_RBUTTONUP)
        {
            ShowTrayMenu();
        }
    }

    private void ShowTrayMenu()
    {
        int cmd;
        using (var m = new NativeMenu())
        {
            bool builtin = !string.Equals(Settings.MacroPlugin, "no", StringComparison.OrdinalIgnoreCase);
            m.Item(MenuHelp, "ヘルプ(&H)")
             .Separator()
             .Item(MenuAbout, "バージョン情報(&V)")
             .Item(MenuOption, "設定(&O)...")
             .Separator()
             .Sub("データ処理(&D)", s => s
                .Item(MenuAddData, "データを追加(&A)...")
                .Item(MenuClearOneTime, "ワンタイム項目をクリア(&C)")
                .Item(MenuLockAll, "ワンタイム項目を全てロック(&K)")
                .Item(MenuDecideIcon, "アイコンを自動識別(&D)"))
             .Item(MenuStock, "ストックモード(&R)", true, StockMode)
             .Separator()
             .Item(MenuExport, "データを別名で保存(&S)...")
             .Item(MenuSwitchData, "データファイル切り替え(&F)...")
             .Item(MenuOpenFolder, "設定フォルダを開く(&P)")
             .Sub("マクロ(&M)", s => s
                .Item(MenuMacroCharu, "Charu 互換マクロ + C#", true, builtin)
                .Item(MenuMacroNone, "マクロを展開しない", true, !builtin))
             .Separator()
             .Item(MenuExit, "終了(&X)");
            cmd = m.Track(_msg.Handle);
        }
        RunMenuCommand(cmd);
    }

    private void RunMenuCommand(int cmd)
    {
        switch (cmd)
        {
            case MenuHelp:
                ShellOpen(ManualUrl);
                break;
            case MenuAbout:
                Dialogs.ShowAbout();
                break;
            case MenuOption:
                ShowSettings();
                break;
            case MenuAddData:
                Dialogs.ShowAddData(this, null, false);
                break;
            case MenuClearOneTime:
                Tree.ClearOneTime();
                SaveData();
                break;
            case MenuLockAll:
                Tree.ClearOneTime(lockInstead: true);
                SaveData();
                break;
            case MenuDecideIcon:
                Tree.DecideAllIcons();
                SaveData();
                break;
            case MenuStock:
                ToggleStockMode();
                break;
            case MenuExport:
                ExportAll();
                break;
            case MenuSwitchData:
                SwitchDataFile();
                break;
            case MenuOpenFolder:
                ShellOpen(Path.GetDirectoryName(Settings.FilePath) ?? AppDataDir);
                break;
            case MenuMacroCharu:
                Settings.MacroPlugin = Charu4Settings.BuiltinMacroName;
                Settings.SaveEnv();
                break;
            case MenuMacroNone:
                Settings.MacroPlugin = "no";
                Settings.SaveEnv();
                break;
            case MenuExit:
                Exit();
                break;
        }
    }

    // =====================================================================
    // データファイル
    // =====================================================================

    private const string DbFilter = "Charu4 データ (*.duckdb)|*.duckdb|すべてのファイル (*.*)|*.*";
    private const string ImportFilter = "Charu4 データ (*.duckdb)|*.duckdb|すべてのファイル (*.*)|*.*";

    private void ExportAll()
    {
        var path = Win32Dialogs.SaveFile(DbFilter, "duckdb", "Charu4_backup.duckdb", Path.GetDirectoryName(Store.FilePath));
        if (path is null)
        {
            return;
        }
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            new DuckDbDataStore(path).Save(Tree);
        }
        catch (Exception ex)
        {
            Win32Dialogs.Error($"保存に失敗しました。\n{ex.Message}");
        }
    }

    /// <summary>項目 (フォルダ) を別ファイルにエクスポート。</summary>
    public void ExportItem(DataItem item)
    {
        var path = Win32Dialogs.SaveFile(DbFilter, "duckdb", item.Title + ".duckdb", Path.GetDirectoryName(Store.FilePath));
        if (path is null)
        {
            return;
        }
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            new DuckDbDataStore(path).Export(item);
        }
        catch (Exception ex)
        {
            Win32Dialogs.Error($"エクスポートに失敗しました。\n{ex.Message}");
        }
    }

    /// <summary>.duckdb を取り込む (旧 OnImport)。</summary>
    public DataItem? ImportFile(DataItem? anchor, bool asRoot)
    {
        var path = Win32Dialogs.OpenFile(ImportFilter, Path.GetDirectoryName(Store.FilePath), "取り込むデータファイル");
        if (path is null)
        {
            return null;
        }
        try
        {
            var recs = DataImporter.ReadRecords(path);
            if (!ConfirmActiveContent(ActiveContentScanner.Scan(recs), path))
            {
                return null;
            }
            var top = Tree.Import(recs, anchor, asRoot);
            SaveData();
            SetAppendHotKeys();
            var s = DataImporter.Summarize(recs);
            _tray.Notify(AppName, $"取り込みました: フォルダ {s.Folders} 件 / データ {s.Items} 件");
            return top;
        }
        catch (Exception ex)
        {
            Win32Dialogs.Error($"取り込めませんでした。\n{ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 取り込むデータに、貼り付け時にプログラムを実行するマクロが含まれていれば確認する。
    /// 他人から受け取ったデータで意図しないコードが実行されるのを防ぐ。
    /// </summary>
    private static bool ConfirmActiveContent(ActiveContentScanner.Result scan, string path)
    {
        if (!scan.Any)
        {
            return true;
        }
        return Win32Dialogs.Confirm(
            $"{path}\n\nこのデータには、貼り付け時にプログラムを実行するマクロが含まれています。\n\n{scan.Describe()}\n\n" +
            "信頼できる提供元のデータだけを使ってください。続けますか?");
    }

    private void SwitchDataFile()
    {
        var path = Win32Dialogs.OpenFile(ImportFilter, Path.GetDirectoryName(Store.FilePath), "使用するデータファイル");
        if (path is null)
        {
            return;
        }
        try
        {
            SaveData();
            var store = new DuckDbDataStore(path);
            var tree = store.Load(Settings.TreeId);
            if (!ConfirmActiveContent(ActiveContentScanner.Scan(tree.ToRecords(forSave: false)), path))
            {
                return;
            }
            Store = store;
            Tree = tree;
            _loadFailed = false;
            Settings.DataFile = path;
            Settings.SaveEnv();
            SetAppendHotKeys();
            _popup?.ReloadTree();
        }
        catch (Exception ex)
        {
            Win32Dialogs.Error($"データファイルを切り替えられませんでした。\n{ex.Message}");
        }
    }

    // =====================================================================
    // 設定
    // =====================================================================

    public void ShowSettings(Action? closed = null)
    {
        if (Phase != Phase.Idle && Phase != Phase.Popup)
        {
            return;
        }
        var prev = Phase;
        Phase = Phase.Option;
        StopAppendHotKeys();
        StopHotKeys();
        Dialogs.ShowSettings(this, edited =>
        {
            if (edited is not null)
            {
                Settings = edited;
                if (!Settings.Save())
                {
                    _tray.Notify(AppName, $"設定ファイル {Path.GetFileName(Settings.FilePath)} に誤りがあるため、設定を保存しませんでした。", error: true);
                }
                Log.Enabled = Settings.Debug;
                _popup?.ApplyVisual();
            }
            RegisterHotKeys();
            SetAppendHotKeys();
            StartTimers();
            _activeKeyWnd = 0;
            Phase = prev;
            closed?.Invoke();
        });
    }

    // =====================================================================
    // クリップボード記録・ストックモード
    // =====================================================================

    private void MarkOwnClipboardChanges()
    {
        _ignoreClipSeqUpTo = Native.GetClipboardSequenceNumber();
    }

    /// <summary>クリップボード変更時 (旧 changeClipBord)。</summary>
    private void OnClipboardUpdate()
    {
        uint seq = Native.GetClipboardSequenceNumber();
        if (seq <= _ignoreClipSeqUpTo || Phase != Phase.Idle)
        {
            return;
        }
        if (!_clip.TryGetText(out var text, out bool sensitive))
        {
            return;
        }
        if (sensitive)
        {
            // パスワードマネージャー等が履歴除外を指定した内容は、履歴にもストックにも入れない
            _clipBackup = "";
            return;
        }

        int limit = Settings.Keys.HistoryLimit;
        var app = Settings.Keys.FindAppKey(Native.GetWindowTitle(Native.GetForegroundWindow()));
        if (app is not null)
        {
            limit = app.HistoryLimit;
        }
        if (text.Length == 0)
        {
            // テキストが無いときだけ画像を見る (テキストと画像の両方がある場合はテキストを優先)
            if (Settings.Etc.RecordImage && !StockMode)
            {
                RecordImageAsync(seq, limit);
            }
            return;
        }
        if (limit >= 0 && (long)limit * 1024 < text.Length)
        {
            _clipBackup = text;
            return;
        }

        Phase = Phase.Lock;
        try
        {
            if (StockMode && (!Settings.Stock.Duplication || text != _clipBackup))
            {
                Tree.AddStock(text);
            }
            Tree.AddToHistoryFolders(text);
            ScheduleSave();
            _popup?.RefreshIfVisible();
        }
        finally
        {
            Phase = Phase.Idle;
        }
        _clipBackup = text;
    }

    private const long MaxImageDibBytes = 64L * 1024 * 1024;
    private const long MaxImagePngBytes = 16L * 1024 * 1024;

    /// <summary>クリップボードの画像を PNG にして履歴に記録する (I7)。変換は非同期なので UI を止めない。</summary>
    private async void RecordImageAsync(uint seq, int limitKb)
    {
        try
        {
            if (!_clip.TryGetImage(MaxImageDibBytes, out var png, out var dib))
            {
                return;
            }
            int w, h;
            if (png is not null && await ImageCodec.PngSizeAsync(png) is { } size)
            {
                (w, h) = size;
            }
            else if (dib is not null && await ImageCodec.DibToPngAsync(dib) is { } conv)
            {
                (png, w, h) = conv;
            }
            else
            {
                return;
            }
            if (png.Length > MaxImagePngBytes || (limitKb >= 0 && (long)limitKb * 1024 < png.Length))
            {
                return;
            }
            // 変換中に別のコピーや貼り付けが起きていたら記録しない
            if (Phase != Phase.Idle || Native.GetClipboardSequenceNumber() != seq)
            {
                return;
            }
            Phase = Phase.Lock;
            try
            {
                Tree.AddImageToHistoryFolders(png, $"[画像] {w}×{h}");
                ScheduleSave();
                _popup?.RefreshIfVisible();
            }
            finally
            {
                Phase = Phase.Idle;
            }
            _clipBackup = "";
        }
        catch (Exception ex)
        {
            Log.Error("RecordImage", ex);
        }
    }

    public void ToggleStockMode()
    {
        if (StockMode)
        {
            StockMode = false;
            _msg.KillTimer(TimerActive);
            _hotKeys.Unregister(HotKeyManager.Paste);
        }
        else
        {
            StockMode = true;
            _clipBackup = "";
            UpdateKeySet(Native.GetForegroundWindow());
            RegisterOrNotify(HotKeyManager.Paste, "ストックモードの貼り付けキー", _keySet.PasteMod, _keySet.PasteVk, noRepeat: false);
            if (Settings.Etc.ActiveTime > 0)
            {
                _msg.SetTimer(TimerActive, Settings.Etc.ActiveTime);
            }
        }
        _tray.Update(TrayIconName(StockMode), TrayTip());
        Log.Info($"StockMode={StockMode}");
    }

    /// <summary>ストックモードの貼り付け (旧 fifoClipbord)。</summary>
    private void FifoPaste()
    {
        if (!StockMode || Phase != Phase.Idle)
        {
            return;
        }
        _hotKeys.Unregister(HotKeyManager.Paste);
        Phase = Phase.Lock;
        try
        {
            // 古いものから順に貼り付ける。ストックが空ならクリップボードはそのまま
            if (Tree.GetOneTimeItem() is { } item)
            {
                var data = item.Data;
                if (data.Length > 0)
                {
                    if (!_clip.SetText(data))
                    {
                        // 貼り付けキーを送ると前の内容が貼り付くので、送らずにストックも残す
                        NotifyPasteAborted();
                        return;
                    }
                    _clipBackup = data;
                    _clip.WaitOthersDone();
                }
                Tree.Delete(item);
            }
            // ユーザーが押している修飾キーはそのまま、貼り付けキーを送る
            InputSender.KeyUpDown(_keySet.PasteMod, (int)_keySet.PasteVk, InputSender.Phase.Both);
            Thread.Sleep(Math.Max(_keySet.PasteWait, 30));
            MarkOwnClipboardChanges();
        }
        finally
        {
            RegisterOrNotify(HotKeyManager.Paste, "ストックモードの貼り付けキー", _keySet.PasteMod, _keySet.PasteVk, noRepeat: false);
            // すべて貼り付けたらストックモードを終える
            if (Tree.GetOneTimeItem() is null)
            {
                ToggleStockMode();
            }
            Phase = Phase.Idle;
            ScheduleSave();
        }
    }

    // =====================================================================
    // ポップアップ
    // =====================================================================

    /// <summary>設定に応じたポップアップ位置 (物理ピクセル) (旧 getPopupPos)。</summary>
    private const int CaretOffsetX = -20;

    private Native.POINT GetPopupPos(PopupPosition type)
    {
        var caret = _focus.Capture();
        Native.GetCursorPos(out var cursor);
        var (w, h) = PopupSizePx(cursor);
        var wa = ScreenHelper.WorkAreaAt(cursor.X, cursor.Y);
        var p = type switch
        {
            PopupPosition.Mouse => cursor,
            PopupPosition.LeftTop => new Native.POINT { X = wa.Left, Y = wa.Top },
            PopupPosition.RightTop => new Native.POINT { X = wa.Right - w, Y = wa.Top },
            PopupPosition.Center => new Native.POINT { X = (wa.Left + wa.Right - w) / 2, Y = (wa.Top + wa.Bottom - h) / 2 },
            PopupPosition.LeftBottom => new Native.POINT { X = wa.Left, Y = wa.Bottom - h },
            PopupPosition.RightBottom => new Native.POINT { X = wa.Right - w, Y = wa.Bottom - h },
            _ => caret is { } c ? new Native.POINT { X = c.X + CaretOffsetX, Y = c.Y } : cursor,
        };
        (p.X, p.Y) = ScreenHelper.Revise(p.X, p.Y, w, h);
        return p;
    }

    /// <summary>ポップアップサイズ (設定値は 96dpi 基準) を物理ピクセルに換算。</summary>
    public (int W, int H) PopupSizePx(Native.POINT at)
    {
        double scale = PopupWindow.ScaleAt(at.X, at.Y);
        return ((int)(Settings.PopupWidth * scale), (int)(Settings.PopupHeight * scale));
    }

    /// <summary>トレイクリック時: マウス位置の左上にポップアップ (旧 popupTreeWinMC)。</summary>
    private void PopupAtMouse()
    {
        Native.GetCursorPos(out var pos);
        var (w, h) = PopupSizePx(pos);
        pos.X -= w;
        pos.Y -= h;
        (pos.X, pos.Y) = ScreenHelper.Revise(pos.X, pos.Y, w, h);
        PopupTree(pos, Settings.Popup.HoldSelect);
    }

    /// <summary>ポップアップを表示 (旧 popupTreeWindow)。</summary>
    public void PopupTree(Native.POINT pos, bool keepSelection, DataItem? openItem = null)
    {
        if (Phase != Phase.Idle || _popup is null)
        {
            return;
        }
        if (_focus.ActiveWindow == _popup.Hwnd)
        {
            return;
        }
        Phase = Phase.Popup;
        StopAppendHotKeys();
        _msg.KillTimer(TimerActive);
        var (w, h) = PopupSizePx(pos);
        _popup.ShowPopup(pos.X, pos.Y, w, h, keepSelection, openItem);
    }

    /// <summary>ポップアップが閉じられた (旧 closeTreeWindow)。</summary>
    public async void OnPopupClosed(PopupResult result)
    {
        if (Phase != Phase.Popup)
        {
            return;
        }
        Phase = Phase.Lock;
        bool isPaste = !result.CopyOnly;
        Log.Info("OnPopupClosed: 開始");
        try
        {
            InputSender.WaitKeysReleased();
            Log.Info("OnPopupClosed: キー解放待ち終了");
            if (result.Ok && (result.Checked.Count > 0 || result.Selected is not null))
            {
                var clip = _clip.GetText();
                var saved = _clip.Snapshot();
                UpdateKeySet(_focus.ActiveWindow);
                _focus.Restore();
                Thread.Sleep(30);
                Log.Info($"OnPopupClosed: 前面が貼り付け先={Native.GetForegroundWindow() == _focus.ActiveWindow}");
                var items = result.Checked.Count > 0 ? result.Checked : new[] { result.Selected! };
                string sel = items.Any(NeedsSelection) ? GetSelection(_keySet) : "";
                var played = new List<DataItem>();
                foreach (var item in items)
                {
                    if (!await PlayDataAsync(item, clip, saved, sel, isPaste, isChange: result.Checked.Count == 0))
                    {
                        // マクロエラーなどで中止: $SEL の取得で書き換えたクリップボードを元に戻す
                        RestoreClipboard(saved);
                        break;
                    }
                    played.Add(item);
                }
                if (result.Checked.Count > 0 && isPaste)
                {
                    // 中止したときは、貼り付けていないワンタイム項目を残す
                    foreach (var it in played.Where(i => i.IsOneTime))
                    {
                        Tree.Delete(it);
                    }
                }
            }
            else if (result.Ok && result.Text is { } text)
            {
                PlayTranslation(text, result.CopyOnly);
            }
            else
            {
                _focus.Restore();
            }
            MarkOwnClipboardChanges();
            if (StockMode && Tree.GetOneTimeItem() is null)
            {
                ToggleStockMode();
            }
            if (_selectBackup is not null)
            {
                Settings.SelectId = _selectBackup.Id;
                _selectBackup = null;
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            SaveData();
            Settings.SaveEnv();
            Log.Info($"OnPopupClosed: 保存 {sw.ElapsedMilliseconds}ms");
        }
        catch (Exception ex)
        {
            Log.Error("OnPopupClosed", ex);
        }
        finally
        {
            if (StockMode && Settings.Etc.ActiveTime > 0)
            {
                _msg.SetTimer(TimerActive, Settings.Etc.ActiveTime);
            }
            SetAppendHotKeys();
            Phase = Phase.Idle;
        }
    }

    // =====================================================================
    // 翻訳
    // =====================================================================

    /// <summary>訳はメモリにだけ残す (Charu4 を終了すると消える)。</summary>
    private readonly TranslationCache _translationCache = new();
    private TranslationSession? _translation;

    /// <summary>直近の履歴の翻訳。対象がなければ null (message に理由)。同じ内容を翻訳中なら、それを返す。</summary>
    internal TranslationSession? GetTranslation(out string message)
    {
        message = "";
        var settings = Settings.Translate;
        var texts = TranslationSession.RecentTexts(Tree, settings.Recent);
        if (texts.Count == 0)
        {
            message = Tree.All().Any(i => i.IsHistoryFolder)
                ? "翻訳できる履歴がありません。翻訳したい文章をコピーしてから、もう一度開いてください。"
                : "履歴フォルダがありません。コピーした文章を翻訳するには、履歴フォルダを作ってください。";
            return null;
        }
        if (_translation is { IsRunning: true } running && running.IsSameAs(texts, settings))
        {
            return running;
        }
        return _translation = new TranslationSession(texts, settings, _translationCache, async (t, langs, cancel) =>
        {
            // 原文と訳はログに書かない
            var sw = Stopwatch.StartNew();
            string result = "失敗";
            try
            {
                var r = await Task.Run(() => ClaudeTranslator.TranslateAsync(t, langs, settings, cancel), cancel);
                result = $"成功 {r.Count(x => x is not null)} 件";
                return r;
            }
            catch (Exception ex) when (ex is not TranslationException and not OperationCanceledException)
            {
                Log.Error("Translate", ex);
                throw new TranslationException("翻訳中にエラーが起きました。");
            }
            finally
            {
                Log.Info($"Translate: {t.Count} 件 {t.Sum(x => x.Length)} 文字 × {langs.Count} 言語 {result} {sw.ElapsedMilliseconds}ms");
            }
        });
    }

    internal void CancelTranslation()
    {
        _translation?.Cancel();
    }

    /// <summary>
    /// 翻訳の一覧で決めた文字列を貼り付ける。マクロは展開しない。
    /// to_clipboard の設定に関係なく、貼り付け前のクリップボードに戻す (コピーのみのときは残す)。
    /// </summary>
    private void PlayTranslation(string text, bool copyOnly)
    {
        if (copyOnly)
        {
            _focus.Restore();
            if (_clip.SetText(text))
            {
                _clipBackup = text;
            }
            else
            {
                NotifyCopyFailed();
            }
            return;
        }
        var clip = _clip.GetText();
        var saved = _clip.Snapshot();
        UpdateKeySet(_focus.ActiveWindow);
        _focus.Restore();
        Thread.Sleep(30);
        foreach (var key in Settings.Keys.ResolveAll(_focus.ActiveTitle, _keySet))
        {
            if (!PasteText(text, key))
            {
                break;
            }
        }
        _clipBackup = clip;
        RestoreClipboard(saved);
    }

    /// <summary>クリップボードを退避した内容に戻す。戻せなければ、貼り付けに使った内容などが残っていることを知らせる。</summary>
    private void RestoreClipboard(ClipboardSnapshot saved)
    {
        if (!_clip.Restore(saved))
        {
            Log.Info($"RestoreClipboard: 戻せない (退避の失敗={saved.Failed})");
            _tray.Notify(AppName, "クリップボードを元の内容に戻せませんでした。必要ならコピーし直してください。", error: true);
        }
    }

    private void NotifyPasteAborted()
    {
        Log.Info("貼り付けを中止: クリップボードに書き込めない");
        _tray.Notify(AppName, "他のアプリがクリップボードを使用中のため、貼り付けを中止しました。もう一度試してください。", error: true);
    }

    private void NotifyCopyFailed()
    {
        Log.Info("コピーできない: クリップボードに書き込めない");
        _tray.Notify(AppName, "他のアプリがクリップボードを使用中のため、コピーできませんでした。もう一度試してください。", error: true);
    }

    private bool NeedsSelection(DataItem item)
    {
        if (item.IsImage || MacroOff(item))
        {
            return false;
        }
        var data = item.Data;
        return data.Contains("$SEL", StringComparison.Ordinal)
            || (data.Contains(MacroEngine.CsStart, StringComparison.Ordinal) && data.Contains("Sel", StringComparison.Ordinal));
    }

    /// <summary>項目に使うマクロ名。トレイの「マクロを展開しない」は項目・フォルダの Macro= より優先する。</summary>
    private string MacroNameOf(DataItem item)
    {
        if (string.Equals(Settings.MacroPlugin, "no", StringComparison.OrdinalIgnoreCase))
        {
            return "no";
        }
        return DataTree.GetInheritedOption(item, DataOptions.Macro) ?? Settings.MacroPlugin;
    }

    private bool MacroOff(DataItem item)
    {
        return string.Equals(MacroNameOf(item), "no", StringComparison.OrdinalIgnoreCase);
    }

    // =====================================================================
    // 貼り付け
    // =====================================================================

    /// <summary>貼り付け先ウィンドウに応じてキー設定を切り替え (旧 setAppendKeyInit)。変わったら true。</summary>
    private bool UpdateKeySet(nint hwnd)
    {
        if (hwnd == 0 || hwnd == _activeKeyWnd)
        {
            return false;
        }
        var title = Native.GetWindowTitle(hwnd);
        if (title.Length == 0)
        {
            return false;
        }
        _keySet = Settings.Keys.Resolve(title);
        _activeKeyWnd = hwnd;
        return true;
    }

    // ---- マクロの非同期実行 (I2) ----

    private CancellationTokenSource? _macroCts;
    private volatile bool _ownUiShown;
    private IDisposable? _busyTimer;

    /// <summary>時間がかかりうるマクロ (C#・$SHELL・プラグイン) を含むか。含まなければ UI スレッドでそのまま展開する。</summary>
    private static bool NeedsBackground(string data)
    {
        return data.Contains(MacroEngine.CsStart, StringComparison.Ordinal)
            || data.Contains("$SHELL<", StringComparison.Ordinal)
            || data.Contains(MacroEngine.PlugStart, StringComparison.Ordinal);
    }

    private static bool IsOwnWindow(nint hwnd)
    {
        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == (uint)Environment.ProcessId;
    }

    /// <summary>
    /// マクロを別スレッドで実行し、UI スレッドは待たずにメッセージ処理を続ける。
    /// 0.5 秒以上かかるとトレイアイコンを「実行中」にし、Esc / トレイメニューで中止できる
    /// (中止しても .NET ではスレッドを止められないので結果を捨てる。C# マクロには Cancel トークンで中止を伝える)。
    /// </summary>
    private Task<string> RunMacroAsync(Func<CancellationToken, string> expand)
    {
        var cts = new CancellationTokenSource();
        _macroCts = cts;
        _ownUiShown = false;
        var tcs = new TaskCompletionSource<string>();
        cts.Token.Register(() => _dispatcher.Post(() => tcs.TrySetCanceled()));
        _busyTimer = _dispatcher.StartOnce(TimeSpan.FromMilliseconds(500), () => SetBusy(true));
        var token = cts.Token;
        Task.Run(() =>
        {
            try
            {
                var r = expand(token);
                _dispatcher.Post(() => tcs.TrySetResult(r));
            }
            catch (Exception ex)
            {
                _dispatcher.Post(() => tcs.TrySetException(ex));
            }
        });
        return FinishMacro(tcs.Task, cts);
    }

    private async Task<string> FinishMacro(Task<string> task, CancellationTokenSource cts)
    {
        try
        {
            return await task;
        }
        finally
        {
            _busyTimer?.Dispose();
            _busyTimer = null;
            SetBusy(false);
            if (ReferenceEquals(_macroCts, cts))
            {
                _macroCts = null;
            }
            cts.Dispose();
        }
    }

    private bool _busyShown;

    private void SetBusy(bool busy)
    {
        if (busy == _busyShown)
        {
            return;
        }
        _busyShown = busy;
        if (busy)
        {
            _tray.Update(AppIcons.TrayBusy, "Charu4: マクロ実行中 (Esc で中止)");
            _hotKeys.Register(HotKeyManager.CancelMacro, HotKeyModifiers.None, 0x1B /* VK_ESCAPE */);
        }
        else
        {
            _hotKeys.Unregister(HotKeyManager.CancelMacro);
            _tray.Update(TrayIconName(StockMode), TrayTip());
        }
    }

    /// <summary>実行中のマクロを中止 (Esc / トレイメニュー)。</summary>
    private void CancelMacro()
    {
        try
        {
            _macroCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>項目を展開して貼り付ける (旧 playData)。マクロエラーやクリップボードに書き込めないときは false。</summary>
    /// <param name="clip">貼り付け前のクリップボードのテキスト ($CLIP 用)。</param>
    /// <param name="saved">貼り付け前のクリップボード全形式 (ToClipboard=false のとき復元する)。</param>
    private async Task<bool> PlayDataAsync(DataItem item, string clip, ClipboardSnapshot saved, string sel, bool isPaste, bool isChange)
    {
        string text = "";
        byte[]? dib = null;
        if (item.IsImage)
        {
            // 画像の項目 (I7): マクロは無し。PNG を DIB に戻してクリップボードに置く
            dib = await ImageCodec.PngToDibAsync(item.Image!);
            if (dib is null)
            {
                Warn("画像を読み込めませんでした。");
                return false;
            }
        }
        else
        {
            try
            {
                var macroName = MacroNameOf(item);
                var ctx = new MacroContext(sel, clip, item, _focus.ActiveTitle, DateTime.Now);
                // 印付きの結果 (選択文字列などから来たタグは実行しない)。貼り付けは ExecData で分割する
                text = NeedsBackground(item.Data) && !MacroOff(item)
                    ? await RunMacroAsync(token => Macro.ExpandMarked(item.Data, ctx with { Cancellation = token }, macroName))
                    : Macro.ExpandMarked(item.Data, ctx, macroName);
            }
            catch (MacroScriptException ex)
            {
                Warn(ex.Message);
                return false;
            }
            catch (OperationCanceledException)
            {
                Warn("マクロの実行を中止しました。");
                return false;
            }
        }
        // $SHELL や $RELATE だけの項目は、起動したアプリが前面に来るのが普通。貼り付けるものがないので、前面が変わっていても中止しない
        bool hasOutput = dib is not null || MacroEngine.HasOutput(text, item);
        if (isPaste && hasOutput && _focus.ActiveWindow != 0 && Native.GetForegroundWindow() != _focus.ActiveWindow)
        {
            if (_ownUiShown || IsOwnWindow(Native.GetForegroundWindow()))
            {
                // 入力プラグインなど Charu4 自身のダイアログでフォーカスが移った場合は貼り付け先に戻す
                _focus.Restore();
                Thread.Sleep(30);
            }
            else
            {
                // マクロ実行中にユーザーが別のウィンドウに切り替えた: 誤爆しないよう貼り付けない
                Warn("マクロの実行中に別のウィンドウに切り替わったため、貼り付けを中止しました。");
                return false;
            }
        }
        if (!isPaste)
        {
            bool copied = dib is not null ? _clip.SetImage(dib, item.Image!) : _clip.SetText(MacroEngine.Unmark(text));
            if (!copied)
            {
                NotifyCopyFailed();
            }
            return copied;
        }
        if (!(dib is not null ? ExecImage(dib, item) : ExecData(text, item)))
        {
            return false;
        }
        if (!Settings.Etc.ToClipboard)
        {
            // 画像・ファイル等も含めて貼り付け前のクリップボードに戻す
            _clipBackup = clip;
            RestoreClipboard(saved);
        }
        if (isChange)
        {
            var owner = DataTree.FindOptionOwner(item, DataOptions.Move);
            if (owner is not null && DataOptions.GetInt(owner.Macro, DataOptions.Move) > 0 && item.Parent is not null)
            {
                Tree.MoveToFolderTop(item);
            }
            if (item.IsOneTime)
            {
                Tree.Delete(item);
            }
        }
        return true;
    }

    /// <summary>キーマクロを挟みながら貼り付ける (旧 execData)。クリップボードに書き込めなければ、残りのキーも送らずに false。</summary>
    private bool ExecData(string text, DataItem? item)
    {
        if (DataTree.GetInheritedOption(item, DataOptions.BeforeKey) is { Length: > 0 } before)
        {
            InputSender.ExecKeyMacro(before);
        }
        var title = _focus.ActiveTitle;
        foreach (var seg in MacroEngine.SplitKeyMacros(text))
        {
            if (seg.Text.Length > 0)
            {
                foreach (var key in Settings.Keys.ResolveAll(title, _keySet))
                {
                    if (!PasteText(seg.Text, key))
                    {
                        return false;
                    }
                }
                _clipBackup = seg.Text;
            }
            if (seg.KeyMacro is { Length: > 0 } km)
            {
                InputSender.ExecKeyMacro(km);
            }
        }
        if (DataTree.GetInheritedOption(item, DataOptions.AfterKey) is { Length: > 0 } after)
        {
            InputSender.ExecKeyMacro(after);
        }
        return true;
    }

    /// <summary>画像をクリップボード経由で貼り付ける (I7)。前後のキー (BeforKey/AfterKey) にも対応。</summary>
    private bool ExecImage(byte[] dib, DataItem item)
    {
        if (DataTree.GetInheritedOption(item, DataOptions.BeforeKey) is { Length: > 0 } before)
        {
            InputSender.ExecKeyMacro(before);
        }
        foreach (var key in Settings.Keys.ResolveAll(_focus.ActiveTitle, _keySet))
        {
            if (!_clip.SetImage(dib, item.Image!))
            {
                NotifyPasteAborted();
                return false;
            }
            _clip.WaitOthersDone();
            SendPasteKey(key);
        }
        _clipBackup = "";
        if (DataTree.GetInheritedOption(item, DataOptions.AfterKey) is { Length: > 0 } after)
        {
            InputSender.ExecKeyMacro(after);
        }
        return true;
    }

    /// <summary>
    /// クリップボード経由で貼り付け (旧 pasteData)。クリップボードに書き込めなければ、
    /// 前の内容が貼り付かないよう、貼り付けキーを送らずに false。
    /// </summary>
    private bool PasteText(string text, CopyPasteKey key)
    {
        if (!_clip.SetText(text))
        {
            NotifyPasteAborted();
            return false;
        }
        if (StockMode)
        {
            _clipBackup = text;
        }
        _clip.WaitOthersDone();
        SendPasteKey(key);
        return true;
    }

    /// <summary>貼り付けキー (またはメッセージ) を送る。</summary>
    private void SendPasteKey(CopyPasteKey key)
    {
        switch (key.Method)
        {
            case KeySendMethod.Event:
                InputSender.KeyUpDown(key.PasteMod, (int)key.PasteVk, InputSender.Phase.Both);
                Thread.Sleep(Math.Max(key.PasteWait, 0));
                break;
            case KeySendMethod.Message:
                Native.PostMessage(_focus.FocusWindow, key.PasteMessage.Msg, key.PasteMessage.WParam, key.PasteMessage.LParam);
                Thread.Sleep(Math.Max(key.PasteWait, 0));
                break;
        }
    }

    /// <summary>
    /// 貼り付け先の選択文字列を取得 (旧 getSelectString)。まず UI Automation で読み (I6)、
    /// 取れなければ (非対応アプリ・選択なし) 従来どおりコピーキーを送ってクリップボードから読む。
    /// </summary>
    private string GetSelection(CopyPasteKey key)
    {
        if (Settings.Etc.SelectionByUia && !IsOwnWindow(Native.GetForegroundWindow()) && UiaSelection.TryGet(UiaTimeoutMs, out var uia))
        {
            return uia;
        }
        return GetSelectionByCopy(key);
    }

    private const int UiaTimeoutMs = 1000;
    private const int CopyPolls = 6;

    private string GetSelectionByCopy(CopyPasteKey key)
    {
        if (!_clip.SetText(""))
        {
            // 退避もできていないことが多いので、コピーキーを送って元の内容を上書きしない
            NotifyCopyFailed();
            return "";
        }
        _clip.WaitOthersDone();
        uint seqBefore = Native.GetClipboardSequenceNumber();
        foreach (var k in Settings.Keys.ResolveAll(_focus.ActiveTitle, key))
        {
            switch (k.Method)
            {
                case KeySendMethod.Event:
                    InputSender.KeyUpDown(k.CopyMod, (int)k.CopyVk, InputSender.Phase.Both);
                    break;
                case KeySendMethod.Message:
                    Native.PostMessage(_focus.FocusWindow, k.CopyMessage.Msg, k.CopyMessage.WParam, k.CopyMessage.LParam);
                    break;
            }
        }
        // CopyWait ごとにクリップボードを見る (最大 CopyPolls 回)
        for (int i = 0; i < CopyPolls; i++)
        {
            // 貼り付け先のコピーが Charu4 (今のクリップボードの所有者) に送る WM_DESTROYCLIPBOARD を処理しながら待つ
            Native.SleepPumpingSent(Math.Max(key.CopyWait, 10));
            if (Native.GetClipboardSequenceNumber() != seqBefore && _clip.TryGetText(out var s) && s.Length > 0)
            {
                Log.Info($"GetSelectionByCopy: {s.Length} 文字 ({i + 1} 回目)");
                return s;
            }
        }
        Log.Info("GetSelectionByCopy: 取得できず");
        return "";
    }

    /// <summary>項目に設定されたホットキー (旧 playHotItem)。</summary>
    private async void PlayHotItem(int index)
    {
        try
        {
            await PlayHotItemAsync(index);
        }
        catch (Exception ex)
        {
            Log.Error("PlayHotItem", ex);
            Phase = Phase.Idle;
        }
    }

    private async Task PlayHotItemAsync(int index)
    {
        if (index < 0 || index >= _hotItems.Count)
        {
            return;
        }
        var hot = _hotItems[index];
        var item = hot.Item;
        if (item.IsFolder)
        {
            if (hot.OptionKey == DataOptions.DirectCopyKey)
            {
                // ダイレクトコピー: 選択文字列をフォルダに追加
                Phase = Phase.Lock;
                try
                {
                    StopAppendHotKeys();
                    _focus.Capture();
                    InputSender.WaitKeysReleased(hot.Spec.Vk);
                    UpdateKeySet(_focus.ActiveWindow);
                    var saved = _clip.Snapshot();
                    var sel = GetSelection(_keySet);
                    if (sel.Length > 0)
                    {
                        Tree.Add(new DataItem { Kind = DataKind.Lock, Data = sel, Title = DataTree.MakeTitle(sel) }, item, asChild: true);
                        ScheduleSave();
                    }
                    RestoreClipboard(saved);
                    MarkOwnClipboardChanges();
                }
                finally
                {
                    SetAppendHotKeys();
                    Phase = Phase.Idle;
                }
            }
            else
            {
                // ホットキー: そのフォルダを開いた状態でポップアップ
                var pos = GetPopupPos(Settings.Popup.Position);
                PopupTree(pos, true, item);
            }
            return;
        }

        Phase = Phase.Lock;
        try
        {
            StopAppendHotKeys();
            var clip = _clip.GetText();
            var saved = _clip.Snapshot();
            _focus.Capture();
            InputSender.WaitKeysReleased(hot.Spec.Vk);
            UpdateKeySet(_focus.ActiveWindow);
            if (hot.OptionKey == DataOptions.DirectCopyKey)
            {
                // ダイレクトコピー: 選択文字列で項目の本文を置き換え
                // 何も選択されていなければ本文を消さない
                var sel = GetSelection(_keySet);
                if (sel.Length > 0)
                {
                    Tree.Edit(item, i => i.Data = sel);
                }
                RestoreClipboard(saved);
            }
            else
            {
                var sel = NeedsSelection(item) ? GetSelection(_keySet) : "";
                if (!await PlayDataAsync(item, clip, saved, sel, isPaste: true, isChange: true))
                {
                    RestoreClipboard(saved);
                }
            }
            MarkOwnClipboardChanges();
            ScheduleSave();
        }
        finally
        {
            SetAppendHotKeys();
            Phase = Phase.Idle;
        }
    }

    // =====================================================================
    // IMacroHost / IScriptActions
    // =====================================================================

    public string ResolvePath(string path)
    {
        if (string.IsNullOrEmpty(path) || Path.IsPathRooted(path))
        {
            return path;
        }
        var p1 = Path.Combine(Path.GetDirectoryName(Settings.FilePath) ?? AppDataDir, path);
        return File.Exists(p1) ? p1 : Path.Combine(ExeDir, path);
    }

    public void ShellOpen(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, WorkingDirectory = ExeDir });
        }
        catch (Exception ex)
        {
            Warn($"開けませんでした。\n{target}\n{ex.Message}");
        }
    }

    public void RunCommand(string commandLine)
    {
        try
        {
            var (file, args) = SplitCommandLine(commandLine);
            var before = Native.GetForegroundWindow();
            using var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true, WorkingDirectory = ExeDir });
            if (p is not null)
            {
                // 切り替わる途中は前面のウィンドウがない (0) ことがある
                LaunchWait.Wait(p.WaitForInputIdle, () => Native.GetForegroundWindow() is var now && now != 0 && now != before, 10000);
            }
        }
        catch (Exception ex)
        {
            Warn($"実行できませんでした。\n{commandLine}\n{ex.Message}");
        }
    }

    private static (string File, string Args) SplitCommandLine(string cmd)
    {
        cmd = cmd.Trim();
        if (cmd.StartsWith('"'))
        {
            int end = cmd.IndexOf('"', 1);
            if (end > 0)
            {
                return (cmd[1..end], cmd[(end + 1)..].Trim());
            }
        }
        int sp = cmd.IndexOf(' ');
        return sp < 0 ? (cmd, "") : (cmd[..sp], cmd[(sp + 1)..]);
    }

    public void Warn(string message)
    {
        if (!_dispatcher.HasAccess)
        {
            // マクロは別スレッドで実行されるので UI スレッドに戻して通知する
            _dispatcher.Post(() => Warn(message));
            return;
        }
        // ログには 1 行目だけを書く (2 行目以降はデータ・選択文字列などを含みうるため)
        int nl = message.IndexOf('\n');
        Log.Info("[WARN] " + (nl < 0 ? message : message[..nl].TrimEnd('\r')));
        _tray.Notify(AppName, message, error: true);
    }

    string? IPluginHost.InputBox(string title, string defaultText)
    {
        _ownUiShown = true;
        return Interop.InputBox.Show(title, defaultText);
    }

    void IPluginHost.SendMessageToTarget(bool post, bool toFocus, uint msg, nuint wParam, nint lParam)
    {
        var hwnd = toFocus ? _focus.FocusWindow : _focus.ActiveWindow;
        if (hwnd == 0)
        {
            return;
        }
        if (post)
        {
            Native.PostMessage(hwnd, msg, wParam, lParam);
        }
        else
        {
            Native.SendMessage(hwnd, msg, wParam, lParam);
        }
    }

    void IScriptActions.SendKeys(string keyMacro)
    {
        InputSender.ExecKeyMacro(keyMacro);
    }

    void IScriptActions.Shell(string commandLine)
    {
        RunCommand(commandLine);
    }

    void IScriptActions.Open(string target)
    {
        ShellOpen(target);
    }

    /// <summary>ポップアップ上の選択項目を保存 (次回表示時に復元)。</summary>
    public void RememberSelection(DataItem? item)
    {
        _selectBackup = item;
    }

    public void NotifyTreeEdited()
    {
        ScheduleSave();
    }

    /// <summary>項目ホットキーを再登録 (ポップアップ表示中は閉じたときに登録される)。</summary>
    public void SetAppendHotKeysLater()
    {
        if (Phase == Phase.Idle)
        {
            SetAppendHotKeys();
        }
    }
}
