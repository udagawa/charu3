using Charu4.Core.Storage;

namespace Charu4.Core.Settings;

/// <summary>
/// 全設定 (旧 CInit)。セクション/キー名は Charu3.ini と互換。
/// </summary>
public sealed class Charu4Settings
{
    public const string IniFileName = "Charu4.ini";
    public const string LegacyIniFileName = "Charu3.ini";
    public const string BuiltinMacroName = "Charu3Data1.0";

    const string SecEnv = "Environment", SecWindow = "Windows", SecSearch = "Serch",
        SecEtc = "EtcSetting", SecPopup = "PouupSetting", SecFifo = "FifoSetting",
        SecVisual = "VisualSetting", SecKey = "KeySetting", SecMacro = "MacroTemplate";

    public string? FilePath { get; private set; }

    public EtcSettings Etc { get; set; } = new();
    public PopupSettings Popup { get; set; } = new();
    public StockSettings Stock { get; set; } = new();
    public VisualSettings Visual { get; set; } = new();
    public KeySettings Keys { get; set; } = new();

    // 環境
    public string DataFile { get; set; } = "";
    public string MacroPlugin { get; set; } = BuiltinMacroName;
    public int SelectId { get; set; } = -1;
    public int TreeId { get; set; }
    public int RecNumber { get; set; }
    public int ToolTipTime { get; set; } = 30000;
    public int ToolTipDelay { get; set; } = 300;
    public bool Debug { get; set; }
    public string LogFileName { get; set; } = "charu4.log";

    // ウィンドウ
    public int PopupWidth { get; set; } = 250;
    public int PopupHeight { get; set; } = 350;

    // 検索
    public int SearchKind { get; set; }
    public int SearchLogic { get; set; }
    public string SearchKey { get; set; } = "";

    public List<MacroTemplate> MacroTemplates { get; set; } = new();
    public List<MacroTemplate> DataMacroTemplates { get; set; } = new();

    /// <summary>旧形式 (.c3d) を指していた DataFile。移行提案に使う。</summary>
    public string? LegacyDataFile { get; set; }

    // ------------------------------------------------------------

    public static Charu4Settings Load(string iniPath, string defaultDataDir)
    {
        var ini = IniFile.Load(iniPath);
        var s = FromIni(ini, defaultDataDir);
        s.FilePath = iniPath;
        return s;
    }

