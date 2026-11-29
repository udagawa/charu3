namespace Charu4.Core.Data;

/// <summary>
/// 拡張マクロ (項目の Macro 欄に書く "Key=Value" 行) の解析 (旧 getDataOption*)。
/// キーは大文字小文字を区別しない。
/// </summary>
public static class DataOptions
{
    public const string Count = "count";
    public const string Lock = "lock";
    public const string Number = "number";
    public const string TitleLen = "titlelen";
    public const string ClassHistory = "classhistory";
    public const string DuplicationCheck = "duplicationcheck";
    /// <summary>履歴フォルダ: 同じ内容が既にあれば削除して先頭に追加 (I9)。未設定は yes。</summary>
    public const string DuplicationMove = "duplicationmove";
    public const string ClearRec = "clearrec";
    public const string Move = "move";
    public const string Macro = "macro";
    public const string BeforeKey = "beforkey";   // 旧綴りを維持
    /// <summary>BeforKey の正しい綴り。どちらでも読める。</summary>
    public const string BeforeKeyAlias = "beforekey";
    public const string AfterKey = "afterkey";
    public const string HotKey = "hotkey";
    public const string DirectCopyKey = "directcopykey";

    /// <summary>値の文字列を取得。キーが無ければ null。</summary>
    public static string? GetString(string macro, string key)
    {
        if (string.IsNullOrEmpty(macro))
        {
            return null;
        }

        foreach (var raw in macro.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            int eq = line.IndexOf('=');
            if (eq < 0)
            {
                continue;
            }

            var k = line[..eq].Trim();
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase)
                || (key == BeforeKey && string.Equals(k, BeforeKeyAlias, StringComparison.OrdinalIgnoreCase)))
            {
                return line[(eq + 1)..].Trim();
            }
        }
        return null;
    }

    /// <summary>整数値を取得。yes=1, no=0, 未設定/空=-1, それ以外は先頭の数値 (数値でなければ 0)。</summary>
    public static int GetInt(string macro, string key)
    {
        var s = GetString(macro, key);
        if (s is null || s.Length == 0)
        {
            return -1;
        }

        if (s.Equals("yes", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (s.Equals("no", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        return Atoi(s);
    }

    /// <summary>値が yes/1 以上なら true。</summary>
    public static bool IsOn(string macro, string key) => GetInt(macro, key) > 0;

    /// <summary>key=value を設定 (既存行は置換、無ければ追記)。value が null なら削除。</summary>
    public static string Set(string macro, string key, string? value)
    {
        var lines = (macro ?? "").Replace("\r\n", "\n").Split('\n')
            .Where(l => l.Length > 0).ToList();
        int idx = lines.FindIndex(l =>
        {
            int eq = l.IndexOf('=');
            return eq >= 0 && string.Equals(l[..eq].Trim(), key, StringComparison.OrdinalIgnoreCase);
        });
        if (value is null) { if (idx >= 0)
            {
                lines.RemoveAt(idx);
            }
        }
        else if (idx >= 0)
        {
            lines[idx] = $"{lines[idx][..lines[idx].IndexOf('=')]}={value}";
        }
        else
        {
            lines.Add($"{key}={value}");
        }

        return string.Join("\r\n", lines);
    }

    internal static int Atoi(string s)
    {
        s = s.TrimStart();
        int i = 0, sign = 1;
        if (i < s.Length && (s[i] == '-' || s[i] == '+')) { if (s[i] == '-') { sign = -1; } i++; }
        long v = 0;
        while (i < s.Length && char.IsAsciiDigit(s[i]) && v < int.MaxValue)
        {
            v = v * 10 + (s[i++] - '0');
        }

        return (int)Math.Clamp(v * sign, int.MinValue, int.MaxValue);
    }
}
