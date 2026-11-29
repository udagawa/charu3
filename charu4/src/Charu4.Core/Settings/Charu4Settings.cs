using Charu4.Core.Storage;

namespace Charu4.Core.Settings;

/// <summary>
/// 全設定 (旧 CInit)。セクション/キー名は Charu3.ini と互換。
/// </summary>
public sealed class Charu4Settings
{
    public const string IniFileName = "Charu4.ini";
    public const string BuiltinMacroName = "Charu3Data1.0";

    const string SecEnv = "Environment", SecWindow = "Windows",
        SecEtc = "EtcSetting", SecPopup = "PouupSetting", SecFifo = "FifoSetting",
        SecVisual = "VisualSetting", SecKey = "KeySetting", SecMacro = "MacroTemplate";

    public string? FilePath { get; set; }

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
    public int ToolTipDelay { get; set; } = 300;
    public bool Debug { get; set; }
    public string LogFileName { get; set; } = "charu4.log";

    // ウィンドウ
    public int PopupWidth { get; set; } = 250;
    public int PopupHeight { get; set; } = 350;

    public List<MacroTemplate> MacroTemplates { get; set; } = new();
    public List<MacroTemplate> DataMacroTemplates { get; set; } = new();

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
        e.ToClipboard = B(SecEtc, "ToClipBord", e.ToClipboard);
        e.RecordImage = B(SecEtc, "RecordImage", e.RecordImage);
        e.SelectionByUia = B(SecEtc, "SelectionByUIA", e.SelectionByUia);
        e.IconClickAction = ini.GetInt(SecEtc, "IconClickAct", e.IconClickAction);
        e.ActiveTime = ini.GetInt(SecEtc, "ActiveTime", e.ActiveTime);
        e.DontSave = B(SecEtc, "DontSave", e.DontSave);

        var p = s.Popup;
        p.HoldSelect = B(SecPopup, "HoldSelect", p.HoldSelect);
        p.PopupKey = (uint)ini.GetInt(SecPopup, "PopupKey", (int)p.PopupKey);
        p.PopupKeyMod = (HotKeyModifiers)ini.GetInt(SecPopup, "PopupKeyM", (int)p.PopupKeyMod);
        p.FifoKey = (uint)ini.GetInt(SecPopup, "FifoKey", (int)p.FifoKey);
        p.FifoKeyMod = (HotKeyModifiers)ini.GetInt(SecPopup, "FifoKeyM", (int)p.FifoKeyMod);
        p.Position = (PopupPosition)ini.GetInt(SecPopup, "PopupPos", (int)p.Position);

        var f = s.Stock;
        f.Duplication = B(SecFifo, "Duplication", f.Duplication);

        var v = s.Visual;
        v.FontName = ini.GetString(SecVisual, "FontName", v.FontName);
        if (v.FontName == "ＭＳ Ｐゴシック")
        {
            v.FontName = "Yu Gothic UI"; // 旧既定値は新既定へ
        }

        v.FontSize = ini.GetInt(SecVisual, "FontSize", v.FontSize);
        v.BorderColor = ini.GetInt(SecVisual, "BorderColor", v.BorderColor);
        v.BackColor = ini.GetInt(SecVisual, "BackColor", v.BackColor);
        v.TextColor = ini.GetInt(SecVisual, "TextColor", v.TextColor);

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
        s.MacroPlugin = ini.GetString(SecEnv, "MacroPlugin", s.MacroPlugin);
        s.SelectId = ini.GetInt(SecEnv, "SelectID", s.SelectId);
        s.TreeId = ini.GetInt(SecEnv, "TreeID", s.TreeId);
        s.ToolTipDelay = ini.GetInt(SecEnv, "ToolTipDelay", s.ToolTipDelay);
        s.Debug = B(SecEnv, "Debug", s.Debug);
        s.LogFileName = ini.GetString(SecEnv, "LogfileName", s.LogFileName);