    public static Charu4Settings FromIni(IniFile ini, string defaultDataDir)
    {
        var s = new Charu4Settings();
        bool B(string sec, string key, bool def) => ini.GetInt(sec, key, def ? 1 : 0) != 0;

        var e = s.Etc;
        e.MultiUser = ini.GetInt(SecEtc, "MulchUser", e.MultiUser);
        e.ToClipboard = B(SecEtc, "ToClipBord", e.ToClipboard);
        e.RecordImage = B(SecEtc, "RecordImage", e.RecordImage);
        e.SelectionByUia = B(SecEtc, "SelectionByUIA", e.SelectionByUia);
        e.FixToolTip = B(SecEtc, "FixToolTip", e.FixToolTip);
        e.IconClickAction = ini.GetInt(SecEtc, "IconClickAct", e.IconClickAction);
        e.WordBug = B(SecEtc, "WordBug", e.WordBug);
        e.SelfDiagnosisTime = ini.GetInt(SecEtc, "SelfDiagnosisTime", e.SelfDiagnosisTime);
        e.ActiveTime = ini.GetInt(SecEtc, "ActiveTime", e.ActiveTime);
        e.Minimization = B(SecEtc, "Minimization", e.Minimization);
        e.DontSave = B(SecEtc, "DontSave", e.DontSave);
        e.CopyWaitCount = ini.GetInt(SecEtc, "CopyWaitCnt", e.CopyWaitCount);
        e.PasteWaitCount = ini.GetInt(SecEtc, "PasteWaitCnt", e.PasteWaitCount);

        var p = s.Popup;
        p.HoldSelect = B(SecPopup, "HoldSelect", p.HoldSelect);
        p.HoldFolder = B(SecPopup, "HoldFolder", p.HoldFolder);
        p.CornerPopup = ini.GetInt(SecPopup, "CornerPopup", p.CornerPopup);
        p.CornerPopupTime = ini.GetInt(SecPopup, "CornerPopupTime", p.CornerPopupTime);
        p.CornerPopupPix = ini.GetInt(SecPopup, "CornerPopupPix", p.CornerPopupPix);
        p.PopupKeyDoubleClick = ini.GetInt(SecPopup, "PopupKeyDC", p.PopupKeyDoubleClick);
        p.PopupKey = (uint)ini.GetInt(SecPopup, "PopupKey", (int)p.PopupKey);
        p.PopupKeyMod = (HotKeyModifiers)ini.GetInt(SecPopup, "PopupKeyM", (int)p.PopupKeyMod);
        p.DoubleClickPopupTime = ini.GetInt(SecPopup, "DCPopupKeyTime", p.DoubleClickPopupTime);
        p.FifoKeyDoubleClick = ini.GetInt(SecPopup, "FifoKeyDC", p.FifoKeyDoubleClick);
        p.FifoKey = (uint)ini.GetInt(SecPopup, "FifoKey", (int)p.FifoKey);
        p.FifoKeyMod = (HotKeyModifiers)ini.GetInt(SecPopup, "FifoKeyM", (int)p.FifoKeyMod);
        p.DoubleClickFifoTime = ini.GetInt(SecPopup, "DCFifoKeyTime", p.DoubleClickFifoTime);
        p.Position = (PopupPosition)ini.GetInt(SecPopup, "PopupPos", (int)p.Position);
        p.CaretOffsetX = ini.GetInt(SecPopup, "CaretHoseiX", p.CaretOffsetX);
        p.CaretOffsetY = ini.GetInt(SecPopup, "CaretHoseiY", p.CaretOffsetY);
        p.ReviseOutOfDesktop = B(SecPopup, "ReviseOutOfDesktop", p.ReviseOutOfDesktop);
        p.TypeToFilter = B(SecPopup, "TypeToFilter", p.TypeToFilter);
        p.QuickEnter = B(SecPopup, "QuickEnter", p.QuickEnter);
        p.QuickTime = ini.GetInt(SecPopup, "QuickTime", p.QuickTime);
        p.QuickIgnoreCase = B(SecPopup, "QuickChar", p.QuickIgnoreCase);
        p.AutoImeOff = B(SecPopup, "AutoImeOff", p.AutoImeOff);
        p.SingleExpand = B(SecPopup, "SingleExpand", p.SingleExpand);

        var f = s.Stock;
        f.FifoMode = ini.GetInt(SecFifo, "FifoSW", f.FifoMode);
        f.CopySound = B(SecFifo, "CopySound", f.CopySound);
        f.PasteSound = B(SecFifo, "PasteSound", f.PasteSound);
        f.WaveFile = ini.GetString(SecFifo, "WaveName", f.WaveFile);
        f.OffClear = B(SecFifo, "OffClear", f.OffClear);
        f.NoClear = B(SecFifo, "NoClear", f.NoClear);
        f.AllClearOff = B(SecFifo, "AllClearOff", f.AllClearOff);
        f.Duplication = B(SecFifo, "Duplication", f.Duplication);

        var v = s.Visual;
        v.Transparent = B(SecVisual, "TransparentSW", v.Transparent);
        v.Semitransparent = ini.GetInt(SecVisual, "Semitransparent", v.Semitransparent);
        v.FontName = ini.GetString(SecVisual, "FontName", v.FontName);
        if (v.FontName == "ＭＳ Ｐゴシック")
        {
            v.FontName = "Yu Gothic UI"; // 旧既定値は新既定へ
        }

        v.FontSize = ini.GetInt(SecVisual, "FontSize", v.FontSize);
        v.ResourceName = ini.GetString(SecVisual, "ResourceName", v.ResourceName);
        v.BorderColor = ini.GetInt(SecVisual, "BorderColor", v.BorderColor);
        v.BackColor = ini.GetInt(SecVisual, "BackColor", v.BackColor);
        v.TextColor = ini.GetInt(SecVisual, "TextColor", v.TextColor);
        v.ResetTree = B(SecVisual, "ResetTree", v.ResetTree);
        v.Scrollbar = ini.GetInt(SecVisual, "Scrollbar", v.Scrollbar);
        v.ToolTip = ini.GetInt(SecVisual, "ToolTip", v.ToolTip);

        var k = s.Keys;
        k.Default = ReadKey(ini, "", k.Default, isDefault: true);
        k.HistoryLimit = ini.GetInt(SecKey, "HistoryLimit", k.HistoryLimit);
        int n = ini.GetInt(SecKey, "KeySetCount", 0);
        for (int i = 0; i < n; i++)
        {
            var a = new AppKeySetting
            {
                Title = ini.GetString(SecKey, $"KeySetTitle_{i}", ""),
                Match = (TitleMatch)ini.GetInt(SecKey, $"KeySetMatch_{i}", 0),
                HistoryLimit = ini.GetInt(SecKey, $"HistoryLimit_{i}", -1),
            };
            a.Key = ReadKey(ini, $"_{i}", a.Key, isDefault: false);
            k.AppKeys.Add(a);
        }

        s.DataFile = ini.GetString(SecEnv, "DataFile", "");
        if (s.DataFile.Length == 0)
        {
            s.DataFile = Path.Combine(defaultDataDir, DuckDbDataStore.DefaultFileName);
        }
        else if (!IsAbsolute(s.DataFile) && defaultDataDir.Length > 0)
        {
            // 相対パスは ini のフォルダ基準 (I15)
            s.DataFile = Path.GetFullPath(Path.Combine(defaultDataDir, s.DataFile));
        }
        else if (!s.DataFile.EndsWith(".duckdb", StringComparison.OrdinalIgnoreCase))
        {
            // .c3d (や他ソフト形式) は DuckDB として開けないので移行元として覚え、データは Charu4.duckdb にする
            s.LegacyDataFile = s.DataFile;
            s.DataFile = Path.Combine(Path.GetDirectoryName(s.DataFile) is { Length: > 0 } d ? d : defaultDataDir,
                DuckDbDataStore.DefaultFileName);
        }
        s.MacroPlugin = ini.GetString(SecEnv, "MacroPlugin", s.MacroPlugin);
        s.SelectId = ini.GetInt(SecEnv, "SelectID", s.SelectId);
        s.TreeId = ini.GetInt(SecEnv, "TreeID", s.TreeId);
        s.RecNumber = ini.GetInt(SecEnv, "RecNumber", s.RecNumber);
        s.ToolTipTime = ini.GetInt(SecEnv, "ToolTipTime", s.ToolTipTime);
        s.ToolTipDelay = ini.GetInt(SecEnv, "ToolTipDelay", s.ToolTipDelay);
        s.Debug = B(SecEnv, "Debug", s.Debug);
        s.LogFileName = ini.GetString(SecEnv, "LogfileName", s.LogFileName);

        s.PopupWidth = ini.GetInt(SecWindow, "PopupSizeX", s.PopupWidth);
        s.PopupHeight = ini.GetInt(SecWindow, "PopupSizeY", s.PopupHeight);

        s.SearchKind = ini.GetInt(SecSearch, "SerchKind", s.SearchKind);
        s.SearchLogic = ini.GetInt(SecSearch, "SerchLogic", s.SearchLogic);
        s.SearchKey = ini.GetString(SecSearch, "SerchKey", s.SearchKey);

        s.MacroTemplates = ReadTemplates(ini, "Macro_", DefaultTemplates.Macro);
        s.DataMacroTemplates = ReadTemplates(ini, "DataMacro_", DefaultTemplates.DataMacro);
        return s;
    }

