using Charu4.Core.Storage;

namespace Charu4.Core.Settings;

/// <summary>RegisterHotKey の修飾キー (MOD_*)。</summary>
[Flags]
public enum HotKeyModifiers : uint
{
    None = 0, Alt = 1, Control = 2, Shift = 4, Win = 8,
}

/// <summary>ポップアップ出現位置 (旧 POPUP_POS_*)。</summary>
public enum PopupPosition { Caret = 0, Mouse = 1, LeftTop = 2, RightTop = 3, Center = 4, LeftBottom = 5, RightBottom = 6 }

/// <summary>ウィンドウタイトルの一致方法 (旧 MATCH_*)。</summary>
public enum TitleMatch { Forward = 0, Backward = 1, Include = 2, Phrase = 3 }

/// <summary>貼り付け・コピーの送り方。</summary>
public enum KeySendMethod { Event = 0, Message = 2 }

/// <summary>Windows メッセージ (方式 2 で使用)。</summary>
public record struct WindowsMessage(uint Msg, nuint WParam, nint LParam)
{
    public static WindowsMessage Parse(string s, WindowsMessage def)
    {
        var p = s.Split(',');
        if (p.Length != 3)
        {
            return def;
        }

        try
        {
            return new(Convert.ToUInt32(p[0].Trim(), 16), (nuint)Convert.ToUInt64(p[1].Trim(), 16), (nint)Convert.ToInt64(p[2].Trim(), 16));
        }
        catch { return def; }
    }
    public override readonly string ToString() => $"{Msg:x},{(ulong)WParam:x},{(long)LParam:x}";
}

/// <summary>コピー/貼り付けキー設定 (旧 COPYPASTE_KEY)。</summary>
public sealed class CopyPasteKey
{
    public KeySendMethod Method { get; set; } = KeySendMethod.Event;
    public HotKeyModifiers PasteMod { get; set; } = HotKeyModifiers.Control;
    public uint PasteVk { get; set; } = 'V';
    public HotKeyModifiers CopyMod { get; set; } = HotKeyModifiers.Control;
    public uint CopyVk { get; set; } = 'C';
    public WindowsMessage CopyMessage { get; set; } = new(0x301, 0, 0);   // WM_COPY
    public WindowsMessage PasteMessage { get; set; } = new(0x302, 0, 0);  // WM_PASTE
    public int CopyWait { get; set; } = 50;
    public int PasteWait { get; set; } = 50;

    public CopyPasteKey Clone() => (CopyPasteKey)MemberwiseClone();
}

/// <summary>アプリ別キー設定 (旧 CHANGE_KEY)。</summary>
public sealed class AppKeySetting
{
    public string Title { get; set; } = "";
    public TitleMatch Match { get; set; } = TitleMatch.Include;
    public CopyPasteKey Key { get; set; } = new() { CopyWait = 100, PasteWait = 100 };
    /// <summary>履歴に記録する最大サイズ (KB)。-1 で無制限。</summary>
    public int HistoryLimit { get; set; } = -1;

    public bool IsMatch(string windowTitle) => Match switch
    {
        TitleMatch.Forward => windowTitle.StartsWith(Title, StringComparison.Ordinal),
        TitleMatch.Backward => windowTitle.EndsWith(Title, StringComparison.Ordinal),
        TitleMatch.Include => windowTitle.Contains(Title, StringComparison.Ordinal),
        TitleMatch.Phrase => windowTitle == Title,
        _ => false,
    };

    public AppKeySetting Clone() => new() { Title = Title, Match = Match, Key = Key.Clone(), HistoryLimit = HistoryLimit };
}

