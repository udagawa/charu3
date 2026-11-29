namespace Charu4.Core.Plugins.Macro;

/// <summary>
/// convText の漢字コード変換 (旧 PsTxCvtL の SJIS/EUC/JIS 変換をバイト単位で再現)。
/// </summary>
internal static class JisCodeConverter
{
    /// <summary>JIS 出力の種類。</summary>
    public enum JisStyle
    {
        /// <summary>ESC $ B / ESC ( B (半角カナは ESC ( I)。</summary>
        Escape,

        /// <summary>漢字開始 0x07 / 漢字終了 0x08 で囲む方式。</summary>
        BelBs,
    }

    private static bool IsSjisLead(byte b) => (b >= 0x81 && b <= 0x9F) || (b >= 0xE0 && b <= 0xFC);

    private static bool IsSjisTrail(byte b) => (b >= 0x40 && b <= 0x7E) || (b >= 0x80 && b <= 0xFC);

    private static bool IsHankana(byte b) => b >= 0xA1 && b <= 0xDF;

    /// <summary>SJIS の 2 バイトを JIS (0x2121-0x7E7E) にする。</summary>
    private static (byte Hi, byte Lo) SjisToJisPair(byte hi, byte lo)
    {
        int h = hi;
        int l = lo;
        h = (h - (h <= 0x9F ? 0x71 : 0xB1)) * 2 + 1;
        if (l > 0x7F)
        {
            l--;
        }
        if (l >= 0x9E)
        {
            l -= 0x7D;
            h++;
        }
        else
        {
            l -= 0x1F;
        }
        return ((byte)h, (byte)l);
    }

    /// <summary>JIS (0x2121-0x7E7E) を SJIS にする。</summary>
    private static (byte Hi, byte Lo) JisToSjisPair(byte hi, byte lo)
    {
        int h = hi;
        int l = lo;
        l += (h & 1) != 0 ? 0x1F : 0x7D;
        if (l >= 0x7F)
        {
            l++;
        }
        h = ((h - 0x21) >> 1) + 0x81;
        if (h > 0x9F)
        {
            h += 0x40;
        }
        return ((byte)h, (byte)l);
    }

    public static byte[] SjisToEuc(byte[] src)
    {
        var dst = new List<byte>(src.Length * 2);
        for (var i = 0; i < src.Length; i++)
        {
            var b = src[i];
            if (IsSjisLead(b) && i + 1 < src.Length && IsSjisTrail(src[i + 1]))
            {
                var (h, l) = SjisToJisPair(b, src[i + 1]);
                dst.Add((byte)(h | 0x80));
                dst.Add((byte)(l | 0x80));
                i++;
            }
            else if (IsHankana(b))
            {
                dst.Add(0x8E);
                dst.Add(b);
            }
            else
            {
                dst.Add(b);
            }
        }
        return dst.ToArray();
    }

    public static byte[] EucToSjis(byte[] src)
    {
        var dst = new List<byte>(src.Length);
        for (var i = 0; i < src.Length; i++)
        {
            var b = src[i];
            if (b >= 0x81 && i + 1 < src.Length)
            {
                var b2 = src[i + 1];
                i++;
                if (b == 0x8E)
                {
                    dst.Add(b2);
                }
                else
                {
                    var (h, l) = JisToSjisPair((byte)(b & 0x7F), (byte)(b2 & 0x7F));
                    dst.Add(h);
                    dst.Add(l);
                }
            }
            else
            {
                dst.Add(b);
            }
        }
        return dst.ToArray();
    }

    /// <summary>SJIS → JIS。</summary>
    public static byte[] SjisToJis(byte[] src, JisStyle style)
    {
        var w = new JisWriter(style);
        for (var i = 0; i < src.Length; i++)
        {
            var b = src[i];
            if (IsSjisLead(b) && i + 1 < src.Length && IsSjisTrail(src[i + 1]))
            {
                var (h, l) = SjisToJisPair(b, src[i + 1]);
                w.Kanji(h, l);
                i++;
            }
            else if (IsHankana(b))
            {
                w.Kana(b);
            }
            else
            {
                w.Ascii(b);
            }
        }
        return w.Finish();
    }

