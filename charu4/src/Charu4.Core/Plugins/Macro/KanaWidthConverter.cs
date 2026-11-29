using System.Text;

namespace Charu4.Core.Plugins.Macro;

/// <summary>
/// convText の全角/半角・ひらがな/カタカナ変換 (旧 PsTxCvtL の変換表をそのまま使用)。
/// </summary>
internal static class KanaWidthConverter
{
    private const string HanAscii = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";
    private const string ZenAscii = "　！”＃＄％＆’（）＊＋，－．／０１２３４５６７８９：；＜＝＞？＠ＡＢＣＤＥＦＧＨＩＪＫＬＭＮＯＰＱＲＳＴＵＶＷＸＹＺ［￥］＾＿‘ａｂｃｄｅｆｇｈｉｊｋｌｍｎｏｐｑｒｓｔｕｖｗｘｙｚ｛｜｝～";

    /// <summary>半角の濁音・半濁音 (2 文字ずつ)。</summary>
    private const string HanDaku = "ｶﾞｷﾞｸﾞｹﾞｺﾞｻﾞｼﾞｽﾞｾﾞｿﾞﾀﾞﾁﾞﾂﾞﾃﾞﾄﾞﾊﾞﾋﾞﾌﾞﾍﾞﾎﾞﾊﾟﾋﾟﾌﾟﾍﾟﾎﾟ";
    private const string ZenDakuKata = "ガギグゲゴザジズゼゾダヂヅデドバビブベボパピプペポ";
    private const string ZenDakuHira = "がぎぐげござじずぜぞだぢづでどばびぶべぼぱぴぷぺぽ";

    private const string HanKana = "｡｢｣､･ｦｧｨｩｪｫｬｭｮｯｰｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉﾊﾋﾌﾍﾎﾏﾐﾑﾒﾓﾔﾕﾖﾗﾘﾙﾚﾛﾜﾝﾞﾟ";
    private const string ZenKata = "。「」、・ヲァィゥェォャュョッーアイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワン゛゜";
    private const string ZenHira = "。「」、・をぁぃぅぇぉゃゅょっーあいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわん゛゜";

    /// <summary>半角 → 全角。ascii=英数記号、kana=カタカナ。</summary>
    public static string ToZenkaku(string s, bool ascii, bool kana)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (MacroPluginUtil.AnsiWidth(c) != 1)
            {
                sb.Append(c);
                continue;
            }

            int idx;
            if (ascii && (idx = HanAscii.IndexOf(c)) >= 0)
            {
                sb.Append(ZenAscii[idx]);
                continue;
            }

            if (kana)
            {
                if (i + 1 < s.Length && (idx = FindPair(HanDaku, c, s[i + 1])) >= 0)
                {
                    sb.Append(ZenDakuKata[idx]);
                    i++;
                    continue;
                }
                if ((idx = HanKana.IndexOf(c)) >= 0)
                {
                    sb.Append(ZenKata[idx]);
                    continue;
                }
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>全角 → 半角。ascii=英数記号、kana=カタカナ・ひらがな (ひらがなも半角カナになる)。</summary>
    public static string ToHankaku(string s, bool ascii, bool kana)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (MacroPluginUtil.AnsiWidth(c) == 1)
            {
                sb.Append(c);
                continue;
            }

            int idx;
            if (ascii && (idx = ZenAscii.IndexOf(c)) >= 0)
            {
                sb.Append(HanAscii[idx]);
            }
            else if (kana && ((idx = ZenDakuKata.IndexOf(c)) >= 0 || (idx = ZenDakuHira.IndexOf(c)) >= 0))
            {
                sb.Append(HanDaku, idx * 2, 2);
            }
            else if (kana && ((idx = ZenKata.IndexOf(c)) >= 0 || (idx = ZenHira.IndexOf(c)) >= 0))
            {
                sb.Append(HanKana[idx]);
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    /// <summary>ひらがな → カタカナ。</summary>
    public static string HiraganaToKatakana(string s) => MapChars(s, ZenHira + ZenDakuHira, ZenKata + ZenDakuKata);

    /// <summary>カタカナ → ひらがな。</summary>
    public static string KatakanaToHiragana(string s) => MapChars(s, ZenKata + ZenDakuKata, ZenHira + ZenDakuHira);

    private static string MapChars(string s, string from, string to)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            var idx = from.IndexOf(c);
            sb.Append(idx >= 0 ? to[idx] : c);
        }
        return sb.ToString();
    }

    private static int FindPair(string pairs, char c1, char c2)
    {
        for (var i = 0; i + 1 < pairs.Length; i += 2)
        {
            if (pairs[i] == c1 && pairs[i + 1] == c2)
            {
                return i / 2;
            }
        }
        return -1;
    }
}
