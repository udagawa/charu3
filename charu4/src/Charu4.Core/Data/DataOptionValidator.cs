using Charu4.Core.Macro;
using Charu4.Core.Settings;

namespace Charu4.Core.Data;

/// <summary>拡張マクロを書いた項目の種類 (有効なキーが違う)。</summary>
public enum OptionTarget
{
    Data,
    Folder,
    HistoryFolder,
}

/// <summary>
/// 拡張マクロ (マクロ欄の key=value) の検査 (I13)。
/// 未知のキー (タイプミス)・値の形式・その種類の項目では効かないキーを警告する。
/// </summary>
public static class DataOptionValidator
{
    private enum ValueKind
    {
        Bool,
        PositiveInt,
        Text,
        KeyMacro,
        HotKey,
    }

    /// <summary>キー → (値の種類, 履歴フォルダ専用か, 表記)。</summary>
    private static readonly Dictionary<string, (ValueKind Kind, bool HistoryOnly, string Display)> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        [DataOptions.Count] = (ValueKind.PositiveInt, true, "Count"),
        [DataOptions.Lock] = (ValueKind.Bool, true, "Lock"),
        [DataOptions.DuplicationMove] = (ValueKind.Bool, true, "DuplicationMove"),
        [DataOptions.ClearRec] = (ValueKind.Bool, true, "ClearRec"),
        [DataOptions.Move] = (ValueKind.Bool, false, "Move"),
        [DataOptions.Macro] = (ValueKind.Text, false, "Macro"),
        [DataOptions.BeforeKey] = (ValueKind.KeyMacro, false, "BeforKey"),
        [DataOptions.BeforeKeyAlias] = (ValueKind.KeyMacro, false, "BeforeKey"),
        [DataOptions.AfterKey] = (ValueKind.KeyMacro, false, "AfterKey"),
        [DataOptions.HotKey] = (ValueKind.HotKey, false, "HotKey"),
        [DataOptions.DirectCopyKey] = (ValueKind.HotKey, false, "DirectCopyKey"),
    };

    /// <summary>Charu4 で廃止したキー (Charu3 から移行したデータに残っていることがある)。</summary>
    private static readonly HashSet<string> Removed = new(StringComparer.OrdinalIgnoreCase)
    {
        "Number", "TitleLen", "ClassHistory", "DuplicationCheck",
    };

    /// <summary>警告の一覧 (「n 行目: …」)。問題なければ空。</summary>
    public static List<string> Validate(string macro, OptionTarget target)
    {
        var warnings = new List<string>();
        var lines = (macro ?? "").Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0)
            {
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0)
            {
                warnings.Add($"{i + 1} 行目: 「キー=値」の形式ではありません ({line})");
                continue;
            }
            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();
            if (Removed.Contains(key))
            {
                warnings.Add($"{i + 1} 行目: {key} は廃止しました (無視されます)");
                continue;
            }
            if (!Keys.TryGetValue(key, out var def))
            {
                var guess = Suggest(key);
                warnings.Add($"{i + 1} 行目: 不明なキー「{key}」です" + (guess is null ? "" : $"。{guess} のことですか?"));
                continue;
            }
            if (def.HistoryOnly && target != OptionTarget.HistoryFolder)
            {
                warnings.Add($"{i + 1} 行目: {def.Display} は履歴フォルダでのみ有効です");
            }
            if (value.Length == 0)
            {
                warnings.Add($"{i + 1} 行目: {def.Display} の値が空です");
                continue;
            }
            var err = CheckValue(def.Kind, value);
            if (err is not null)
            {
                warnings.Add($"{i + 1} 行目: {def.Display} — {err}");
            }
        }
        return warnings;
    }

    private static string? CheckValue(ValueKind kind, string value)
    {
        switch (kind)
        {
            case ValueKind.Bool:
                return value.Equals("yes", StringComparison.OrdinalIgnoreCase) || value.Equals("no", StringComparison.OrdinalIgnoreCase)
                    || int.TryParse(value, out _) ? null : "yes / no を指定してください";
            case ValueKind.PositiveInt:
                return int.TryParse(value, out var n) && n > 0 ? null : "1 以上の数値を指定してください";
            case ValueKind.KeyMacro:
                var keys = value.Split(';')[0].Split(',').Select(k => k.Trim()).Where(k => k.Length > 0).ToList();
                var bad = keys.Where(k => KeyNames.ToVk(k) == 0).ToList();
                return keys.Count == 0 ? "キーを指定してください (例: ctrl,s;1;100)"
                    : bad.Count > 0 ? $"不明なキー名: {string.Join(", ", bad)}" : null;
            case ValueKind.HotKey:
                var spec = HotKeySpec.Parse(value);
                if (value.Contains("*2", StringComparison.Ordinal))
                {
                    return "修飾キー 2 度押し (ALT*2 など) は廃止しました";
                }
                return spec.Vk != 0 ? null : "ホットキーとして解釈できません (例: ctrl+shift+F1)";
            default:
                return null;
        }
    }

    /// <summary>綴りが近いキー (編集距離 2 以内)。</summary>
    private static string? Suggest(string key)
    {
        string? best = null;
        int bestDist = 3;
        foreach (var (k, def) in Keys)
        {
            int d = Distance(key.ToLowerInvariant(), k);
            if (d < bestDist)
            {
                bestDist = d;
                best = def.Display;
            }
        }
        return best;
    }

    private static int Distance(string a, string b)
    {
        var dp = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++)
        {
            dp[i, 0] = i;
        }
        for (int j = 0; j <= b.Length; j++)
        {
            dp[0, j] = j;
        }
        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                dp[i, j] = Math.Min(Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1), dp[i - 1, j - 1] + cost);
            }
        }
        return dp[a.Length, b.Length];
    }
}
