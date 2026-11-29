using Charu4.Core.Macro;
using Charu4.Core.Storage;

namespace Charu4.Core.Settings;

/// <summary>
/// 全設定 (旧 CInit)。Charu4.ini (UTF-8) に保存する。書式は Charu4 独自で、Charu3.ini は移行ツールで変換する。
/// </summary>
public sealed class Charu4Settings
{
    public const string IniFileName = "Charu4.ini";
    public const string BuiltinMacroName = "Charu3Data1.0";

    const string SecGeneral = "General", SecData = "Data", SecPopup = "Popup", SecStock = "Stock",
        SecVisual = "Visual", SecKeys = "Keys", SecTemplates = "Templates";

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
        e.ToClipboard = B(SecGeneral, "ToClipboard", e.ToClipboard);
        e.RecordImage = B(SecGeneral, "RecordImage", e.RecordImage);
        e.SelectionByUia = B(SecGeneral, "SelectionByUIA", e.SelectionByUia);
        e.IconClickAction = ini.GetInt(SecGeneral, "TrayClick", e.IconClickAction);
        e.ActiveTime = ini.GetInt(SecGeneral, "StockWatchMs", e.ActiveTime);
        e.DontSave = B(SecGeneral, "DontSave", e.DontSave);
        s.Debug = B(SecGeneral, "Debug", s.Debug);
        s.LogFileName = ini.GetString(SecGeneral, "LogFile", s.LogFileName);

        s.DataFile = ini.GetString(SecData, "DataFile", "");
        if (s.DataFile.Length == 0)
        {
            s.DataFile = Path.Combine(defaultDataDir, DuckDbDataStore.DefaultFileName);
        }
        else if (!IsAbsolute(s.DataFile) && defaultDataDir.Length > 0)
        {
            // 相対パスは ini のフォルダ基準 (I15)
            s.DataFile = Path.GetFullPath(Path.Combine(defaultDataDir, s.DataFile));
        }
        s.MacroPlugin = ini.GetString(SecData, "Macro", s.MacroPlugin);
        s.SelectId = ini.GetInt(SecData, "SelectId", s.SelectId);
        s.TreeId = ini.GetInt(SecData, "TreeId", s.TreeId);

        var p = s.Popup;
        (p.PopupKeyMod, p.PopupKey) = ReadHotKey(ini, SecPopup, "HotKey", p.PopupKeyMod, p.PopupKey);
        (p.FifoKeyMod, p.FifoKey) = ReadHotKey(ini, SecPopup, "StockKey", p.FifoKeyMod, p.FifoKey);
        p.Position = (PopupPosition)ini.GetInt(SecPopup, "Position", (int)p.Position);
        p.HoldSelect = B(SecPopup, "HoldSelect", p.HoldSelect);
        s.PopupWidth = ini.GetInt(SecPopup, "Width", s.PopupWidth);
        s.PopupHeight = ini.GetInt(SecPopup, "Height", s.PopupHeight);
        s.ToolTipDelay = ini.GetInt(SecPopup, "ToolTipDelay", s.ToolTipDelay);

        s.Stock.Duplication = B(SecStock, "SkipDuplicate", s.Stock.Duplication);

        var v = s.Visual;
        v.FontName = ini.GetString(SecVisual, "Font", v.FontName);
        v.FontSize = ini.GetInt(SecVisual, "FontSize", v.FontSize);
        v.BorderColor = ReadColor(ini, "BorderColor", v.BorderColor);
        v.BackColor = ReadColor(ini, "BackColor", v.BackColor);
        v.TextColor = ReadColor(ini, "TextColor", v.TextColor);