        s.PopupWidth = ini.GetInt(SecWindow, "PopupSizeX", s.PopupWidth);
        s.PopupHeight = ini.GetInt(SecWindow, "PopupSizeY", s.PopupHeight);


        s.MacroTemplates = ReadTemplates(ini, "Macro_", DefaultTemplates.Macro);
        s.DataMacroTemplates = ReadTemplates(ini, "DataMacro_", DefaultTemplates.DataMacro);
        return s;
    }

    private static CopyPasteKey ReadKey(IniFile ini, string suffix, CopyPasteKey def, bool isDefault)
    {
        var k = def.Clone();
        if (isDefault)
        {
            k.Method = ToMethod(ini.GetInt(SecKey, "isMessage", (int)k.Method));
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
            k.Method = ToMethod(ini.GetInt(SecKey, $"KeyMessage{suffix}", (int)k.Method));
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

    /// <summary>送信方法。廃止した Charu2Pro 互換 (1) はキー送信として扱う。</summary>
    private static KeySendMethod ToMethod(int v) => v == (int)KeySendMethod.Message ? KeySendMethod.Message : KeySendMethod.Event;

    /// <summary>設定画面の編集用に複製する (キャンセル時に元へ影響しないように)。</summary>
    public Charu4Settings Clone()
    {
        var ini = new IniFile();
        WriteTo(ini);
        var c = FromIni(ini, IniDir ?? Path.GetDirectoryName(DataFile) ?? "");
        c.FilePath = FilePath;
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
        ini.Set(SecEtc, "ToClipBord", I(e.ToClipboard));
        ini.Set(SecEtc, "RecordImage", I(e.RecordImage));
        ini.Set(SecEtc, "SelectionByUIA", I(e.SelectionByUia));
        ini.Set(SecEtc, "IconClickAct", e.IconClickAction);
        ini.Set(SecEtc, "ActiveTime", e.ActiveTime);
        ini.Set(SecEtc, "DontSave", I(e.DontSave));

        var p = Popup;
        ini.Set(SecPopup, "HoldSelect", I(p.HoldSelect));
        ini.Set(SecPopup, "PopupKey", (int)p.PopupKey);
        ini.Set(SecPopup, "PopupKeyM", (int)p.PopupKeyMod);
        ini.Set(SecPopup, "FifoKey", (int)p.FifoKey);
        ini.Set(SecPopup, "FifoKeyM", (int)p.FifoKeyMod);
        ini.Set(SecPopup, "PopupPos", (int)p.Position);

        var f = Stock;
        ini.Set(SecFifo, "Duplication", I(f.Duplication));

        var v = Visual;
        ini.Set(SecVisual, "FontName", v.FontName);
        ini.Set(SecVisual, "FontSize", v.FontSize);
        ini.Set(SecVisual, "BorderColor", v.BorderColor);
        ini.Set(SecVisual, "BackColor", v.BackColor);
        ini.Set(SecVisual, "TextColor", v.TextColor);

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
        ini.Set(SecEnv, "ToolTipDelay", ToolTipDelay);
        ini.Set(SecEnv, "Debug", Debug ? 1 : 0);
        ini.Set(SecEnv, "LogfileName", LogFileName);
        ini.Set(SecWindow, "PopupSizeX", PopupWidth);
        ini.Set(SecWindow, "PopupSizeY", PopupHeight);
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
    /// Charu3.ini の取り込みは移行ツール (charu4-migrate.exe --ini) で行う。
    /// </summary>
    public static Charu4Settings LoadOrCreate(string exeDir, string appDataDir)
    {
        string dir = File.Exists(Path.Combine(exeDir, IniFileName)) ? exeDir : appDataDir;
        string iniPath = Path.Combine(dir, IniFileName);
        if (File.Exists(iniPath))
        {
            return Load(iniPath, dir);
        }
        var fresh = FromIni(new IniFile(), dir);
        fresh.FilePath = iniPath;
        return fresh;
    }
}
