namespace Charu4.Core.Settings;

/// <summary>マクロテンプレートの既定値 (旧リソース APP_INF_MACRO_TEMPLATE* / EXMACRO_TEMPLATE*)。</summary>
public static class DefaultTemplates
{
    public static readonly IReadOnlyList<string> Macro = new[]
    {
        "西暦4桁@D@<charuMACRO>$Y/$M/$D</charuMACRO>",
        "和暦(令和)@D@<charuMACRO>令和$WR年$M月$D日</charuMACRO>",
        "曜日@D@<charuMACRO>$d曜日</charuMACRO>",
        "曜日(英語)@D@<charuMACRO>$ddd</charuMACRO>",
        "時間(23:59:59)@D@<charuMACRO>$H:$m:$s</charuMACRO>",
        "時間(PM 11:59:59)@D@<charuMACRO>$AMPM $h:$m:$s</charuMACRO>",
        "時間(午後 11時 59分)@D@<charuMACRO>$ampm $h時 $m分</charuMACRO>",
        "シェル実行@D@<charuMACRO>$SHELL<実行ファイル名>$SHELL</charuMACRO>",
        "関連付け実行@D@<charuMACRO>$RELATE<ファイル名>$RELATE</charuMACRO>",
        "選択文字列@D@<charuMACRO>$SEL</charuMACRO>",
        "クリップボード@D@<charuMACRO>$CLIP</charuMACRO>",
        "キー入力@D@<charuMACRO_KEY>キー;回数;待ち</charuMACRO_KEY>",
        "C#: 日付@D@<charuCS>DateTime.Now.ToString(\"yyyy/MM/dd\")</charuCS>",
        "C#: 選択文字列を大文字@D@<charuCS>Sel.ToUpper()</charuCS>",
        "C#: 選択行に番号@D@<charuCS>string.Join(\"\\r\\n\", Sel.Split(\"\\r\\n\").Select((l, i) => $\"{i + 1}. {l}\"))</charuCS>",
    };

    public static readonly IReadOnlyList<string> DataMacro = new[]
    {
        "履歴数@R@Count=",
        "先頭に移動@F@Move=yes/no",
        "履歴に付番する@R@Number=yes/no",
        "履歴タイプ@R@Lock=yes/no",
        "履歴を保存しない@R@ClearRec=yes/no",
        "マクロ@A@Macro=マクロ名",
        "貼り付け前キー@A@BeforKey=キー;回数;待ち",
        "貼り付け後キー@A@AfterKey=キー;回数;待ち",
        "ホットキー@A@HotKey=",
        "階層履歴@R@ClassHistory=個数",
        "タイトルの長さ@F@TitleLen=",
        "ダイレクトコピー@A@DirectCopyKey=",
        "重複チェック@R@DuplicationCheck=",
        "重複を先頭へ移動しない@R@DuplicationMove=no",
    };
}
