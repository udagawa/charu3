using System.Diagnostics;
using Charu4.Core.Data;
using Charu4.Core.Macro;
using Charu4.Core.Plugins;
using Charu4.Core.Settings;
using Charu4.Core.Storage;
using Charu4.Interop;
using Charu4.Scripting;
using Charu4.Views;
using Microsoft.UI.Dispatching;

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
internal sealed record PopupResult(bool Ok, DataItem? Selected, IReadOnlyList<DataItem> Checked);

/// <summary>
/// アプリ本体 (旧 CCharu3App)。常駐・ホットキー・履歴記録・ストックモード・貼り付けを担当する。
/// すべて UI スレッドで動作する。
/// </summary>
internal sealed class AppController : IMacroHost, IScriptActions, IPluginHost, IDisposable
{
    public const string AppName = "Charu4";
    public static string Version => typeof(AppController).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    private const nuint TimerSelfDiagnosis = 605, TimerActive = 606, TimerMouse = 607, TimerSave = 608;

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

    private readonly DispatcherQueue _dispatcher;
    private MessageWindow _msg = null!;
    private ClipboardService _clip = null!;
    private HotKeyManager _hotKeys = null!;
    private readonly KeyboardHook _hook = new();
    private TrayIcon _tray = null!;
    private readonly FocusInfo _focus = new();
    private PopupWindow? _popup;

    private string _clipBackup = "";
    private CopyPasteKey _keySet = new();
    private nint _activeKeyWnd;
    private bool _wordBugClipCheck;
    private bool _cornerArmed;
    private long _lastPopupTap, _lastFifoTap;
    private uint _ignoreClipSeqUpTo;
    private DataItem? _selectBackup;
    private bool _imeWasOpen;

    private sealed class HotItem
    {
        public required DataItem Item { get; init; }
        public required string OptionKey { get; init; }
        public required HotKeySpec Spec { get; init; }
        public long LastTap { get; set; }
    }

    private readonly List<HotItem> _hotItems = new();

    public AppController()
    {
        Current = this;
        _dispatcher = DispatcherQueue.GetForCurrentThread();
        Macro = new MacroEngine(this);
        CSharp = new CSharpMacroRunner(this);
        Macro.CSharpRunner = CSharp;
        Macro.Plugins = new CSharpPluginResolver(CSharp, () => new PluginContext(null, "", "", _focus.ActiveTitle, this, PluginSearchDirectories()));
    }

    /// <summary>プラグインの辞書ファイルや plugins\*.csx を探すフォルダ (設定フォルダ → exe フォルダ)。</summary>
    public IReadOnlyList<string> PluginSearchDirectories()
    {
        var list = new List<string>();
        if (Settings?.FilePath is { } ini && Path.GetDirectoryName(ini) is { Length: > 0 } d)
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
        Log.Info($"Start {AppName} {Version} ini={Settings.FilePath}");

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
        _tray.Show(IconPath(false), TrayTip());
        _hook.ModifierTapped += OnModifierTapped;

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

    /// <summary>データの読み込み。DB が無く旧データがあれば移行を提案する。</summary>
    private void LoadData()
    {
        Store = new DuckDbDataStore(Settings.DataFile);
        if (!Store.Exists)
        {
            var legacy = FindLegacyData();
            if (legacy is not null && Win32Dialogs.Confirm(
                $"Charu3 のデータファイルが見つかりました。\n\n{legacy}\n\nCharu4 (DuckDB) に移行しますか?\n(元のファイルは変更しません)"))
            {
                try
                {
                    var s = DataImporter.Migrate(legacy, Store.FilePath, merge: false);
                    Win32Dialogs.Show($"移行しました: フォルダ {s.Folders} 件 / データ {s.Items} 件\n{Store.FilePath}");
                }
                catch (Exception ex)
                {
                    Win32Dialogs.Error($"移行に失敗しました。\n{ex.Message}");
                }
            }
        }
        try
        {
            Tree = Store.Exists ? Store.Load(Settings.TreeId) : CreateInitialTree();
        }
        catch (Exception ex)
        {
            Log.Error("LoadData", ex);
            Win32Dialogs.Error($"データファイルを読み込めませんでした。\n{Store.FilePath}\n{ex.Message}");
            Tree = new DataTree();
        }
        Tree.MaxId = Math.Max(Tree.MaxId, Settings.TreeId);
        if (!Store.Exists)
        {
            SaveData();
        }
    }

    private string? FindLegacyData()
    {
        var cands = new List<string?>
        {
            Settings.LegacyDataFile,
            Path.Combine(ExeDir, Environment.UserName, "Charu3.c3d"),
            Path.Combine(ExeDir, "Charu3.c3d"),
        };
        return cands.FirstOrDefault(p => p is not null && File.Exists(p) && C3dReader.IsC3d(p));
    }

    private static DataTree CreateInitialTree()
    {
        var t = new DataTree();
        var h = t.Add(new DataItem { Kind = DataKind.History, Title = "履歴", Macro = "Count=20" });
        t.Add(new DataItem { Kind = DataKind.Lock, Title = "今日の日付", Data = "<charuMACRO>$Y/$M/$D</charuMACRO>", Icon = IconKind.Date }, h);
        return t;
    }

    public void SaveData()
    {
        if (Settings.Etc.DontSave)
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
            Microsoft.UI.Xaml.Application.Current.Exit();
        }
    }