    /// <summary>EUC → JIS。</summary>
    public static byte[] EucToJis(byte[] src, JisStyle style)
    {
        var w = new JisWriter(style);
        for (var i = 0; i < src.Length; i++)
        {
            var b = src[i];
            if (b >= 0x81 && i + 1 < src.Length)
            {
                var b2 = src[i + 1];
                i++;
                if (b == 0x8E)
                {
                    w.Kana(b2);
                }
                else
                {
                    w.Kanji((byte)(b & 0x7F), (byte)(b2 & 0x7F));
                }
            }
            else
            {
                w.Ascii(b);
            }
        }
        return w.Finish();
    }

    /// <summary>JIS (ESC シーケンス, 0x07/0x08, SO/SI) → SJIS (toEuc=true なら EUC)。</summary>
    public static byte[] JisToSjisOrEuc(byte[] src, bool toEuc)
    {
        var dst = new List<byte>(src.Length);
        var mode = 0; // 0=ASCII 1=漢字 2=半角カナ
        var saved = 0;
        for (var i = 0; i < src.Length; i++)
        {
            var b = src[i];
            if (b == 0x1B && i + 2 < src.Length)
            {
                var s1 = src[i + 1];
                var s2 = src[i + 2];
                if (s1 == (byte)'$' && (s2 == (byte)'B' || s2 == (byte)'@'))
                {
                    mode = 1;
                    i += 2;
                    continue;
                }
                if (s1 == (byte)'(' && (s2 == (byte)'B' || s2 == (byte)'J' || s2 == (byte)'H'))
                {
                    mode = 0;
                    i += 2;
                    continue;
                }
                if (s1 == (byte)'(' && s2 == (byte)'I')
                {
                    mode = 2;
                    i += 2;
                    continue;
                }
            }
            if (b == 0x0E)
            {
                saved = mode;
                mode = 2;
                continue;
            }
            if (b == 0x0F)
            {
                mode = saved;
                continue;
            }
            if (b == 0x07)
            {
                mode = 1;
                continue;
            }
            if (b == 0x08 && mode == 1)
            {
                mode = 0;
                continue;
            }

            if (mode == 1 && b >= 0x21 && b <= 0x7E && i + 1 < src.Length && src[i + 1] >= 0x21 && src[i + 1] <= 0x7E)
            {
                if (toEuc)
                {
                    dst.Add((byte)(b | 0x80));
                    dst.Add((byte)(src[i + 1] | 0x80));
                }
                else
                {
                    var (h, l) = JisToSjisPair(b, src[i + 1]);
                    dst.Add(h);
                    dst.Add(l);
                }
                i++;
            }
            else if (mode == 2 && b >= 0x21 && b <= 0x5F)
            {
                if (toEuc)
                {
                    dst.Add(0x8E);
                }
                dst.Add((byte)(b | 0x80));
            }
            else
            {
                dst.Add(b);
            }
        }
        return dst.ToArray();
    }

    /// <summary>JIS 出力 (旧版は漢字→半角カナの切り替えで ESC ( I を出さない不具合があったが、ここでは出す)。</summary>
    private sealed class JisWriter(JisStyle style)
    {
        private readonly List<byte> _out = new();
        private int _mode; // 0=ASCII 1=漢字 2=半角カナ

        public void Kanji(byte hi, byte lo)
        {
            if (_mode != 1)
            {
                if (style == JisStyle.Escape)
                {
                    _out.AddRange([0x1B, (byte)'$', (byte)'B']);
                }
                else
                {
                    _out.Add(0x07);
                }
                _mode = 1;
            }
            _out.Add(hi);
            _out.Add(lo);
        }

        public void Kana(byte b)
        {
            if (style == JisStyle.Escape)
            {
                if (_mode != 2)
                {
                    _out.AddRange([0x1B, (byte)'(', (byte)'I']);
                    _mode = 2;
                }
            }
            else if (_mode == 1)
            {
                _out.Add(0x08);
                _mode = 0;
            }
            _out.Add((byte)(b & 0x7F));
        }

        public void Ascii(byte b)
        {
            if (_mode != 0)
            {
                if (style == JisStyle.Escape)
                {
                    _out.AddRange([0x1B, (byte)'(', (byte)'B']);
                }
                else
                {
                    _out.Add(0x08);
                }
                _mode = 0;
            }
            _out.Add((byte)(b & 0x7F));
        }

        public byte[] Finish()
        {
            if (_mode != 0)
            {
                if (style == JisStyle.Escape)
                {
                    _out.AddRange([0x1B, (byte)'(', (byte)'B']);
                }
                else if (_mode == 1)
                {
                    _out.Add(0x08);
                }
            }
            return _out.ToArray();
        }
    }
}
