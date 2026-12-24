using Charu4.Core.Macro;
using Charu4.Core.Storage;

namespace Charu4.Core.Settings;

/// <summary>
/// 全設定 (旧 CInit)。Charu4.toml (UTF-8) に保存する。Charu3.ini は移行ツールで変換する。
/// 保存は読み込んだ文書の値を差し替えるだけなので、利用者が書いたコメントや並びは残る。値が変わらなければ書き込まない。
/// </summary>
public sealed class Charu4Settings
{
    public const string FileName = "Charu4.toml";
    public const string BuiltinMacroName = "Charu3Data1.0";

    const string SecGeneral = "general", SecData = "data", SecPopup = "popup", SecStock = "stock",
        SecVisual = "visual", SecKeys = "keys", SecApp = "app",
        SecTranslate = "translate", SecTranslateLanguage = "translate.language",
        SecMacroTemplate = "template.macro", SecDataMacroTemplate = "template.data_macro";

    public string? FilePath { get; set; }

    /// <summary>
    /// 読み込んだ設定ファイルの構文エラー (なければ null)。エラーがあるときは既定値で動き、設定ファイルは上書きしない。
    /// </summary>
    public string? LoadError { get; private set; }

    public EtcSettings Etc { get; set; } = new();
    public PopupSettings Popup { get; set; } = new();
    public StockSettings Stock { get; set; } = new();
    public VisualSettings Visual { get; set; } = new();
    public KeySettings Keys { get; set; } = new();
    public TranslateSettings Translate { get; set; } = new();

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

    public const string FormatVersionKey = "format_version";

    /// <summary>
    /// 書式の変換。Upgrades[v] は版 v の文書を版 v+1 に書き換える (読み込み時に古い版から順にかける)。
    /// キーの名前・型・意味を変えたり消したりするときは末尾に 1 段足す。既存の段は書き換えない。CLAUDE.md を参照。
    /// </summary>
    public static readonly IReadOnlyList<Action<TomlDoc>> Upgrades = new Action<TomlDoc>[]
    {
        _ => { }, // 0 → 1: format_version がなかった版。format_version を付けるだけ
    };

    /// <summary>設定ファイルの書式の版 (先頭の format_version)。= 変換の段数。</summary>
    public static int FormatVersion => Upgrades.Count;

    /// <summary>版 from の文書に、今の版 (steps の段数) まで 1 段ずつ変換をかける (1 → 2 → 3 → 4)。from が今の版以上なら何もしない。</summary>
    public static void ApplyUpgrades(TomlDoc doc, int from, IReadOnlyList<Action<TomlDoc>> steps)
    {
        for (int v = Math.Max(0, from); v < steps.Count; v++)
        {
            steps[v](doc);
        }
    }

    /// <summary>起動時に古い版から今の版へ書き直したときの、元の版 (書き直していなければ null)。</summary>
    public int? UpgradedFrom { get; private set; }

    /// <summary>設定ファイルがこの Charu4 より新しい版で書かれている (<see cref="LoadError"/> にも入る)。</summary>
    public bool IsNewerFormat { get; private set; }

    public static Charu4Settings Load(string path, string defaultDataDir)
    {
        var doc = TomlDoc.Load(path);
        string? error = doc.HasErrors ? string.Join("\n", doc.Errors) : null;
        int version = error is null ? Math.Max(0, doc.Root.GetInt(FormatVersionKey, 0)) : FormatVersion;
        if (version > FormatVersion)
        {
            // 新しい版の Charu4 が書いたファイル。読める項目は読むが、知らない変更を壊さないよう保存しない
            error = $"{FileName} の {FormatVersionKey} = {version} は、この Charu4 が扱える版 ({FormatVersion}) より新しいため、設定を保存しません";
        }
        else
        {
            ApplyUpgrades(doc, version, Upgrades);
        }

        var s = FromToml(doc.HasErrors ? new TomlDoc() : doc, defaultDataDir);
        s.LoadError = error;
        s.IsNewerFormat = version > FormatVersion;
        s.FilePath = path;
        if (error is null && version < FormatVersion)
        {
            s.SaveUpgraded(doc, version);
        }
        return s;
    }