    public void Dispose()
    {
        _hook.Dispose();
        _hotKeys?.Dispose();
        _clip?.Dispose();
        _tray?.Dispose();
        _popup?.DestroyPopup();
        _msg?.Dispose();
    }

    private void StartTimers()
    {
        if (Settings.Etc.SelfDiagnosisTime > 0)
        {
            _msg.SetTimer(TimerSelfDiagnosis, Settings.Etc.SelfDiagnosisTime);
        }
        else
        {
            _msg.KillTimer(TimerSelfDiagnosis);
        }
        if ((Settings.Popup.CornerPopup & 0x1e) != 0)
        {
            _msg.SetTimer(TimerMouse, Settings.Popup.CornerPopupTime);
        }
        else
        {
            _msg.KillTimer(TimerMouse);
        }
        if (StockMode && Settings.Etc.ActiveTime > 0)
        {
            _msg.SetTimer(TimerActive, Settings.Etc.ActiveTime);
        }
    }

    private string IconPath(bool stock)
    {
        return Path.Combine(ExeDir, "Assets", stock ? "tray_stock.ico" : "tray_normal.ico");
    }

    private string TrayTip()
    {
        return StockMode ? $"{AppName} - ストックモード" : AppName;
    }

    // =====================================================================
    // ホットキー
    // =====================================================================

    private static HotKeyModifiers DoubleTapMod(int setting)
    {
        return setting switch
        {
            1 => HotKeyModifiers.Shift,
            2 => HotKeyModifiers.Control,
            3 => HotKeyModifiers.Alt,
            _ => HotKeyModifiers.None,
        };
    }

    private static int ModToVk(HotKeyModifiers mod)
    {
        return mod switch
        {
            HotKeyModifiers.Shift => Native.VK_SHIFT,
            HotKeyModifiers.Control => Native.VK_CONTROL,
            HotKeyModifiers.Alt => Native.VK_MENU,
            _ => 0,
        };
    }