    private static CopyPasteKey ReadKey(IniFile ini, string suffix, CopyPasteKey def, bool isDefault)
    {
        var k = def.Clone();
        if (isDefault)
        {
            k.Method = (KeySendMethod)ini.GetInt(SecKey, "isMessage", (int)k.Method);
            k.PasteMod = (HotKeyModifiers)ini.GetInt(SecKey, "ModPaste", (int)k.PasteMod);
            k.PasteVk = (uint)ini.GetInt(SecKey, "VKPaste", (int)k.PasteVk);
            k.CopyMod = (HotKeyModifiers)ini.GetInt(SecKey, "ModCopy", (int)k.CopyMod);
            k.CopyVk = (uint)ini.GetInt(SecKey, "VkCopy", (int)k.CopyVk);
            k.CopyWait = ini.GetInt(SecKey, "CopyWait", k.CopyWait);
            k.PasteWait = ini.GetInt(SecKey, "PasteWait", k.PasteWait);
        }
        else
        {
            var codes = ini.GetString(SecKey, $"KeySetCode{suffix}", "").Split(',');
            if (codes.Length == 4 && codes.All(c => uint.TryParse(c.Trim(), out _)))
            {
                k.CopyMod = (HotKeyModifiers)uint.Parse(codes[0]);
                k.CopyVk = uint.Parse(codes[1]);
                k.PasteMod = (HotKeyModifiers)uint.Parse(codes[2]);
                k.PasteVk = uint.Parse(codes[3]);
            }
            k.CopyWait = ini.GetInt(SecKey, $"KeyCopyWait{suffix}", k.CopyWait);
            k.PasteWait = ini.GetInt(SecKey, $"KeyPasteWait{suffix}", k.PasteWait);
            k.Method = (KeySendMethod)ini.GetInt(SecKey, $"KeyMessage{suffix}", (int)k.Method);
        }
        k.CopyMessage = WindowsMessage.Parse(ini.GetString(SecKey, $"CopyMessage{suffix}", "301,0,0"), k.CopyMessage);
        k.PasteMessage = WindowsMessage.Parse(ini.GetString(SecKey, $"PasteMessage{suffix}", "302,0,0"), k.PasteMessage);
        return k;
    }