    /// <summary>今の版に変換した設定を保存する。足りない項目は既定値で埋める。元のファイルは Charu4.toml.v{旧版}.bak に残す。</summary>
    private void SaveUpgraded(TomlDoc doc, int oldVersion)
    {
        if (!File.Exists(FilePath))
        {
            return; // ファイルがなければ書き直さない (新しく作るときは今の版で書かれる)
        }
        WriteTo(doc);
        try
        {
            File.Copy(FilePath!, $"{FilePath}.v{oldVersion}.bak", overwrite: true);
            doc.Save(FilePath!);
            UpgradedFrom = oldVersion;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 書けなくても読み込んだ設定で動く (次の保存で書き直す)
        }
    }

    public static Charu4Settings FromToml(TomlDoc doc, string defaultDataDir)
    {
        var s = new Charu4Settings();
        var empty = new TomlDoc().Root;
        TomlSection T(string name) => doc.Table(name) ?? empty;

        var g = T(SecGeneral);
        var e = s.Etc;
        e.ToClipboard = g.GetBool("to_clipboard", e.ToClipboard);
        e.RecordImage = g.GetBool("record_image", e.RecordImage);
        e.SelectionByUia = g.GetBool("selection_by_uia", e.SelectionByUia);
        e.IconClickAction = g.GetInt("tray_click", e.IconClickAction);
        e.ActiveTime = g.GetInt("stock_watch_ms", e.ActiveTime);
        e.DontSave = g.GetBool("dont_save", e.DontSave);
        s.Debug = g.GetBool("debug", s.Debug);
        s.LogFileName = g.GetString("log_file", s.LogFileName);

        var d = T(SecData);
        s.DataFile = d.GetString("data_file", "");
        if (s.DataFile.Length == 0)
        {
            s.DataFile = Path.Combine(defaultDataDir, DuckDbDataStore.DefaultFileName);
        }
        else if (!IsAbsolute(s.DataFile) && defaultDataDir.Length > 0)
        {
            // 相対パスは設定ファイルのフォルダ基準 (I15)
            s.DataFile = Path.GetFullPath(Path.Combine(defaultDataDir, s.DataFile));
        }
        s.MacroPlugin = d.GetString("macro", s.MacroPlugin);
        s.SelectId = d.GetInt("select_id", s.SelectId);
        s.TreeId = d.GetInt("tree_id", s.TreeId);

        var pp = T(SecPopup);
        var p = s.Popup;
        (p.PopupKeyMod, p.PopupKey) = ReadHotKey(pp, "hotkey", p.PopupKeyMod, p.PopupKey);
        (p.FifoKeyMod, p.FifoKey) = ReadHotKey(pp, "stock_key", p.FifoKeyMod, p.FifoKey);
        p.Position = (PopupPosition)pp.GetInt("position", (int)p.Position);
        p.HoldSelect = pp.GetBool("hold_select", p.HoldSelect);
        s.PopupWidth = pp.GetInt("width", s.PopupWidth);
        s.PopupHeight = pp.GetInt("height", s.PopupHeight);
        s.ToolTipDelay = pp.GetInt("tooltip_delay", s.ToolTipDelay);

        s.Stock.Duplication = T(SecStock).GetBool("skip_duplicate", s.Stock.Duplication);

        var vv = T(SecVisual);
        var v = s.Visual;
        v.FontName = vv.GetString("font", v.FontName);
        v.FontSize = vv.GetInt("font_size", v.FontSize);
        v.BorderColor = ReadColor(vv, "border_color", v.BorderColor);
        v.BackColor = ReadColor(vv, "back_color", v.BackColor);
        v.TextColor = ReadColor(vv, "text_color", v.TextColor);

        var kk = T(SecKeys);
        var k = s.Keys;
        k.Default = ReadKey(kk, k.Default);
        k.HistoryLimit = kk.GetInt("history_limit", k.HistoryLimit);
        foreach (var sec in doc.TableArray(SecApp))
        {
            var a = new AppKeySetting
            {
                Title = sec.GetString("title", ""),
                Match = ParseMatch(sec.GetString("match", "")),
                HistoryLimit = sec.GetInt("history_limit", -1),
            };
            a.Key = ReadKey(sec, a.Key);
            k.AppKeys.Add(a);
        }

        ReadTranslate(doc, s.Translate);

        s.MacroTemplates = ReadTemplates(doc, SecMacroTemplate, DefaultTemplates.Macro);
        s.DataMacroTemplates = ReadTemplates(doc, SecDataMacroTemplate, DefaultTemplates.DataMacro);
        return s;
    }

