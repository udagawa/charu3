using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>
/// クリップボードの全形式 (テキスト・画像・ファイル一覧・HTML/RTF・アプリ独自形式など) の退避データ。
/// 貼り付けや $SEL の取得でクリップボードを使った後、元の内容に戻すために使う。
/// </summary>
internal sealed class ClipboardSnapshot
{
    /// <summary>退避する合計サイズの上限。超えたらテキストだけ退避する。</summary>
    public const long MaxBytes = 64L * 1024 * 1024;

    private const uint CF_TEXT = 1, CF_BITMAP = 2, CF_METAFILEPICT = 3, CF_OEMTEXT = 7, CF_PALETTE = 9,
        CF_ENHMETAFILE = 14, CF_OWNERDISPLAY = 0x80, CF_DSPBITMAP = 0x82, CF_DSPMETAFILEPICT = 0x83,
        CF_DSPENHMETAFILE = 0x8E, CF_PRIVATEFIRST = 0x200, CF_GDIOBJLAST = 0x3FF;

    private readonly List<(uint Format, byte[] Data)> _items = new();

    /// <summary>上限超過などで全形式を退避できなかったときのテキスト (null なら全形式を退避済み)。</summary>
    public string? TextOnly { get; private set; }

    /// <summary>
    /// 履歴に残すべきでない内容だった。印は中身なし (NULL) で置かれることがあり、形式としては退避できないので、別に覚えておいて付け直す。
    /// </summary>
    public bool Sensitive { get; init; }

    /// <summary>何も退避できなかった (所有者が応答しない、他のプロセスが開いたままなど)。元の内容が分からないので、復元しない。</summary>
    public bool Failed { get; private init; }

    /// <summary>退避したときのクリップボードの番号。変わっていなければ、書き換えていないので復元しない。</summary>
    internal uint Sequence { get; init; }

    /// <summary>退避したときまでに <see cref="ClipboardService"/> が書き込んだ回数。</summary>
    internal int Writes { get; init; }

    /// <summary>テキストだけの退避データ。</summary>
    public static ClipboardSnapshot FromText(string text, uint sequence, bool sensitive)
    {
        return new ClipboardSnapshot { TextOnly = text, Sequence = sequence, Sensitive = sensitive };
    }

    /// <summary>退避できなかったことを表す。</summary>
    public static ClipboardSnapshot Failure(uint sequence, int writes)
    {
        return new ClipboardSnapshot { Failed = true, Sequence = sequence, Writes = writes };
    }

    /// <summary>
    /// 退避しない形式: GDI ハンドル (CF_BITMAP 等。同じ画像の CF_DIB から Windows が再生成する)、
    /// プライベート/GDI オブジェクト範囲、CF_UNICODETEXT から自動生成される CF_TEXT / CF_OEMTEXT。
    /// </summary>
    private static bool Skip(uint f, bool hasUnicode)
    {
        return f is CF_BITMAP or CF_METAFILEPICT or CF_PALETTE or CF_OWNERDISPLAY or CF_DSPBITMAP or CF_DSPMETAFILEPICT or CF_DSPENHMETAFILE
            || (f >= CF_PRIVATEFIRST && f <= CF_GDIOBJLAST)
            || (hasUnicode && f is CF_TEXT or CF_OEMTEXT);
    }

    /// <summary>クリップボードを開いた状態で呼ぶ。上限を超えたときと、形式はあるのに 1 つも読めなかったときは false。</summary>
    internal bool Capture(long maxBytes = MaxBytes)
    {
        bool unread = false;
        bool hasUnicode = Native.IsClipboardFormatAvailable(Native.CF_UNICODETEXT);
        long total = 0;
        uint f = 0;
        while ((f = Native.EnumClipboardFormats(f)) != 0)
        {
            if (Skip(f, hasUnicode))
            {
                continue;
            }
            var h = Native.GetClipboardData(f);
            if (h == 0)
            {
                unread = true;
                continue; // 遅延レンダリングに失敗した形式などは諦める
            }
            byte[]? data;
            bool tooLarge = false;
            if (f == CF_ENHMETAFILE)
            {
                uint size = Native.GetEnhMetaFileBits(h, 0, null);
                // 確保する前に上限を確かめる
                tooLarge = size > maxBytes - total;
                data = size == 0 || tooLarge ? null : new byte[size];
                if (data is not null && Native.GetEnhMetaFileBits(h, size, data) != size)
                {
                    data = null;
                }
            }
            else
            {
                data = ReadGlobal(h, maxBytes - total, out tooLarge);
            }
            if (data is not null)
            {
                total += data.Length;
            }
            if (tooLarge)
            {
                _items.Clear();
                return false;
            }
            if (data is not null)
            {
                _items.Add((f, data));
            }
        }
        return _items.Count > 0 || !unread;
    }

    /// <summary>HGLOBAL の中身をコピー。remaining を超える場合は tooLarge=true で null。</summary>
    private static byte[]? ReadGlobal(nint h, long remaining, out bool tooLarge)
    {
        tooLarge = false;
        long size = (long)Native.GlobalSize(h);
        if (size <= 0)
        {
            return null;
        }
        if (size > remaining)
        {
            tooLarge = true;
            return null;
        }
        var p = Native.GlobalLock(h);
        if (p == 0)
        {
            return null;
        }
        try
        {
            var buf = new byte[size];
            Marshal.Copy(p, buf, 0, (int)size);
            return buf;
        }
        finally
        {
            Native.GlobalUnlock(h);
        }
    }

    /// <summary>クリップボードを開いた状態で呼ぶ。EmptyClipboard してから全形式を書き戻す。1 つも戻せなければ false。</summary>
    internal bool Restore()
    {
        if (!Native.EmptyClipboard())
        {
            return false;
        }
        int restored = 0;
        foreach (var (f, data) in _items)
        {
            if (f == CF_ENHMETAFILE)
            {
                var hemf = Native.SetEnhMetaFileBits((uint)data.Length, data);
                if (hemf != 0 && Native.SetClipboardData(f, hemf) == 0)
                {
                    Native.DeleteEnhMetaFile(hemf);
                }
                else if (hemf != 0)
                {
                    restored++;
                }
                continue;
            }
            var h = Native.GlobalAlloc(Native.GMEM_MOVEABLE, (nuint)data.Length);
            if (h == 0)
            {
                continue;
            }
            var p = Native.GlobalLock(h);
            if (p == 0)
            {
                Native.GlobalFree(h);
                continue;
            }
            Marshal.Copy(data, 0, p, data.Length);
            Native.GlobalUnlock(h);
            if (Native.SetClipboardData(f, h) == 0)
            {
                Native.GlobalFree(h);
            }
            else
            {
                restored++;
            }
        }
        return restored > 0 || _items.Count == 0;
    }
}