    /// <summary>ポップアップキー・ストックモードキーを登録 (旧 registerHotkey)。</summary>
    public void RegisterHotKeys()
    {
        var p = Settings.Popup;
        if (p.PopupKeyDoubleClick == 0)
        {
            if (!_hotKeys.Register(HotKeyManager.Popup, p.PopupKeyMod, p.PopupKey))
            {
                _tray.Notify(AppName, $"ポップアップキー ({new HotKeySpec(p.PopupKeyMod, (int)p.PopupKey, false)}) を登録できませんでした。", true);
            }
        }
        else
        {
            _hotKeys.Unregister(HotKeyManager.Popup);
        }
        if (p.FifoKeyDoubleClick == 0)
        {
            _hotKeys.Register(HotKeyManager.Fifo, p.FifoKeyMod, p.FifoKey);
        }
        else
        {
            _hotKeys.Unregister(HotKeyManager.Fifo);
        }
        UpdateHookState();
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
            _hotKeys.Register(HotKeyManager.Paste, _keySet.PasteMod, _keySet.PasteVk, noRepeat: false);
        }
        foreach (var (item, key, text) in Tree.HotKeyItems())
        {
            var spec = HotKeySpec.Parse(text);
            _hotItems.Add(new HotItem { Item = item, OptionKey = key, Spec = spec });
            if (!spec.IsDoubleTap)
            {
                _hotKeys.Register(HotKeyManager.ItemBase + _hotItems.Count - 1, spec.Modifiers, (uint)spec.Vk);
            }
        }
        UpdateHookState();
    }

    public void StopAppendHotKeys()
    {
        _hotKeys.Unregister(HotKeyManager.Paste);
        _hotKeys.UnregisterItems();
        _hotItems.Clear();
    }

    private void UpdateHookState()
    {
        bool need = Settings.Popup.PopupKeyDoubleClick != 0 || Settings.Popup.FifoKeyDoubleClick != 0
            || _hotItems.Any(h => h.Spec.IsDoubleTap);
        if (need)
        {
            _hook.Install();
        }
        else
        {
            _hook.Uninstall();
        }
    }

    private static bool IsSecondTap(ref long last, int intervalMs)
    {
        long now = Environment.TickCount64;
        if (now - last > intervalMs)
        {
            last = now;
            return false;
        }
        last = 0;
        return true;
    }

    /// <summary>修飾キー単独押し (2 度押し判定) (旧 WM_KEY_HOOK)。</summary>
    private void OnModifierTapped(int vk)
    {
        var p = Settings.Popup;
        if (p.PopupKeyDoubleClick != 0 && ModToVk(DoubleTapMod(p.PopupKeyDoubleClick)) == vk)
        {
            if (IsSecondTap(ref _lastPopupTap, p.DoubleClickPopupTime))
            {
                _dispatcher.TryEnqueue(() => OnHotKey(HotKeyManager.Popup));
            }
            return;
        }
        if (p.FifoKeyDoubleClick != 0 && ModToVk(DoubleTapMod(p.FifoKeyDoubleClick)) == vk)
        {
            if (IsSecondTap(ref _lastFifoTap, p.DoubleClickFifoTime))
            {
                _dispatcher.TryEnqueue(() => OnHotKey(HotKeyManager.Fifo));
            }
            return;
        }
        for (int i = 0; i < _hotItems.Count; i++)
        {
            var h = _hotItems[i];
            if (h.Spec.IsDoubleTap && ModToVk(h.Spec.Modifiers) == vk)
            {
                long last = h.LastTap;
                bool second = IsSecondTap(ref last, p.DoubleClickPopupTime);
                h.LastTap = last;
                if (second)
                {
                    int id = HotKeyManager.ItemBase + i;
                    _dispatcher.TryEnqueue(() => OnHotKey(id));
                }
                return;
            }
        }
    }

    private void OnHotKey(int id)
    {
        try
        {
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
                    CancelMacro();
                    break;
                case HotKeyManager.Paste:
                    if (Settings.Etc.WordBug && !Settings.Stock.Duplication)
                    {
                        _wordBugClipCheck = true;
                    }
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
                _hotKeys.Register(HotKeyManager.Paste, _keySet.PasteMod, _keySet.PasteVk, noRepeat: false);
            }
        }
        else if (id == TimerSelfDiagnosis)
        {
            _clip.Reset();
        }
        else if (id == TimerMouse)
        {
            CornerPopup();
        }
    }

    private const int MenuHelp = 1, MenuAbout = 2, MenuOption = 3, MenuAddData = 10, MenuClearOneTime = 11, MenuLockAll = 12,
        MenuDecideIcon = 13, MenuStock = 20, MenuExport = 30, MenuSwitchData = 31, MenuMigrate = 32,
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
             .Item(MenuMigrate, "Charu3 データ (.c3d) を取り込む(&I)...")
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
                ShellOpen("https://github.com/");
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
            case MenuMigrate:
                ImportFile(null, asRoot: true);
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
    private const string ImportFilter = "Charu データ (*.duckdb;*.c3d)|*.duckdb;*.c3d|すべてのファイル (*.*)|*.*";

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

    /// <summary>.duckdb / .c3d を取り込む (旧 OnImport)。</summary>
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
            if (C3dReader.IsC3d(path))
            {
                var db = Path.ChangeExtension(path, ".duckdb");
                if (File.Exists(db) && !Win32Dialogs.Confirm($"{db}\nは既に存在します。上書きして移行しますか?"))
                {
                    return;
                }
                if (File.Exists(db))
                {
                    File.Delete(db);
                }
                DataImporter.Migrate(path, db, merge: false);
                path = db;
            }
            SaveData();
            var store = new DuckDbDataStore(path);
            var tree = store.Load(Settings.TreeId);
            if (!ConfirmActiveContent(ActiveContentScanner.Scan(tree.ToRecords(forSave: false)), path))
            {
                return;
            }
            Store = store;
            Tree = tree;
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
                Settings.Save();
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
        if (_wordBugClipCheck)
        {
            _wordBugClipCheck = false;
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
                if (Settings.Stock.CopySound)
                {
                    Sound.Play(ResolvePath(Settings.Stock.WaveFile));
                }
                Tree.AddStock(text);
            }
            int rec = Settings.RecNumber;
            Tree.AddToHistoryFolders(text, _clipBackup, ref rec);
            Settings.RecNumber = rec;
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
                int rec = Settings.RecNumber;
                Tree.AddImageToHistoryFolders(png, $"[画像] {w}×{h}", ref rec);
                Settings.RecNumber = rec;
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
            if (Settings.Stock.OffClear)
            {
                Tree.ClearOneTime();
            }
        }
        else
        {
            StockMode = true;
            _clipBackup = "";
            UpdateKeySet(Native.GetForegroundWindow());
            _hotKeys.Register(HotKeyManager.Paste, _keySet.PasteMod, _keySet.PasteVk, noRepeat: false);
            if (Settings.Etc.ActiveTime > 0)
            {
                _msg.SetTimer(TimerActive, Settings.Etc.ActiveTime);
            }
        }
        _tray.Update(IconPath(StockMode), TrayTip());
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
            if (Settings.Stock.FifoMode != 0)
            {
                var item = Tree.GetOneTimeItem(Settings.Stock.FifoMode);
                var data = "";
                if (item is not null)
                {
                    data = item.Data;
                    Tree.Delete(item);
                }
                if (data.Length > 0 || !Settings.Stock.NoClear)
                {
                    for (int i = 0; i <= Settings.Etc.PasteWaitCount; i++)
                    {
                        if (_clip.SetText(data))
                        {
                            break;
                        }
                        Thread.Sleep(50);
                    }
                    _clipBackup = data;
                }
            }
            if (Settings.Stock.PasteSound)
            {
                Sound.Play(ResolvePath(Settings.Stock.WaveFile));
            }
            // ユーザーが押している修飾キーはそのまま、貼り付けキーを送る
            InputSender.KeyUpDown(_keySet.PasteMod, (int)_keySet.PasteVk, InputSender.Phase.Both, _keySet.Method == KeySendMethod.Charu2Pro);
            Thread.Sleep(Math.Max(_keySet.PasteWait, 30));
            MarkOwnClipboardChanges();
        }
        finally
        {
            _hotKeys.Register(HotKeyManager.Paste, _keySet.PasteMod, _keySet.PasteVk, noRepeat: false);
            if (Settings.Stock.AllClearOff && Tree.GetOneTimeItem(Settings.Stock.FifoMode) is null)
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
            _ => caret is { } c
                ? new Native.POINT { X = c.X + Settings.Popup.CaretOffsetX, Y = c.Y + Settings.Popup.CaretOffsetY }
                : cursor,
        };
        if (Settings.Popup.ReviseOutOfDesktop)
        {
            (p.X, p.Y) = ScreenHelper.Revise(p.X, p.Y, w, h);
        }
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
        if (Settings.Popup.ReviseOutOfDesktop)
        {
            (pos.X, pos.Y) = ScreenHelper.Revise(pos.X, pos.Y, w, h);
        }
        PopupTree(pos, Settings.Popup.HoldSelect);
    }

    /// <summary>画面の隅にマウスが触れたらポップアップ (旧 cornerPopup)。2 回連続で隅にいたら表示。</summary>
    private void CornerPopup()
    {
        Native.GetCursorPos(out var pos);
        var wa = ScreenHelper.WorkAreaAt(pos.X, pos.Y);
        var mon = wa; // 作業領域で判定 (タスクバー上は除外)
        int px = Settings.Popup.CornerPopupPix;
        int c = Settings.Popup.CornerPopup;
        PopupPosition? type = null;
        bool left = pos.X <= mon.Left + px, right = pos.X >= mon.Right - 1 - px;
        bool top = pos.Y <= mon.Top + px, bottom = pos.Y >= mon.Bottom - 1 - px;
        if ((c & 0x02) != 0 && left && top)
        {
            type = PopupPosition.LeftTop;
        }
        if ((c & 0x04) != 0 && right && top)
        {
            type = PopupPosition.RightTop;
        }
        if ((c & 0x08) != 0 && left && bottom)
        {
            type = PopupPosition.LeftBottom;
        }
        if ((c & 0x10) != 0 && right && bottom)
        {
            type = PopupPosition.RightBottom;
        }
        if (type is null)
        {
            _cornerArmed = false;
            return;
        }
        if (!_cornerArmed)
        {
            _cornerArmed = true;
            return;
        }
        _cornerArmed = false;
        PopupTree(GetPopupPos(type.Value), Settings.Popup.HoldSelect);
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
        if (Settings.Popup.AutoImeOff)
        {
            _imeWasOpen = Ime.GetOpen(_popup.Hwnd);
            if (_imeWasOpen)
            {
                Ime.SetOpen(_popup.Hwnd, false);
            }
        }
    }

    /// <summary>ポップアップが閉じられた (旧 closeTreeWindow)。</summary>
    public async void OnPopupClosed(PopupResult result)
    {
        if (Phase != Phase.Popup)
        {
            return;
        }
        Phase = Phase.Lock;
        bool isPaste = !Native.IsKeyDown(Native.VK_SHIFT);
        try
        {
            if (Settings.Popup.AutoImeOff && _imeWasOpen && _popup is not null)
            {
                Ime.SetOpen(_popup.Hwnd, true);
            }
            InputSender.WaitKeysReleased();
            if (result.Ok && (result.Checked.Count > 0 || result.Selected is not null))
            {
                var clip = _clip.GetText();
                var saved = _clip.Snapshot();
                UpdateKeySet(_focus.ActiveWindow);
                _focus.Restore();
                Thread.Sleep(30);
                var items = result.Checked.Count > 0 ? result.Checked : new[] { result.Selected! };
                string sel = items.Any(i => NeedsSelection(i.Data)) ? GetSelection(_keySet) : "";
                foreach (var item in items)
                {
                    if (!await PlayDataAsync(item, clip, saved, sel, isPaste, isChange: result.Checked.Count == 0))
                    {
                        // マクロエラーで中止: $SEL の取得で書き換えたクリップボードを元に戻す
                        _clip.Restore(saved);
                        break;
                    }
                }
                if (result.Checked.Count > 0 && isPaste)
                {
                    foreach (var it in result.Checked.Where(i => i.IsOneTime).ToList())
                    {
                        Tree.Delete(it);
                    }
                }
            }
            else
            {
                _focus.Restore();
            }
            MarkOwnClipboardChanges();
            if (Settings.Stock.AllClearOff && StockMode && Tree.GetOneTimeItem(Settings.Stock.FifoMode) is null)
            {
                ToggleStockMode();
            }
            if (_selectBackup is not null)
            {
                Settings.SelectId = _selectBackup.Id;
                _selectBackup = null;
            }
            SaveData();
            Settings.SaveEnv();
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

    private static bool NeedsSelection(string data)
    {
        return data.Contains("$SEL", StringComparison.Ordinal)
            || (data.Contains(MacroEngine.CsStart, StringComparison.Ordinal) && data.Contains("Sel", StringComparison.Ordinal));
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
    private DispatcherQueueTimer? _busyTimer;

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
        cts.Token.Register(() => _dispatcher.TryEnqueue(() => tcs.TrySetCanceled()));
        _busyTimer = _dispatcher.CreateTimer();
        _busyTimer.Interval = TimeSpan.FromMilliseconds(500);
        _busyTimer.IsRepeating = false;
        _busyTimer.Tick += (_, _) => SetBusy(true);
        _busyTimer.Start();
        var token = cts.Token;
        Task.Run(() =>
        {
            try
            {
                var r = expand(token);
                _dispatcher.TryEnqueue(() => tcs.TrySetResult(r));
            }
            catch (Exception ex)
            {
                _dispatcher.TryEnqueue(() => tcs.TrySetException(ex));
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
            _busyTimer?.Stop();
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
            _tray.Update(Path.Combine(ExeDir, "Assets", "tray_busy.ico"), "Charu4: マクロ実行中 (Esc で中止)");
            _hotKeys.Register(HotKeyManager.CancelMacro, HotKeyModifiers.None, 0x1B /* VK_ESCAPE */);
        }
        else
        {
            _hotKeys.Unregister(HotKeyManager.CancelMacro);
            _tray.Update(IconPath(StockMode), TrayTip());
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

    /// <summary>項目を展開して貼り付ける (旧 playData)。マクロエラー時は false。</summary>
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
                var macroName = DataTree.GetInheritedOption(item, DataOptions.Macro) ?? Settings.MacroPlugin;
                var ctx = new MacroContext(sel, clip, item, _focus.ActiveTitle, DateTime.Now);
                text = NeedsBackground(item.Data)
                    ? await RunMacroAsync(token => Macro.Expand(item.Data, ctx with { Cancellation = token }, macroName))
                    : Macro.Expand(item.Data, ctx, macroName);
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
        if (isPaste && _focus.ActiveWindow != 0 && Native.GetForegroundWindow() != _focus.ActiveWindow)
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
            if (dib is not null)
            {
                _clip.SetImage(dib, item.Image!);
            }
            else
            {
                _clip.SetText(text);
            }
            return true;
        }
        if (dib is not null)
        {
            ExecImage(dib, item);
        }
        else
        {
            ExecData(text, item);
        }
        if (!Settings.Etc.ToClipboard)
        {
            // 画像・ファイル等も含めて貼り付け前のクリップボードに戻す
            _clipBackup = clip;
            _clip.Restore(saved);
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

    /// <summary>キーマクロを挟みながら貼り付ける (旧 execData)。</summary>
    private void ExecData(string text, DataItem? item)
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
                    PasteText(seg.Text, key);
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
    }

    /// <summary>画像をクリップボード経由で貼り付ける (I7)。前後のキー (BeforKey/AfterKey) にも対応。</summary>
    private void ExecImage(byte[] dib, DataItem item)
    {
        if (DataTree.GetInheritedOption(item, DataOptions.BeforeKey) is { Length: > 0 } before)
        {
            InputSender.ExecKeyMacro(before);
        }
        foreach (var key in Settings.Keys.ResolveAll(_focus.ActiveTitle, _keySet))
        {
            _clip.SetImage(dib, item.Image!);
            SendPasteKey(key);
        }
        _clipBackup = "";
        if (DataTree.GetInheritedOption(item, DataOptions.AfterKey) is { Length: > 0 } after)
        {
            InputSender.ExecKeyMacro(after);
        }
    }

    /// <summary>クリップボード経由で貼り付け (旧 pasteData)。</summary>
    private void PasteText(string text, CopyPasteKey key)
    {
        if (StockMode)
        {
            _clipBackup = text;
        }
        _clip.SetText(text);
        SendPasteKey(key);
    }

    /// <summary>貼り付けキー (またはメッセージ) を送る。</summary>
    private void SendPasteKey(CopyPasteKey key)
    {
        switch (key.Method)
        {
            case KeySendMethod.Event:
            case KeySendMethod.Charu2Pro:
                InputSender.KeyUpDown(key.PasteMod, (int)key.PasteVk, InputSender.Phase.Both, key.Method == KeySendMethod.Charu2Pro);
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

    private string GetSelectionByCopy(CopyPasteKey key)
    {
        _clip.SetText("");
        uint seqBefore = Native.GetClipboardSequenceNumber();
        foreach (var k in Settings.Keys.ResolveAll(_focus.ActiveTitle, key))
        {
            switch (k.Method)
            {
                case KeySendMethod.Event:
                case KeySendMethod.Charu2Pro:
                    InputSender.KeyUpDown(k.CopyMod, (int)k.CopyVk, InputSender.Phase.Both, k.Method == KeySendMethod.Charu2Pro);
                    break;
                case KeySendMethod.Message:
                    Native.PostMessage(_focus.FocusWindow, k.CopyMessage.Msg, k.CopyMessage.WParam, k.CopyMessage.LParam);
                    break;
            }
        }
        for (int i = 0; i <= Settings.Etc.CopyWaitCount; i++)
        {
            Thread.Sleep(Math.Max(key.CopyWait, 10));
            if (Native.GetClipboardSequenceNumber() != seqBefore && _clip.TryGetText(out var s) && s.Length > 0)
            {
                return s;
            }
        }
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
                        int len = DataOptions.GetInt(item.Macro, DataOptions.TitleLen);
                        if (len < 1 || len > 256)
                        {
                            len = DataTree.DefaultTitleLength;
                        }
                        Tree.Add(new DataItem { Kind = DataKind.Lock, Data = sel, Title = DataTree.MakeTitle(sel, len) }, item, asChild: true);
                        ScheduleSave();
                    }
                    _clip.Restore(saved);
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
                var sel = GetSelection(_keySet);
                Tree.Edit(item, i => i.Data = sel);
                _clip.Restore(saved);
            }
            else
            {
                var sel = NeedsSelection(item.Data) ? GetSelection(_keySet) : "";
                if (!await PlayDataAsync(item, clip, saved, sel, isPaste: true, isChange: true))
                {
                    _clip.Restore(saved);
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
            Warn($"開けませんでした: {target}\n{ex.Message}");
        }
    }

    public void RunCommand(string commandLine)
    {
        try
        {
            var (file, args) = SplitCommandLine(commandLine);
            using var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true, WorkingDirectory = ExeDir });
            p?.WaitForInputIdle(10000);
        }
        catch (Exception ex)
        {
            Warn($"実行できませんでした: {commandLine}\n{ex.Message}");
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
        if (!_dispatcher.HasThreadAccess)
        {
            // マクロは別スレッドで実行されるので UI スレッドに戻して通知する
            _dispatcher.TryEnqueue(() => Warn(message));
            return;
        }
        Log.Info("[WARN] " + message);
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
