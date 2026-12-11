using System.Text.RegularExpressions;
using Charu4.Core.Data;
using Charu4.Core.Plugins;
using Charu4.Core.Plugins.Macro;
using Charu4.Core.Settings;
using Charu4.Core.Storage;

namespace Charu4.Migrate;

/// <summary>
/// Charu3 のデータ・設定を Charu4 に合わせる。Charu4 で削った機能は置き換えるか、警告を出す
/// (本体は移行の処理を持たない)。
/// </summary>
public static class Legacy
{
    // 閉じ側の ">$PLUG-IN</charuMACRO>" は拾わない
    private static readonly Regex PlugIn = new(@"\$PLUG-IN<(?!/)([^,>]*)(?:,([^>]*))?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// データを変換し、削った機能を使っている箇所を警告する。
    /// 和暦 $WR (令和の年) → $WY (現在の元号の年)、「令和$WR」→「$WG$WY」。
    /// </summary>
    public static List<FlatRecord> UpgradeRecords(IReadOnlyList<FlatRecord> recs, List<string> warnings)
    {
        var result = new List<FlatRecord>(recs.Count);
        foreach (var r in recs)
        {
            var data = UpgradeMacro(r.Data);
            var name = r.Title.Length > 0 ? r.Title : DataTree.MakeTitle(r.Data);
            void Warn(string msg) => warnings.Add($"「{name}」: {msg}");

            if (data.Contains("$WH", StringComparison.Ordinal))
            {
                Warn("和暦 $WH (平成の年) は廃止しました。$WG$WY (現在の元号と年) などに書き換えてください");
            }
            foreach (Match m in PlugIn.Matches(data))
            {
                var dll = PluginRegistry.DllNameOf(m.Groups[1].Value);
                if (PluginRegistry.FindMacro(m.Groups[1].Value) is null)
                {
                    var sample = dll.Equals("sline", StringComparison.OrdinalIgnoreCase) ? "seline.csx を sline.csx という名前で" : $"{dll}.csx を";
                    Warn($"プラグイン {dll} は組み込みではありません。plugins フォルダに {sample}置いてください (samples/plugins にサンプルがあります)");
                }
                else if (dll.Equals("convText", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(m.Groups[2].Value.Split(',')[0].Trim(), out var type) && ConvTextPlugin.IsRemoved(type))
                {
                    Warn($"convText の変換タイプ {type} は廃止しました");
                }
            }
            var target = (r.Kind & DataKind.History) != 0 ? OptionTarget.HistoryFolder
                : (r.Kind & DataKind.Folder) != 0 ? OptionTarget.Folder : OptionTarget.Data;
            foreach (var w in DataOptionValidator.Validate(r.Macro, target).Where(w => w.Contains("廃止")))
            {
                Warn($"拡張マクロ {w}");
            }
            result.Add(data == r.Data ? r : r with { Data = data });
        }
        return result;
    }

    public static string UpgradeMacro(string data)
    {
        if (!data.Contains("$WR", StringComparison.Ordinal))
        {
            return data;
        }
        return data.Replace("令和$WR", "$WG$WY", StringComparison.Ordinal).Replace("$WR", "$WY", StringComparison.Ordinal);
    }

    /// <summary>Charu4 で削った設定: (セクション, キー, Charu4 の動作と同じ値, 警告)。値が違えば警告する。</summary>
    private static readonly (string Section, string Key, string Same, string Message)[] RemovedSettings =
    {
        ("PouupSetting", "PopupKeyDC", "0", "修飾キー 2 度押しでのポップアップは廃止しました。ホットキーを設定してください"),
        ("PouupSetting", "FifoKeyDC", "0", "修飾キー 2 度押しでのストックモード切り替えは廃止しました。ホットキーを設定してください"),
        ("PouupSetting", "CornerPopup", "0", "画面の隅でのポップアップは廃止しました"),
        ("PouupSetting", "CaretHoseiX", "-20", "キャレット位置の補正は廃止しました (X -20 に固定)"),
        ("PouupSetting", "CaretHoseiY", "0", "キャレット位置の補正は廃止しました (Y 0 に固定)"),
        ("PouupSetting", "ReviseOutOfDesktop", "1", "画面外の補正は常に行います"),
        ("PouupSetting", "AutoImeOff", "0", "ポップアップ表示中の IME オフは廃止しました"),
        ("PouupSetting", "SingleExpand", "0", "「フォルダを開いたら他を閉じる」は廃止しました"),
        ("PouupSetting", "HoldFolder", "1", "フォルダの開閉状態は常に保持します"),
        ("PouupSetting", "QuickEnter", "0", "クイックアクセスは廃止しました (文字入力で絞り込みます)"),
        ("FifoSetting", "FifoSW", "1", "ストックモードは常に先にコピーしたものから貼り付けます (FIFO)"),
        ("FifoSetting", "NoClear", "1", "ストックが空になってもクリップボードは空にしません"),
        ("FifoSetting", "AllClearOff", "1", "ストックが空になったら常にストックモードを終了します"),
        ("FifoSetting", "OffClear", "0", "ストックモード終了時にワンタイム項目を消す設定は廃止しました"),
        ("FifoSetting", "CopySound", "0", "効果音は廃止しました"),
        ("FifoSetting", "PasteSound", "0", "効果音は廃止しました"),
        ("EtcSetting", "WordBug", "0", "Word の貼り付け不具合対応は廃止しました"),
        ("VisualSetting", "ToolTip", "0", "ツールチップの表示内容の切り替えは廃止しました (タイトル・内容・拡張マクロ・日時を表示)"),
        ("VisualSetting", "TransparentSW", "0", "半透明表示は廃止しました"),
        ("VisualSetting", "ResourceName", "", "アイコンスキンは廃止しました"),
    };

    /// <summary>
    /// Charu3.ini (cp932 可) を Charu4.toml (UTF-8) に変換する。データファイルが .c3d なら出力先は Charu4.duckdb にする。
    /// 戻り値は警告の一覧。
    /// </summary>
    public static List<string> ConvertIni(string charu3Ini, string charu4Ini)
    {
        var warnings = new List<string>();
        var ini = IniFile.Load(charu3Ini);
        var dir = Path.GetDirectoryName(Path.GetFullPath(charu4Ini)) ?? ".";
        var s = Charu3Ini.Read(ini, dir);
        s.FilePath = Path.GetFullPath(charu4Ini);
        if (!s.DataFile.EndsWith(".duckdb", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"データファイル {s.DataFile} は charu4-migrate <データファイル> で {DuckDbDataStore.DefaultFileName} に変換してください");
            s.DataFile = Path.Combine(dir, DuckDbDataStore.DefaultFileName);
        }

        foreach (var (sec, key, same, msg) in RemovedSettings)
        {
            var v = ini.Get(sec, key);
            if (v is not null && v.Trim() != same && !(same.Length == 0 && v.Trim().Length == 0))
            {
                warnings.Add($"[{sec}] {key}={v}: {msg}");
            }
        }
        // キー送信方法 Charu2Pro 互換 (1) は標準のキー送信にする
        var charu2Pro = new List<string>();
        if (ini.GetInt("KeySetting", "isMessage", 0) == 1)
        {
            charu2Pro.Add("標準");
        }
        int n = ini.GetInt("KeySetting", "KeySetCount", 0);
        for (int i = 0; i < n; i++)
        {
            if (ini.GetInt("KeySetting", $"KeyMessage_{i}", 0) == 1)
            {
                charu2Pro.Add(ini.GetString("KeySetting", $"KeySetTitle_{i}", $"#{i}"));
            }
        }
        if (charu2Pro.Count > 0)
        {
            warnings.Add($"キー送信方法「Charu2Pro 互換」は廃止しました。通常のキー送信にします: {string.Join(", ", charu2Pro)}");
        }
        if (File.Exists(s.FilePath))
        {
            File.Delete(s.FilePath);
        }
        s.Save();
        return warnings;
    }

    public static void PrintWarnings(IReadOnlyCollection<string> warnings)
    {
        if (warnings.Count == 0)
        {
            return;
        }
        Console.WriteLine($"警告 ({warnings.Count} 件): Charu4 で削った機能を使っています");
        foreach (var w in warnings)
        {
            Console.WriteLine($"  - {w}");
        }
    }
}
