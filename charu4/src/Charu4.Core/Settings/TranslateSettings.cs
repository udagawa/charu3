using System.Globalization;

namespace Charu4.Core.Settings;

/// <summary>翻訳する言語。</summary>
/// <param name="Name">言語名 (AI にそのまま渡す。例 "English" "British English")。</param>
/// <param name="Key">ポップアップで押すキー ("A"〜"Z" "0"〜"9" の 1 文字)。</param>
public sealed record TranslateLanguage(string Name, string Key);

/// <summary>翻訳の設定 ([translate] と [[translate.language]])。</summary>
public sealed class TranslateSettings
{
    public const int MinRecent = 1, MaxRecent = 10;

    /// <summary>翻訳機能を使う。履歴を外部 (Anthropic) に送るので、既定はオフ。</summary>
    public bool Enabled { get; set; }
    /// <summary>まとめて翻訳する履歴の件数。</summary>
    public int Recent { get; set; } = 3;
    /// <summary>2 件目以降を自動で送る上限 (1 件の文字数)。</summary>
    public int MaxChars { get; set; } = 2000;
    /// <summary>claude コマンドのモデル (空なら claude の既定)。</summary>
    public string Model { get; set; } = "haiku";
    /// <summary>待つ時間 (秒)。</summary>
    public int Timeout { get; set; } = 60;
    /// <summary>claude コマンドの場所 (空なら自動で探す)。</summary>
    public string Command { get; set; } = "";
    public List<TranslateLanguage> Languages { get; set; } = new();

    /// <summary>既定の言語: 英語と OS の表示言語 (OS が英語なら英語だけ)。</summary>
    public static List<TranslateLanguage> DefaultLanguages(CultureInfo osCulture)
    {
        var names = new List<string> { "English" };
        var c = osCulture;
        // "Japanese (Japan)" ではなく "Japanese" にする。中国語は簡体字・繁体字の区別 (zh-Hans / zh-Hant) を残す
        while (!c.IsNeutralCulture && !c.Equals(CultureInfo.InvariantCulture))
        {
            c = c.Parent;
        }
        if (!c.Equals(CultureInfo.InvariantCulture) && c.TwoLetterISOLanguageName != "en")
        {
            names.Add(c.EnglishName);
        }
        return AssignKeys(names.Select(n => new TranslateLanguage(n, "")));
    }

    /// <summary>
    /// 使えるキーがない言語に、名前の文字を先頭から順に見て、まだ使っていない英字を割り当てる。
    /// 指定済みのキーは (重なっていても) 変えない。
    /// </summary>
    public static List<TranslateLanguage> AssignKeys(IEnumerable<TranslateLanguage> languages)
    {
        var list = languages.Select(l => new TranslateLanguage(l.Name, NormalizeKey(l.Key))).ToList();
        var used = list.Select(l => l.Key).Where(k => k.Length > 0).ToHashSet();
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Key.Length > 0)
            {
                continue;
            }
            var key = list[i].Name.ToUpperInvariant().Concat("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")
                .Where(char.IsAsciiLetterOrDigit).Select(c => c.ToString()).FirstOrDefault(k => !used.Contains(k)) ?? "";
            used.Add(key);
            list[i] = list[i] with { Key = key };
        }
        return list;
    }

    /// <summary>英数字 1 文字 (大文字) にそろえる。それ以外は空。</summary>
    public static string NormalizeKey(string key)
    {
        var k = key.Trim().ToUpperInvariant();
        return k.Length == 1 && char.IsAsciiLetterOrDigit(k[0]) ? k : "";
    }

    /// <summary>押されたキー (仮想キー) の言語の番号。なければ -1。A〜Z と 0〜9 の仮想キーは文字コードと同じ。</summary>
    public int IndexOfKey(int vk) => Languages.FindIndex(l => l.Key.Length == 1 && l.Key[0] == vk);

    /// <summary>
    /// ポップアップで言語のキーと一緒に押す修飾キー。ポップアップキーの修飾キーと同じにする (押したまま続けて押せる)。
    /// Win を使う設定と、Shift だけ・修飾なしの設定 (文字の入力 = 絞り込みと区別できない) では Alt。
    /// </summary>
    public static HotKeyModifiers ModifiersFor(HotKeyModifiers popup) =>
        popup.HasFlag(HotKeyModifiers.Win) || (popup & (HotKeyModifiers.Control | HotKeyModifiers.Alt)) == 0 ? HotKeyModifiers.Alt : popup;

    /// <summary>設定画面に出す、言語のキーについての警告 (なければ空)。</summary>
    public static List<string> KeyWarnings(IReadOnlyList<TranslateLanguage> languages, HotKeyModifiers popupMod, uint popupVk)
    {
        var w = new List<string>();
        var mod = ModifiersFor(popupMod);
        foreach (var g in languages.Where(l => NormalizeKey(l.Key).Length > 0).GroupBy(l => NormalizeKey(l.Key)))
        {
            if (g.Count() > 1)
            {
                w.Add($"キー {g.Key} が重なっています ({string.Join("、", g.Select(l => l.Name))})。先の言語だけが使えます。");
            }
            if (mod == popupMod && g.Key[0] == popupVk)
            {
                w.Add($"キー {g.Key} はポップアップキーと同じなので、翻訳を始められません。");
            }
            if (mod == HotKeyModifiers.Control && g.Key == "Z")
            {
                w.Add("キー Z は「削除を元に戻す」(Ctrl+Z) と重なります。翻訳が優先されます。");
            }
        }
        foreach (var l in languages.Where(l => l.Key.Trim().Length > 0 && NormalizeKey(l.Key).Length == 0))
        {
            w.Add($"{l.Name} のキーは英数字 1 文字にしてください (使えないキーは自動で決めます)。");
        }
        return w;
    }
}