    private static List<MacroTemplate> ReadTemplates(IniFile ini, string prefix, IReadOnlyList<string> defaults)
    {
        var list = new List<MacroTemplate>();
        for (int i = 1; i <= 99; i++)
        {
            var raw = ini.Get(SecMacro, $"{prefix}{i:00}");
            if (string.IsNullOrEmpty(raw))
            {
                if (i <= defaults.Count)
                {
                    raw = defaults[i - 1];
                }
                else
                {
                    break;
                }
            }
            if (MacroTemplate.Parse(raw) is { } t)
            {
                list.Add(t);
            }
        }
        return list;
    }

    /// <summary>設定画面の編集用に複製する (キャンセル時に元へ影響しないように)。</summary>
    public Charu4Settings Clone()
    {
        var ini = new IniFile();
        WriteTo(ini);
        var c = FromIni(ini, IniDir ?? Path.GetDirectoryName(DataFile) ?? "");
        c.FilePath = FilePath;
        c.LegacyDataFile = LegacyDataFile;
        return c;
    }

    // ------------------------------------------------------------

    public void Save(string? path = null)
    {
        path ??= FilePath ?? throw new InvalidOperationException("保存先が未設定です");
        var ini = IniFile.Load(path);
        WriteTo(ini);
        ini.Save(path);
        FilePath = path;
    }