        var k = s.Keys;
        k.Default = ReadKey(ini, SecKeys, k.Default);
        k.HistoryLimit = ini.GetInt(SecKeys, "HistoryLimit", k.HistoryLimit);
        for (int i = 1; ini.SectionNames.Any(n => n.Equals(AppSection(i), StringComparison.OrdinalIgnoreCase)); i++)
        {
            var sec = AppSection(i);
            var a = new AppKeySetting
            {
                Title = ini.GetString(sec, "Title", ""),
                Match = ParseMatch(ini.GetString(sec, "Match", "")),
                HistoryLimit = ini.GetInt(sec, "HistoryLimit", -1),
            };
            a.Key = ReadKey(ini, sec, a.Key);
            k.AppKeys.Add(a);
        }

        s.MacroTemplates = ReadTemplates(ini, "Macro", DefaultTemplates.Macro);
        s.DataMacroTemplates = ReadTemplates(ini, "DataMacro", DefaultTemplates.DataMacro);
        return s;
    }

    private static string AppSection(int i) => $"App{i}";

    private static readonly string[] MatchNames = { "Forward", "Backward", "Include", "Phrase" };

    private static TitleMatch ParseMatch(string s)
    {
        int i = Array.FindIndex(MatchNames, n => n.Equals(s.Trim(), StringComparison.OrdinalIgnoreCase));
        return i >= 0 ? (TitleMatch)i : TitleMatch.Include;
    }

    /// <summary>ホットキーは "Ctrl+Shift+F1" のような文字列で書く。空ならなし。</summary>
    private static (HotKeyModifiers, uint) ReadHotKey(IniFile ini, string sec, string key, HotKeyModifiers defMod, uint defVk)
    {
        var text = ini.Get(sec, key);
        if (text is null)
        {
            return (defMod, defVk);
        }
        var spec = HotKeySpec.Parse(text);
        return (spec.Modifiers, (uint)spec.Vk);
    }

    private static string HotKeyText(HotKeyModifiers mod, uint vk) => vk == 0 ? "" : new HotKeySpec(mod, (int)vk).ToString();

    /// <summary>色は "#RRGGBB"。</summary>
    private static int ReadColor(IniFile ini, string key, int def)
    {
        var t = ini.GetString(SecVisual, key, "").Trim().TrimStart('#');
        return t.Length == 6 && int.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out var c) ? c : def;
    }

    private static string ColorText(int c) => $"#{c & 0xffffff:X6}";

    private static CopyPasteKey ReadKey(IniFile ini, string sec, CopyPasteKey def)
    {
        var k = def.Clone();
        k.Method = ini.GetString(sec, "Method", "").Trim().Equals("Message", StringComparison.OrdinalIgnoreCase) ? KeySendMethod.Message : KeySendMethod.Event;
        (k.CopyMod, k.CopyVk) = ReadHotKey(ini, sec, "Copy", k.CopyMod, k.CopyVk);
        (k.PasteMod, k.PasteVk) = ReadHotKey(ini, sec, "Paste", k.PasteMod, k.PasteVk);
        k.CopyWait = ini.GetInt(sec, "CopyWait", k.CopyWait);
        k.PasteWait = ini.GetInt(sec, "PasteWait", k.PasteWait);
        k.CopyMessage = WindowsMessage.Parse(ini.GetString(sec, "CopyMessage", ""), k.CopyMessage);
        k.PasteMessage = WindowsMessage.Parse(ini.GetString(sec, "PasteMessage", ""), k.PasteMessage);
        return k;
    }

    private static void WriteKey(IniFile ini, string sec, CopyPasteKey k)
    {
        ini.Set(sec, "Method", k.Method == KeySendMethod.Message ? "Message" : "Key");
        ini.Set(sec, "Copy", HotKeyText(k.CopyMod, k.CopyVk));
        ini.Set(sec, "Paste", HotKeyText(k.PasteMod, k.PasteVk));
        ini.Set(sec, "CopyWait", k.CopyWait);
        ini.Set(sec, "PasteWait", k.PasteWait);
        ini.Set(sec, "CopyMessage", k.CopyMessage.ToString());
        ini.Set(sec, "PasteMessage", k.PasteMessage.ToString());
    }

    private static List<MacroTemplate> ReadTemplates(IniFile ini, string prefix, IReadOnlyList<string> defaults)
    {
        var list = new List<MacroTemplate>();
        for (int i = 1; i <= 99; i++)
        {
            var raw = ini.Get(SecTemplates, $"{prefix}{i:00}");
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
        ini.Set(SecGeneral, "ToClipboard", I(e.ToClipboard));
        ini.Set(SecGeneral, "RecordImage", I(e.RecordImage));
        ini.Set(SecGeneral, "SelectionByUIA", I(e.SelectionByUia));
        ini.Set(SecGeneral, "TrayClick", e.IconClickAction);
        ini.Set(SecGeneral, "StockWatchMs", e.ActiveTime);
        ini.Set(SecGeneral, "DontSave", I(e.DontSave));

        var p = Popup;
        ini.Set(SecPopup, "HotKey", HotKeyText(p.PopupKeyMod, p.PopupKey));
        ini.Set(SecPopup, "StockKey", HotKeyText(p.FifoKeyMod, p.FifoKey));
        ini.Set(SecPopup, "Position", (int)p.Position);
        ini.Set(SecPopup, "HoldSelect", I(p.HoldSelect));

        ini.Set(SecStock, "SkipDuplicate", I(Stock.Duplication));

        var v = Visual;
        ini.Set(SecVisual, "Font", v.FontName);
        ini.Set(SecVisual, "FontSize", v.FontSize);
        ini.Set(SecVisual, "BorderColor", ColorText(v.BorderColor));
        ini.Set(SecVisual, "BackColor", ColorText(v.BackColor));
        ini.Set(SecVisual, "TextColor", ColorText(v.TextColor));

        WriteKey(ini, SecKeys, Keys.Default);
        ini.Set(SecKeys, "HistoryLimit", Keys.HistoryLimit);
        foreach (var name in ini.SectionNames.Where(n => n.StartsWith("App", StringComparison.OrdinalIgnoreCase) && int.TryParse(n[3..], out _)))
        {
            ini.RemoveSection(name);
        }
        for (int i = 0; i < Keys.AppKeys.Count; i++)
        {
            var a = Keys.AppKeys[i];
            var sec = AppSection(i + 1);
            ini.Set(sec, "Title", a.Title);
            ini.Set(sec, "Match", MatchNames[Math.Clamp((int)a.Match, 0, MatchNames.Length - 1)]);
            WriteKey(ini, sec, a.Key);
            ini.Set(sec, "HistoryLimit", a.HistoryLimit);
        }

        WriteEnv(ini);

        ini.RemoveSection(SecTemplates);
        for (int i = 0; i < MacroTemplates.Count; i++)
        {
            ini.Set(SecTemplates, $"Macro{i + 1:00}", MacroTemplates[i].ToString());
        }
        for (int i = 0; i < DataMacroTemplates.Count; i++)
        {
            ini.Set(SecTemplates, $"DataMacro{i + 1:00}", DataMacroTemplates[i].ToString());
        }
    }

    /// <summary>実行中に変わる情報 (データファイル・選択位置・ポップアップの大きさなど) のみ書き込み。</summary>
    public void WriteEnv(IniFile ini)
    {
        ini.Set(SecGeneral, "Debug", Debug ? 1 : 0);
        ini.Set(SecGeneral, "LogFile", LogFileName);
        ini.Set(SecData, "DataFile", ToIniPath(DataFile));
        ini.Set(SecData, "Macro", MacroPlugin);
        ini.Set(SecData, "SelectId", SelectId);
        ini.Set(SecData, "TreeId", TreeId);
        ini.Set(SecPopup, "Width", PopupWidth);
        ini.Set(SecPopup, "Height", PopupHeight);
        ini.Set(SecPopup, "ToolTipDelay", ToolTipDelay);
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
