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
public enum KeySendMethod { Event = 0, Charu2Pro = 1, Message = 2 }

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
    public int MultiUser { get; set; } = 1;
    /// <summary>貼り付けた文字列をクリップボードに残す。false なら貼り付け前の内容 (全形式) に戻す。</summary>
    public bool ToClipboard { get; set; }
    /// <summary>コピーした画像も履歴に記録する (I7)。</summary>
    public bool RecordImage { get; set; } = true;
    /// <summary>選択文字列 ($SEL) を UI Automation で取得する。取得できなければコピーキー (I6)。</summary>
    public bool SelectionByUia { get; set; } = true;
    public bool FixToolTip { get; set; }
    public int IconClickAction { get; set; }
    public bool WordBug { get; set; }
    public int SelfDiagnosisTime { get; set; } = 10000;
    public int ActiveTime { get; set; } = 400;
    public bool Minimization { get; set; } = true;
    public bool DontSave { get; set; }
    public int CopyWaitCount { get; set; } = 5;
    public int PasteWaitCount { get; set; } = 10;
}

public sealed class PopupSettings
{
    public bool HoldSelect { get; set; } = true;
    public bool HoldFolder { get; set; } = true;
    /// <summary>画面端ポップアップ (bit1:有効 0x02左上 0x04右上 0x08左下 0x10右下)。</summary>
    public int CornerPopup { get; set; }
    public int CornerPopupTime { get; set; } = 400;
    public int CornerPopupPix { get; set; } = 2;
    /// <summary>修飾キー 2 度押しでポップアップ (0:無効 1:Shift 2:Ctrl 3:Alt)。</summary>
    public int PopupKeyDoubleClick { get; set; }
    public uint PopupKey { get; set; } = 88;   // 'X'
    public HotKeyModifiers PopupKeyMod { get; set; } = HotKeyModifiers.Alt;
    public int DoubleClickPopupTime { get; set; } = 250;
    public int FifoKeyDoubleClick { get; set; }
    public uint FifoKey { get; set; } = 29;    // VK_NONCONVERT (無変換)
    public HotKeyModifiers FifoKeyMod { get; set; } = HotKeyModifiers.Control;
    public int DoubleClickFifoTime { get; set; } = 250;
    public PopupPosition Position { get; set; } = PopupPosition.Caret;
    public int CaretOffsetX { get; set; } = -20;
    public int CaretOffsetY { get; set; }
    public bool ReviseOutOfDesktop { get; set; } = true;
    /// <summary>文字を入力したらその場で絞り込む (I8)。false なら旧来のクイックアクセス (先頭文字でジャンプ)。</summary>
    public bool TypeToFilter { get; set; } = true;
    public bool QuickEnter { get; set; }
    public bool QuickIgnoreCase { get; set; }
    public int QuickTime { get; set; } = 400;
    public bool AutoImeOff { get; set; }
    public bool SingleExpand { get; set; }
}

public sealed class StockSettings
{
    /// <summary>0:そのまま 1:FIFO(先入れ先出し) 2:LIFO(後入れ先出し)。</summary>
    public int FifoMode { get; set; } = 1;
    public bool CopySound { get; set; } = true;
    public bool PasteSound { get; set; }
    public string WaveFile { get; set; } = "pu.wav";
    public bool OffClear { get; set; }
    public bool NoClear { get; set; } = true;
    public bool AllClearOff { get; set; } = true;
    public bool Duplication { get; set; } = true;
}

public sealed class VisualSettings
{
    public bool Transparent { get; set; }
    public int Semitransparent { get; set; } = 50;
    public string FontName { get; set; } = "Yu Gothic UI";
    /// <summary>1/10 ポイント (100 = 10pt)。</summary>
    public int FontSize { get; set; } = 100;
    public string ResourceName { get; set; } = "標準リソース";
    /// <summary>0xRRGGBB。</summary>
    public int BorderColor { get; set; } = 0xff9900;
    public int BackColor { get; set; } = 0xffffe0;
    public int TextColor { get; set; } = 0x663300;
    public bool ResetTree { get; set; } = true;
    public int Scrollbar { get; set; } = 3;
    /// <summary>ツールチップの表示内容 (0:本文 1:タイトル+本文 ...)。</summary>
    public int ToolTip { get; set; }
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
