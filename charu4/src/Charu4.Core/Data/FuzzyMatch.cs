using System.Globalization;
using System.Text;

namespace Charu4.Core.Data;

/// <summary>
/// ポップアップの絞り込み用のあいまい一致。
/// 検索語の文字がこの順に (間が空いてもよい) 含まれていれば一致とし、連続・単語の先頭・前方一致ほど高いスコアにする。
/// 大文字小文字・全角半角 (NFKC)・ひらがなカタカナは区別しない。
/// </summary>
public static class FuzzyMatch
{
    /// <summary>比較用に正規化 (NFKC → 小文字 → ひらがなをカタカナに)。</summary>
    public static string Normalize(string s)
    {
        var n = s.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        var sb = new StringBuilder(n.Length);
        foreach (var c in n)
        {
            sb.Append(c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 0x60) : c);
        }
        return sb.ToString();
    }

    /// <summary>一致しなければ null。大きいほどよく一致。query は Normalize 済みを渡す。</summary>
    public static int? Score(string normalizedQuery, string text)
    {
        if (normalizedQuery.Length == 0)
        {
            return 0;
        }
        var t = Normalize(text);

        // 部分文字列として含まれるなら高得点 (先頭ほど高い)
        int sub = t.IndexOf(normalizedQuery, StringComparison.Ordinal);
        if (sub >= 0)
        {
            return 1000 + normalizedQuery.Length * 10 - Math.Min(sub, 100) + (sub == 0 ? 200 : 0);
        }

        // 順番どおりに含まれるか (間が空いてもよい)
        int score = 0, ti = 0, run = 0;
        foreach (var q in normalizedQuery)
        {
            if (char.IsWhiteSpace(q))
            {
                continue;
            }
            int found = t.IndexOf(q, ti);
            if (found < 0)
            {
                return null;
            }
            run = found == ti ? run + 1 : 1;
            score += 10 + run * 5;
            if (found == 0 || !char.IsLetterOrDigit(t[found - 1]))
            {
                score += 8; // 単語の先頭
            }
            score -= Math.Min(found - ti, 20);
            ti = found + 1;
        }
        return score;
    }
}
