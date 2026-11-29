using Charu4.Core.Data;

namespace Charu4.Core.Macro;

/// <summary>
/// 貼り付け時にプログラム実行などを行うマクロ (C# マクロ・$SHELL・$RELATE・プラグイン) を含む項目を数える。
/// 他人から受け取ったデータを取り込む前の確認に使う。
/// </summary>
public static class ActiveContentScanner
{
    public sealed record Result(int CSharp, int Shell, int Relate, int Plugin)
    {
        public int Total => CSharp + Shell + Relate + Plugin;

        public bool Any => Total > 0;

        /// <summary>確認ダイアログ用の説明 (該当があるものだけ)。</summary>
        public string Describe()
        {
            var lines = new List<string>();
            if (CSharp > 0)
            {
                lines.Add($"C# マクロ <charuCS> (任意のコードを実行): {CSharp} 件");
            }
            if (Shell > 0)
            {
                lines.Add($"$SHELL (プログラムを起動): {Shell} 件");
            }
            if (Relate > 0)
            {
                lines.Add($"$RELATE (ファイル・URL を開く): {Relate} 件");
            }
            if (Plugin > 0)
            {
                lines.Add($"$PLUG-IN (プラグインを実行): {Plugin} 件");
            }
            return string.Join("\n", lines);
        }
    }

    public static Result Scan(IEnumerable<FlatRecord> records)
    {
        int cs = 0, shell = 0, relate = 0, plugin = 0;
        foreach (var r in records)
        {
            var d = r.Data;
            if (d.Contains(MacroEngine.CsStart, StringComparison.Ordinal))
            {
                cs++;
            }
            if (d.Contains("$SHELL<", StringComparison.Ordinal))
            {
                shell++;
            }
            if (d.Contains("$RELATE<", StringComparison.Ordinal))
            {
                relate++;
            }
            if (d.Contains(MacroEngine.PlugStart, StringComparison.Ordinal))
            {
                plugin++;
            }
        }
        return new Result(cs, shell, relate, plugin);
    }
}