    public void WriteTo(IniFile ini)
    {
        static int I(bool b) => b ? 1 : 0;
        var e = Etc;
        ini.Set(SecEtc, "MulchUser", e.MultiUser);
        ini.Set(SecEtc, "ToClipBord", I(e.ToClipboard));
        ini.Set(SecEtc, "RecordImage", I(e.RecordImage));
        ini.Set(SecEtc, "SelectionByUIA", I(e.SelectionByUia));
        ini.Set(SecEtc, "FixToolTip", I(e.FixToolTip));
        ini.Set(SecEtc, "IconClickAct", e.IconClickAction);
        ini.Set(SecEtc, "WordBug", I(e.WordBug));
        ini.Set(SecEtc, "SelfDiagnosisTime", e.SelfDiagnosisTime);
        ini.Set(SecEtc, "ActiveTime", e.ActiveTime);
        ini.Set(SecEtc, "Minimization", I(e.Minimization));
        ini.Set(SecEtc, "DontSave", I(e.DontSave));
        ini.Set(SecEtc, "CopyWaitCnt", e.CopyWaitCount);
        ini.Set(SecEtc, "PasteWaitCnt", e.PasteWaitCount);

        var p = Popup;
        ini.Set(SecPopup, "HoldSelect", I(p.HoldSelect));
        ini.Set(SecPopup, "HoldFolder", I(p.HoldFolder));
        ini.Set(SecPopup, "CornerPopup", p.CornerPopup);
        ini.Set(SecPopup, "CornerPopupTime", p.CornerPopupTime);
        ini.Set(SecPopup, "CornerPopupPix", p.CornerPopupPix);
        ini.Set(SecPopup, "PopupKeyDC", p.PopupKeyDoubleClick);
        ini.Set(SecPopup, "PopupKey", (int)p.PopupKey);
        ini.Set(SecPopup, "PopupKeyM", (int)p.PopupKeyMod);
        ini.Set(SecPopup, "DCPopupKeyTime", p.DoubleClickPopupTime);
        ini.Set(SecPopup, "FifoKeyDC", p.FifoKeyDoubleClick);
        ini.Set(SecPopup, "FifoKey", (int)p.FifoKey);
        ini.Set(SecPopup, "FifoKeyM", (int)p.FifoKeyMod);
        ini.Set(SecPopup, "DCFifoKeyTime", p.DoubleClickFifoTime);
        ini.Set(SecPopup, "PopupPos", (int)p.Position);
        ini.Set(SecPopup, "CaretHoseiX", p.CaretOffsetX);
        ini.Set(SecPopup, "CaretHoseiY", p.CaretOffsetY);
        ini.Set(SecPopup, "ReviseOutOfDesktop", I(p.ReviseOutOfDesktop));
        ini.Set(SecPopup, "TypeToFilter", I(p.TypeToFilter));
        ini.Set(SecPopup, "QuickEnter", I(p.QuickEnter));
        ini.Set(SecPopup, "QuickTime", p.QuickTime);
        ini.Set(SecPopup, "QuickChar", I(p.QuickIgnoreCase));
        ini.Set(SecPopup, "AutoImeOff", I(p.AutoImeOff));
        ini.Set(SecPopup, "SingleExpand", I(p.SingleExpand));

        var f = Stock;
        ini.Set(SecFifo, "FifoSW", f.FifoMode);
        ini.Set(SecFifo, "CopySound", I(f.CopySound));
        ini.Set(SecFifo, "PasteSound", I(f.PasteSound));
        ini.Set(SecFifo, "WaveName", f.WaveFile);
        ini.Set(SecFifo, "OffClear", I(f.OffClear));
        ini.Set(SecFifo, "NoClear", I(f.NoClear));
        ini.Set(SecFifo, "AllClearOff", I(f.AllClearOff));
        ini.Set(SecFifo, "Duplication", I(f.Duplication));

        var v = Visual;
        ini.Set(SecVisual, "TransparentSW", I(v.Transparent));
        ini.Set(SecVisual, "Semitransparent", v.Semitransparent);
        ini.Set(SecVisual, "FontName", v.FontName);
        ini.Set(SecVisual, "FontSize", v.FontSize);
        ini.Set(SecVisual, "ResourceName", v.ResourceName);
        ini.Set(SecVisual, "BorderColor", v.BorderColor);
        ini.Set(SecVisual, "BackColor", v.BackColor);
        ini.Set(SecVisual, "TextColor", v.TextColor);
        ini.Set(SecVisual, "ResetTree", I(v.ResetTree));
        ini.Set(SecVisual, "Scrollbar", v.Scrollbar);
        ini.Set(SecVisual, "ToolTip", v.ToolTip);

        var k = Keys;
        var d = k.Default;
        ini.Set(SecKey, "isMessage", (int)d.Method);
        ini.Set(SecKey, "ModPaste", (int)d.PasteMod);
        ini.Set(SecKey, "VKPaste", (int)d.PasteVk);
        ini.Set(SecKey, "ModCopy", (int)d.CopyMod);
        ini.Set(SecKey, "VkCopy", (int)d.CopyVk);
        ini.Set(SecKey, "CopyWait", d.CopyWait);
        ini.Set(SecKey, "PasteWait", d.PasteWait);
        ini.Set(SecKey, "CopyMessage", d.CopyMessage.ToString());
        ini.Set(SecKey, "PasteMessage", d.PasteMessage.ToString());
        ini.Set(SecKey, "HistoryLimit", k.HistoryLimit);
        int old = ini.GetInt(SecKey, "KeySetCount", 0);
        for (int i = k.AppKeys.Count; i < old; i++)
        {
            foreach (var name in new[] { "KeySetTitle_", "KeySetMatch_", "KeySetCode_", "KeyCopyWait_", "KeyPasteWait_", "KeyMessage_", "CopyMessage_", "PasteMessage_", "HistoryLimit_" })
            {
                ini.RemoveKey(SecKey, name + i);
            }
        }

        ini.Set(SecKey, "KeySetCount", k.AppKeys.Count);
        for (int i = 0; i < k.AppKeys.Count; i++)
        {
            var a = k.AppKeys[i];
            ini.Set(SecKey, $"KeySetTitle_{i}", a.Title);
            ini.Set(SecKey, $"KeySetMatch_{i}", (int)a.Match);
            ini.Set(SecKey, $"KeySetCode_{i}", $"{(uint)a.Key.CopyMod},{a.Key.CopyVk},{(uint)a.Key.PasteMod},{a.Key.PasteVk}");
            ini.Set(SecKey, $"KeyCopyWait_{i}", a.Key.CopyWait);
            ini.Set(SecKey, $"KeyPasteWait_{i}", a.Key.PasteWait);
            ini.Set(SecKey, $"KeyMessage_{i}", (int)a.Key.Method);
            ini.Set(SecKey, $"CopyMessage_{i}", a.Key.CopyMessage.ToString());
            ini.Set(SecKey, $"PasteMessage_{i}", a.Key.PasteMessage.ToString());
            ini.Set(SecKey, $"HistoryLimit_{i}", a.HistoryLimit);
        }

        WriteEnv(ini);

        for (int i = 0; i < 99; i++)
        {
            ini.RemoveKey(SecMacro, $"Macro_{i + 1:00}");
            ini.RemoveKey(SecMacro, $"DataMacro_{i + 1:00}");
        }
        for (int i = 0; i < MacroTemplates.Count; i++)
        {
            ini.Set(SecMacro, $"Macro_{i + 1:00}", MacroTemplates[i].ToString());
        }

        for (int i = 0; i < DataMacroTemplates.Count; i++)
        {
            ini.Set(SecMacro, $"DataMacro_{i + 1:00}", DataMacroTemplates[i].ToString());
        }
    }