/// <summary>マクロテンプレート (編集ダイアログの挿入メニュー)。</summary>
public sealed record MacroTemplate(string Name, MacroTemplateTarget Target, string Text)
{
    /// <summary>"名前@種別@本文" 形式 (旧 ini 形式) を解析。</summary>
    public static MacroTemplate? Parse(string s)
    {
        var p = s.Split('@', 3);
        if (p.Length != 3)
        {
            return null;
        }

        var target = p[1].Trim() switch
        {
            "D" => MacroTemplateTarget.Data,
            "F" => MacroTemplateTarget.Folder,
            "R" => MacroTemplateTarget.HistoryFolder,
            _ => MacroTemplateTarget.All,
        };
        return new(p[0], target, p[2]);
    }

    public override string ToString() => $"{Name}@{Target switch
    {
        MacroTemplateTarget.Data => "D",
        MacroTemplateTarget.Folder => "F",
        MacroTemplateTarget.HistoryFolder => "R",
        _ => "A",
    }}@{Text}";
}

public enum MacroTemplateTarget { All, Data, Folder, HistoryFolder }

public sealed class EtcSettings
{
    /// <summary>貼り付けた文字列をクリップボードに残す。false なら貼り付け前の内容 (全形式) に戻す。</summary>
    public bool ToClipboard { get; set; } = true;
    /// <summary>コピーした画像も履歴に記録する (I7)。</summary>
    public bool RecordImage { get; set; } = true;
    /// <summary>選択文字列 ($SEL) を UI Automation で取得する。取得できなければコピーキー (I6)。</summary>
    public bool SelectionByUia { get; set; } = true;
    public int IconClickAction { get; set; }
    public int ActiveTime { get; set; } = 400;
    public bool DontSave { get; set; }
}

public sealed class PopupSettings
{
    public bool HoldSelect { get; set; } = true;
    public uint PopupKey { get; set; } = 88;   // 'X'
    public HotKeyModifiers PopupKeyMod { get; set; } = HotKeyModifiers.Alt;
    // ストックモードのホットキーは既定でなし (0 は登録しない)。トレイメニューから切り替えられる。
    // Charu3 の既定は Ctrl+無変換 (無変換は日本語キーボードにしかない)
    public uint FifoKey { get; set; }
    public HotKeyModifiers FifoKeyMod { get; set; } = HotKeyModifiers.None;
    public PopupPosition Position { get; set; } = PopupPosition.Caret;
}

public sealed class StockSettings
{
    public bool Duplication { get; set; } = true;
}

public sealed class VisualSettings
{
    public string FontName { get; set; } = "Yu Gothic UI";
    /// <summary>1/10 ポイント (100 = 10pt)。</summary>
    public int FontSize { get; set; } = 100;
    /// <summary>0xRRGGBB。</summary>
    public int BorderColor { get; set; } = 0xff9900;
    public int BackColor { get; set; } = 0xffffe0;
    public int TextColor { get; set; } = 0x663300;
}

public sealed class KeySettings
{
    public int HistoryLimit { get; set; } = -1;
    public CopyPasteKey Default { get; set; } = new();
    public List<AppKeySetting> AppKeys { get; set; } = new();

    /// <summary>タイトルに一致する n 番目のアプリ別設定 (無ければ null)。</summary>
    public AppKeySetting? FindAppKey(string windowTitle, int nth = 0)
    {
        foreach (var k in AppKeys)
        {
            if (!k.IsMatch(windowTitle))
            {
                continue;
            }

            if (nth-- == 0)
            {
                return k;
            }
        }
        return null;
    }

    /// <summary>タイトルに一致するキー設定。無ければ既定。</summary>
    public CopyPasteKey Resolve(string windowTitle) => FindAppKey(windowTitle)?.Key ?? Default;

    /// <summary>タイトルに一致する全キー設定 (無ければ既定 1 件)。旧 getAppendKeyInit ループ相当。</summary>
    public IEnumerable<CopyPasteKey> ResolveAll(string windowTitle, CopyPasteKey fallback)
    {
        bool any = false;
        foreach (var k in AppKeys.Where(k => k.IsMatch(windowTitle))) { any = true; yield return k.Key; }
        if (!any)
        {
            yield return fallback;
        }
    }
}
