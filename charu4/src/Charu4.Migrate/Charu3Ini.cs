using Charu4.Core.Settings;

namespace Charu4.Migrate;

/// <summary>
/// Charu3.ini (cp932 可) の読み込み。セクション名・キー名は Charu3 のまま (PouupSetting などの綴りも元のとおり)。
/// 本体の設定は Charu4.toml なので、このツールだけで扱う。Charu4 で削った設定は読まない (警告は <see cref="Legacy"/>)。
/// </summary>
public static class Charu3Ini
{
    public const string FileName = "Charu3.ini";

    const string SecEnv = "Environment", SecWindow = "Windows",
        SecEtc = "EtcSetting", SecPopup = "PouupSetting", SecFifo = "FifoSetting",
        SecVisual = "VisualSetting", SecKey = "KeySetting", SecMacro = "MacroTemplate";

    public static Charu4Settings Read(IniFile ini, string defaultDataDir)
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
            s.DataFile = Path.Combine(defaultDataDir, Charu4.Core.Storage.DuckDbDataStore.DefaultFileName);
        }
        else if (!Path.IsPathRooted(s.DataFile) && !(s.DataFile.Length >= 2 && s.DataFile[1] == ':') && defaultDataDir.Length > 0)
        {
            // 相対パスは ini のフォルダ基準 (I15)
            s.DataFile = Path.GetFullPath(Path.Combine(defaultDataDir, s.DataFile));
        }
        s.MacroPlugin = ini.GetString(SecEnv, "MacroPlugin", s.MacroPlugin);
        s.SelectId = ini.GetInt(SecEnv, "SelectID", s.SelectId);
        s.TreeId = ini.GetInt(SecEnv, "TreeID", s.TreeId);
        s.ToolTipDelay = ini.GetInt(SecEnv, "ToolTipDelay", s.ToolTipDelay);
        s.Debug = B(SecEnv, "Debug", s.Debug);
        // Charu3 の既定のログ名 (charu3.log) は Charu4 の既定 (charu4.log) にする。変えていたものはそのまま
        var logFile = ini.GetString(SecEnv, "LogfileName", s.LogFileName);
        if (!logFile.Equals("charu3.log", StringComparison.OrdinalIgnoreCase))
        {
            s.LogFileName = logFile;
        }

        s.PopupWidth = ini.GetInt(SecWindow, "PopupSizeX", s.PopupWidth);
        s.PopupHeight = ini.GetInt(SecWindow, "PopupSizeY", s.PopupHeight);


        s.MacroTemplates = ReadTemplates(ini, "Macro_", Charu4.Core.Settings.DefaultTemplates.Macro);
        s.DataMacroTemplates = ReadTemplates(ini, "DataMacro_", Charu4.Core.Settings.DefaultTemplates.DataMacro);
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
}