    /// <summary>環境情報 (データファイル・選択位置・ウィンドウサイズ・検索) のみ書き込み。</summary>
    public void WriteEnv(IniFile ini)
    {
        ini.Set(SecEnv, "DataFile", ToIniPath(DataFile));
        ini.Set(SecEnv, "MacroPlugin", MacroPlugin);
        ini.Set(SecEnv, "SelectID", SelectId);
        ini.Set(SecEnv, "TreeID", TreeId);
        ini.Set(SecEnv, "RecNumber", RecNumber);
        ini.Set(SecEnv, "ToolTipTime", ToolTipTime);
        ini.Set(SecEnv, "ToolTipDelay", ToolTipDelay);
        ini.Set(SecEnv, "Debug", Debug ? 1 : 0);
        ini.Set(SecEnv, "LogfileName", LogFileName);
        ini.Set(SecWindow, "PopupSizeX", PopupWidth);
        ini.Set(SecWindow, "PopupSizeY", PopupHeight);
        ini.Set(SecSearch, "SerchKind", SearchKind);
        ini.Set(SecSearch, "SerchLogic", SearchLogic);
        ini.Set(SecSearch, "SerchKey", SearchKey);
    }

    /// <summary>絶対パスか (テストを Windows 以外でも通すため、ドライブレター・UNC も絶対とみなす)。</summary>
    private static bool IsAbsolute(string path)
    {
        return Path.IsPathRooted(path) || path.Length >= 2 && path[1] == ':' || path.StartsWith(@"\\", StringComparison.Ordinal);
    }

    private string? IniDir => FilePath is null ? null : Path.GetDirectoryName(Path.GetFullPath(FilePath));

    /// <summary>ini のフォルダ以下のファイルは相対パスで書く (フォルダごと移動・コピーしても動くように)。それ以外は絶対パス。</summary>
    private string ToIniPath(string path)
    {
        if (IniDir is not { Length: > 0 } dir || path.Length == 0 || !Path.IsPathRooted(path))
        {
            return path;
        }
        var rel = Path.GetRelativePath(dir, path);
        if (Path.IsPathRooted(rel) || rel == ".." || rel.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            return path;
        }
        return rel;
    }

    public void SaveEnv()
    {
        if (FilePath is null)
        {
            return;
        }

        var ini = IniFile.Load(FilePath);
        WriteEnv(ini);
        ini.Save(FilePath);
    }

    /// <summary>
    /// 設定ファイルの場所を決める。
    /// exe と同じフォルダに Charu4.ini があればポータブル運用、無ければ %APPDATA%\Charu4。
    /// 新しい場所に ini が無く、旧 Charu3.ini (exe フォルダ or 指定フォルダ) があれば初期値として取り込む。
    /// </summary>
    public static Charu4Settings LoadOrCreate(string exeDir, string appDataDir, string? legacyDir = null)
    {
        string dir = File.Exists(Path.Combine(exeDir, IniFileName)) ? exeDir : appDataDir;
        string iniPath = Path.Combine(dir, IniFileName);
        if (File.Exists(iniPath))
        {
            return Load(iniPath, dir);
        }

        foreach (var cand in new[] { legacyDir, exeDir }.Where(x => x is not null).Select(x => Path.Combine(x!, LegacyIniFileName)))
        {
            if (!File.Exists(cand))
            {
                continue;
            }

            var s = FromIni(IniFile.Load(cand), dir);
            s.FilePath = iniPath;
            return s;
        }
        var fresh = FromIni(new IniFile(), dir);
        fresh.FilePath = iniPath;
        return fresh;
    }
}