    private static readonly string[] MatchNames = { "Forward", "Backward", "Include", "Phrase" };

    private static TitleMatch ParseMatch(string s)
    {
        int i = Array.FindIndex(MatchNames, n => n.Equals(s.Trim(), StringComparison.OrdinalIgnoreCase));
        return i >= 0 ? (TitleMatch)i : TitleMatch.Include;
    }

    /// <summary>ホットキーは "Ctrl+Shift+F1" のような文字列で書く。空ならなし。</summary>
    private static (HotKeyModifiers, uint) ReadHotKey(TomlSection sec, string key, HotKeyModifiers defMod, uint defVk)
    {
        var text = sec.GetString(key);
        if (text is null)
        {
            return (defMod, defVk);
        }
        var spec = HotKeySpec.Parse(text);
        return (spec.Modifiers, (uint)spec.Vk);
    }

    private static string HotKeyText(HotKeyModifiers mod, uint vk) => vk == 0 ? "" : new HotKeySpec(mod, (int)vk).ToString();

    /// <summary>色は "#RRGGBB"。</summary>
    private static int ReadColor(TomlSection sec, string key, int def)
    {
        var t = sec.GetString(key, "").Trim().TrimStart('#');
        return t.Length == 6 && int.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out var c) ? c : def;
    }

    private static string ColorText(int c) => $"#{c & 0xffffff:X6}";

    private static CopyPasteKey ReadKey(TomlSection sec, CopyPasteKey def)
    {
        var k = def.Clone();
        k.Method = sec.GetString("method", "").Trim().Equals("Message", StringComparison.OrdinalIgnoreCase) ? KeySendMethod.Message : KeySendMethod.Event;
        (k.CopyMod, k.CopyVk) = ReadHotKey(sec, "copy", k.CopyMod, k.CopyVk);
        (k.PasteMod, k.PasteVk) = ReadHotKey(sec, "paste", k.PasteMod, k.PasteVk);
        k.CopyWait = sec.GetInt("copy_wait", k.CopyWait);
        k.PasteWait = sec.GetInt("paste_wait", k.PasteWait);
        k.CopyMessage = WindowsMessage.Parse(sec.GetString("copy_message", ""), k.CopyMessage);
        k.PasteMessage = WindowsMessage.Parse(sec.GetString("paste_message", ""), k.PasteMessage);
        return k;
    }

    private static void WriteKey(TomlSection sec, CopyPasteKey k)
    {
        sec.Set("method", k.Method == KeySendMethod.Message ? "Message" : "Key");
        sec.Set("copy", HotKeyText(k.CopyMod, k.CopyVk));
        sec.Set("paste", HotKeyText(k.PasteMod, k.PasteVk));
        sec.Set("copy_wait", k.CopyWait);
        sec.Set("paste_wait", k.PasteWait);
        sec.Set("copy_message", k.CopyMessage.ToString());
        sec.Set("paste_message", k.PasteMessage.ToString());
    }

    private static void ReadTranslate(TomlDoc doc, TranslateSettings t)
    {
        var sec = doc.Table(SecTranslate) ?? new TomlDoc().Root;
        t.Enabled = sec.GetBool("enabled", t.Enabled);
        t.Recent = Math.Clamp(sec.GetInt("recent", t.Recent), TranslateSettings.MinRecent, TranslateSettings.MaxRecent);
        t.MaxChars = Math.Max(sec.GetInt("max_chars", t.MaxChars), 0);
        t.Model = sec.GetString("model", t.Model);
        t.Timeout = Math.Clamp(sec.GetInt("timeout", t.Timeout), 1, 600);
        t.Command = sec.GetString("command", t.Command);
        var langs = doc.TableArray(SecTranslateLanguage)
            .Select(l => new TranslateLanguage(l.GetString("name", "").Trim(), l.GetString("key", "")))
            .Where(l => l.Name.Length > 0).ToList();
        // 1 つもなければ英語と OS の表示言語
        t.Languages = langs.Count > 0 ? TranslateSettings.AssignKeys(langs)
            : TranslateSettings.DefaultLanguages(System.Globalization.CultureInfo.CurrentUICulture);
    }

    private static void WriteTranslate(TomlDoc doc, TranslateSettings t)
    {
        var sec = doc.GetOrAddTable(SecTranslate);
        sec.Set("enabled", t.Enabled);
        sec.Set("recent", t.Recent);
        sec.Set("max_chars", t.MaxChars);
        sec.Set("model", t.Model);
        sec.Set("timeout", t.Timeout);
        sec.Set("command", t.Command);
        var langs = doc.SetTableArray(SecTranslateLanguage, t.Languages.Count, SecTranslate);
        for (int i = 0; i < t.Languages.Count; i++)
        {
            langs[i].Set("name", t.Languages[i].Name);
            langs[i].Set("key", t.Languages[i].Key);
        }
    }

    private static readonly string[] TargetNames = { "all", "data", "folder", "history" };

    /// <summary>[[template.macro]] などの配列。1 つもなければ既定のテンプレート。</summary>
    private static List<MacroTemplate> ReadTemplates(TomlDoc doc, string name, IReadOnlyList<string> defaults)
    {
        var secs = doc.TableArray(name);
        if (secs.Count == 0)
        {
            return defaults.Select(MacroTemplate.Parse).OfType<MacroTemplate>().ToList();
        }
        var list = new List<MacroTemplate>();
        foreach (var sec in secs)
        {
            int i = Array.FindIndex(TargetNames, n => n.Equals(sec.GetString("target", "").Trim(), StringComparison.OrdinalIgnoreCase));
            var text = sec.GetString("text", "").ReplaceLineEndings("\r\n");
            list.Add(new MacroTemplate(sec.GetString("name", ""), i >= 0 ? (MacroTemplateTarget)i : MacroTemplateTarget.All, text));
        }
        return list;
    }

    private static void WriteTemplates(TomlDoc doc, string name, List<MacroTemplate> list, params string[] after)
    {
        var secs = doc.SetTableArray(name, list.Count, after);
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            secs[i].Set("name", t.Name);
            secs[i].Set("target", TargetNames[Math.Clamp((int)t.Target, 0, TargetNames.Length - 1)]);
            secs[i].Set("text", t.Text);
        }
    }

    /// <summary>設定画面の編集用に複製する (キャンセル時に元へ影響しないように)。</summary>
    public Charu4Settings Clone()
    {
        var doc = new TomlDoc();
        WriteTo(doc);
        var c = FromToml(doc, SettingsDir ?? Path.GetDirectoryName(DataFile) ?? "");
        c.FilePath = FilePath;
        c.LoadError = LoadError;
        c.IsNewerFormat = IsNewerFormat;
        return c;
    }

    // ------------------------------------------------------------

    /// <summary>
    /// 保存する。設定ファイルを読み直して値を差し替え、変わったときだけ書き込む。
    /// 起動時の設定ファイルに構文エラーがあった、または今の設定ファイルに構文エラーがあるときは書き込まず false。
    /// </summary>
    public bool Save(string? path = null)
    {
        path ??= FilePath ?? throw new InvalidOperationException("保存先が未設定です");
        FilePath = path;
        return Update(path, WriteTo);
    }

    /// <summary>実行中に変わる情報 (データファイル・選択位置・ポップアップの大きさなど) だけ保存する。</summary>
    public bool SaveEnv() => FilePath is null || Update(FilePath, WriteEnv);

    private bool Update(string path, Action<TomlDoc> write)
    {
        if (LoadError is not null)
        {
            return false;
        }
        var doc = TomlDoc.Load(path);
        if (doc.HasErrors)
        {
            return false;
        }
        write(doc);
        if (doc.Changed || !File.Exists(path))
        {
            doc.Save(path);
        }
        return true;
    }

    public void WriteTo(TomlDoc doc)
    {
        // 新しく作るときの並び
        var g = doc.GetOrAddTable(SecGeneral);
        doc.GetOrAddTable(SecData);
        var p = doc.GetOrAddTable(SecPopup);
        var st = doc.GetOrAddTable(SecStock);
        var v = doc.GetOrAddTable(SecVisual);
        var k = doc.GetOrAddTable(SecKeys);

        var e = Etc;
        g.Set("to_clipboard", e.ToClipboard);
        g.Set("record_image", e.RecordImage);
        g.Set("selection_by_uia", e.SelectionByUia);
        g.Set("tray_click", e.IconClickAction);
        g.Set("stock_watch_ms", e.ActiveTime);
        g.Set("dont_save", e.DontSave);

        p.Set("hotkey", HotKeyText(Popup.PopupKeyMod, Popup.PopupKey));
        p.Set("stock_key", HotKeyText(Popup.FifoKeyMod, Popup.FifoKey));
        p.Set("position", (int)Popup.Position);
        p.Set("hold_select", Popup.HoldSelect);

        st.Set("skip_duplicate", Stock.Duplication);

        v.Set("font", Visual.FontName);
        v.Set("font_size", Visual.FontSize);
        v.Set("border_color", ColorText(Visual.BorderColor));
        v.Set("back_color", ColorText(Visual.BackColor));
        v.Set("text_color", ColorText(Visual.TextColor));

        WriteKey(k, Keys.Default);
        k.Set("history_limit", Keys.HistoryLimit);
        var apps = doc.SetTableArray(SecApp, Keys.AppKeys.Count, SecKeys);
        for (int i = 0; i < Keys.AppKeys.Count; i++)
        {
            var a = Keys.AppKeys[i];
            apps[i].Set("title", a.Title);
            apps[i].Set("match", MatchNames[Math.Clamp((int)a.Match, 0, MatchNames.Length - 1)]);
            WriteKey(apps[i], a.Key);
            apps[i].Set("history_limit", a.HistoryLimit);
        }

        WriteEnv(doc);

        WriteTranslate(doc, Translate);

        WriteTemplates(doc, SecMacroTemplate, MacroTemplates, SecApp, SecKeys);
        WriteTemplates(doc, SecDataMacroTemplate, DataMacroTemplates, SecMacroTemplate, SecApp, SecKeys);
    }

    /// <summary>実行中に変わる情報 (データファイル・選択位置・ポップアップの大きさなど) のみ書き込み。</summary>
    public void WriteEnv(TomlDoc doc)
    {
        doc.SetRoot(FormatVersionKey, FormatVersion);
        var g = doc.GetOrAddTable(SecGeneral);
        g.Set("debug", Debug);
        g.Set("log_file", LogFileName);
        var d = doc.GetOrAddTable(SecData);
        d.Set("data_file", ToSettingsPath(DataFile));
        d.Set("macro", MacroPlugin);
        d.Set("select_id", SelectId);
        d.Set("tree_id", TreeId);
        var p = doc.GetOrAddTable(SecPopup);
        p.Set("width", PopupWidth);
        p.Set("height", PopupHeight);
        p.Set("tooltip_delay", ToolTipDelay);
    }

    /// <summary>絶対パスか (テストを Windows 以外でも通すため、ドライブレター・UNC も絶対とみなす)。</summary>
    private static bool IsAbsolute(string path)
    {
        return Path.IsPathRooted(path) || path.Length >= 2 && path[1] == ':' || path.StartsWith(@"\\", StringComparison.Ordinal);
    }

    private string? SettingsDir => FilePath is null ? null : Path.GetDirectoryName(Path.GetFullPath(FilePath));

    /// <summary>設定ファイルのフォルダ以下のファイルは相対パスで書く (フォルダごと移動・コピーしても動くように)。それ以外は絶対パス。</summary>
    private string ToSettingsPath(string path)
    {
        if (SettingsDir is not { Length: > 0 } dir || path.Length == 0 || !Path.IsPathRooted(path))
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

    /// <summary>
    /// 設定ファイルの場所を決める。
    /// exe と同じフォルダに Charu4.toml があればポータブル運用、無ければ %APPDATA%\Charu4。
    /// Charu3.ini の取り込みは移行ツール (charu4-migrate.exe --ini) で行う。
    /// </summary>
    public static Charu4Settings LoadOrCreate(string exeDir, string appDataDir)
    {
        string dir = File.Exists(Path.Combine(exeDir, FileName)) ? exeDir : appDataDir;
        string path = Path.Combine(dir, FileName);
        if (File.Exists(path))
        {
            return Load(path, dir);
        }
        var fresh = FromToml(new TomlDoc(), dir);
        fresh.FilePath = path;
        return fresh;
    }
}
