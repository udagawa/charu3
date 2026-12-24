# 設定値の一覧 (Charu3 との対応)

Charu3 (`Charu3.ini`) と Charu4 (`Charu4.toml`) の設定項目と既定値の対応です。
`Charu3.ini` は [移行ツール](migration.md#設定) で `Charu4.toml` に変換します。

- **charu3**: `[セクション] キー = 既定値`
- **charu4**: `[テーブル] キー = 既定値`。**廃止** は Charu4 にない設定 (移行ツールは値が Charu4 の動作と違えば警告します)
- **変更理由**: 名前・既定値・廃止の理由。`I`・`R` の番号は開発計画 (`PLAN.md`) の項目。「—」は名前だけの変更

## 一般

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|1|リストから選んだ文字列をクリップボードにも残す|`[EtcSetting] ToClipBord = 1`|`[general] to_clipboard = true`|Charu3 と同じ既定値。オフのときは貼り付け後にクリップボードを全形式 (画像・ファイル・書式付きテキストなど) で元に戻す (I1)|
|2|コピーした画像も履歴に記録する|なし|`[general] record_image = true`|新設。履歴に画像も記録する (I7)|
|3|選択文字列を UI Automation で取得する|なし|`[general] selection_by_uia = true`|新設。`$SEL` のコピーキー送信 + 待ちが不安定 (I6)|
|4|トレイアイコンをクリックしたとき|`[EtcSetting] IconClickAct = 0`|`[general] tray_click = 0`|—|
|5|ストックモードの貼り付け先監視間隔 (ms)|`[EtcSetting] ActiveTime = 400`|`[general] stock_watch_ms = 400`|—|
|6|データを保存しない|`[EtcSetting] DontSave = 0`|`[general] dont_save = false`|—|
|7|デバッグログ|`[Environment] Debug = 0`|`[general] debug = false`|—|
|8|ログファイル名|`[Environment] LogfileName = "charu3.log"`|`[general] log_file = "charu4.log"`|アプリ名に合わせた。移行ツールは `charu3.log` のままなら `charu4.log` にする|
|9|マルチユーザー|`[EtcSetting] MulchUser = 1`|廃止|読み書きするだけで機能がない (R1)|
|10|トレイのツールチップを固定|`[EtcSetting] FixToolTip = 0`|廃止|読み書きするだけで機能がない (R1)|
|11|最小化|`[EtcSetting] Minimization = 1`|廃止|読み書きするだけで機能がない (R1)|
|12|Word の貼り付け不具合に対応する|`[EtcSetting] WordBug = 0`|廃止|クリップボードを開く前に所有者の応答を待つ方法に置き換えた (R9)|
|13|自己診断タイマー|`[EtcSetting] SelfDiagnosisTime = 10000`|廃止|`AddClipboardFormatListener` では監視が外れない (R10)|
|14|コピー / 貼り付けの再試行回数|`[EtcSetting] CopyWaitCnt = 5` `PasteWaitCnt = 10`|廃止|UI Automation と待ち時間で足りる。選択文字列はコピー待ちの間隔で最大 6 回確認 (R11)|

## データ

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|15|データファイル|`[Environment] DataFile = <exe のフォルダ>\<ユーザー名>\Charu3.c3d`|`[data] data_file = "Charu4.duckdb"` (設定ファイルのフォルダ)|データを DuckDB に (I14)。設定ファイルのフォルダからの相対パスも可 (I15)|
|16|データ形式|`[Environment] DataFormat = "Charu3Data1.0"`|廃止|本体は `.duckdb` だけを扱う。他の形式は移行ツールで変換 (R21)|
|17|データ互換プラグインのフォルダ|`[Environment] RwPluginFolder = <exe のフォルダ>\RW_Plugin`|廃止|同上 (R21)|
|18|マクロ|`[Environment] MacroPlugin = "Charu3Data1.0"`|`[data] macro = "Charu3Data1.0"`|—|
|19|選択位置 (実行中に変わる値)|`[Environment] SelectID = -1`|`[data] select_id = -1`|—|
|20|ID 採番の基準値 (実行中に変わる値)|`[Environment] TreeID = <初回起動の時刻>`|`[data] tree_id = 0`|記録なし|
|21|レコード番号|`[Environment] RecNumber = 0`|廃止|記録なし|
|22|サポート掲示板の URL|`[Environment] SupportBBS = "http://8537.teacup.com/keiziweb/bbs"`|廃止|記録なし|

## ポップアップ

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|23|ポップアップのホットキー|`[PouupSetting] PopupKey = 88` `PopupKeyM = 1`|`[popup] hotkey = "Alt+X"`|書式を「修飾キー+キー」の文字列に (R23)|
|24|ストックモード切り替えのホットキー|`[PouupSetting] FifoKey = 29` `FifoKeyM = 2` (Ctrl+無変換)|`[popup] stock_key = ""` (なし)|既定はなし (トレイメニューから切り替える)。無変換キーは日本語キーボードにしかなく、あまり使わない機能にホットキーを取らない (I10)。書式は「修飾キー+キー」の文字列 (R23)。移行ツールは Charu3 の値をそのまま写す|
|25|ポップアップの出現位置|`[PouupSetting] PopupPos = 0`|`[popup] position = 0`|—|
|26|選択位置を保持する|`[PouupSetting] HoldSelect = 1`|`[popup] hold_select = true`|—|
|27|ポップアップの大きさ (実行中に変わる値)|`[Windows] PopupSizeX = 250` `PopupSizeY = 350`|`[popup] width = 250` `height = 350`|—|
|28|ツールチップの表示までの時間 (ms)|`[Environment] ToolTipDelay = 300`|`[popup] tooltip_delay = 300`|—|
|29|ツールチップの表示時間 (ms)|`[Environment] ToolTipTime = 30000`|廃止|記録なし|
|30|フォルダの開閉状態を保持する|`[PouupSetting] HoldFolder = 1`|廃止 (常に保持)|ポップアップの細かい設定を整理 (R18)|
|31|フォルダを開いたら他を閉じる|`[PouupSetting] SingleExpand = 0`|廃止|同上 (R18)|
|32|キャレット位置の補正|`[PouupSetting] CaretHoseiX = -20` `CaretHoseiY = 0`|廃止 (X -20 / Y 0 に固定)|同上 (R18)|
|33|画面外の補正|`[PouupSetting] ReviseOutOfDesktop = 1`|廃止 (常に補正)|同上 (R18)|
|34|ポップアップ表示中の IME オフ|`[PouupSetting] AutoImeOff = 0`|廃止|同上 (R18)|
|35|修飾キー 2 度押しでポップアップ|`[PouupSetting] PopupKeyDC = 0` `DCPopupKeyTime = 250`|廃止|全キー入力を監視するキーボードフックが必要で、複雑・セキュリティ的にも重い (R12)|
|36|修飾キー 2 度押しでストックモード切り替え|`[PouupSetting] FifoKeyDC = 0` `DCFifoKeyTime = 250`|廃止|同上 (R12)|
|37|画面の隅でポップアップ|`[PouupSetting] CornerPopup = 0` `CornerPopupTime = 400` `CornerPopupPix = 2`|廃止|マウス位置をタイマーで監視している (R13)|
|38|クイックアクセス|`[PouupSetting] QuickEnter = 0` `QuickTime = 400` `QuickChar = 0`|廃止|入力で絞り込み (I8) と重複 (R2)|
|39|検索ダイアログ|`[Serch] SerchKind = 0` `SerchLogic = 0` `SerchKey = ""`|廃止|入力で絞り込み (I8) と重複 (R3)|

## ストックモード

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|40|同じ文字列を続けてコピーしたら記録しない|`[FifoSetting] Duplication = 1`|`[stock] skip_duplicate = true`|—|
|41|貼り付けの順番|`[FifoSetting] FifoSW = 1`|廃止 (常に FIFO)|ストックモードの動作を 1 つに決めた (R15)|
|42|最後に空にしない|`[FifoSetting] NoClear = 1`|廃止 (空にしない)|同上 (R15)|
|43|空になったらストックモードを終了|`[FifoSetting] AllClearOff = 1`|廃止 (常に終了)|同上 (R15)|
|44|終了時にワンタイム項目を消す|`[FifoSetting] OffClear = 0`|廃止 (消さない)|同上 (R15)|
|45|効果音|`[FifoSetting] CopySound = 1` `PasteSound = 0` `WaveName = "pu.wav"`|廃止|使う人が少なそう (R14)|

## ビジュアル

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|46|フォント|`[VisualSetting] FontName = "ＭＳ Ｐゴシック"`|`[visual] font = "Yu Gothic UI"`|記録なし。移行ツールは `ＭＳ Ｐゴシック` のままなら `Yu Gothic UI` にする|
|47|フォントサイズ (1/10 pt)|`[VisualSetting] FontSize = 100`|`[visual] font_size = 100`|—|
|48|枠の色|`[VisualSetting] BorderColor = 0xff9900`|`[visual] border_color = "#FF9900"`|書式を `#RRGGBB` に (R23)|
|49|背景色|`[VisualSetting] BackColor = 0xffffe0`|`[visual] back_color = "#FFFFE0"`|同上 (R23)|
|50|文字色|`[VisualSetting] TextColor = 0x663300`|`[visual] text_color = "#663300"`|同上 (R23)|
|51|ツールチップの表示内容|`[VisualSetting] ToolTip = 0`|廃止 (タイトル・内容・拡張マクロ・日時)|1 種類にした (R17)|
|52|半透明|`[VisualSetting] TransparentSW = 0` `Semitransparent = 50`|廃止|読み書きするだけで機能がない (R1)|
|53|アイコンスキン|`[VisualSetting] ResourceName = "標準リソース"`|廃止|読み書きするだけで機能がない (R1)|
|54|ツリーの自動再構築|`[VisualSetting] ResetTree = 1`|廃止|読み書きするだけで機能がない (R1)|
|55|スクロールバー|`[VisualSetting] Scrollbar = 3`|廃止|読み書きするだけで機能がない (R1)|

## キー設定

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|56|送信方法|`[KeySetting] isMessage = 0`|`[keys] method = "Key"`|`Key` / `Message` の文字列に。「Charu2Pro 互換」(1) は廃止し、移行ツールはキー送信にする (R8)|
|57|コピーキー|`[KeySetting] ModCopy = 2` `VkCopy = 67`|`[keys] copy = "Ctrl+C"`|書式を「修飾キー+キー」の文字列に (R23)|
|58|貼り付けキー|`[KeySetting] ModPaste = 2` `VKPaste = 86`|`[keys] paste = "Ctrl+V"`|同上 (R23)|
|59|コピー待ち / 貼り付け待ち (ms)|`[KeySetting] CopyWait = 50` `PasteWait = 50`|`[keys] copy_wait = 50` `paste_wait = 50`|—|
|60|コピーメッセージ / 貼り付けメッセージ|`[KeySetting] CopyMessage = "301,0,0"` `PasteMessage = "302,0,0"`|`[keys] copy_message = "301,0,0"` `paste_message = "302,0,0"`|—|
|61|履歴に記録する最大サイズ (KB)|`[KeySetting] HistoryLimit = -1`|`[keys] history_limit = -1`|—|
|62|アプリごとのキー設定|`[KeySetting] KeySetCount = 0`、`KeySetTitle_n` `KeySetMatch_n` `KeySetCode_n` など (待ちの既定 100)|`[[app]]` の配列 (`title` `match` `copy` `paste` `copy_wait` `paste_wait` など。待ちの既定 100)|番号付けをやめて配列に (I19)|

## テンプレート

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|63|マクロテンプレート|`[MacroTemplate] Macro_01` 〜 (`名前@種別@本文`)|`[[template.macro]]` の配列 (`name` `target` `text`)|番号付けをやめて配列に。複数行の C# マクロが書ける (I19)。既定: 「和暦」を `$WG$WY` に (I4・R5)、DLL プラグインのテンプレートを外し (R6)、C# マクロを足した|
|64|拡張マクロのテンプレート|`[MacroTemplate] DataMacro_01` 〜|`[[template.data_macro]]` の配列|同上 (I19)。既定: `Number=` `ClassHistory=` `TitleLen=` (R16) と `DuplicationCheck=` (R4) を外し、`DuplicationMove=no` (I9) を足した|

## 設定ファイル

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|65|設定ファイルの書式の版|なし|`format_version = 1`|新設。古い版のファイルを起動時に今の版へ変換する|

## 翻訳

|No|設定項目|charu3|charu4|変更理由|
|---|---|---|---|---|
|66|まとめて翻訳する件数|なし|`[translate] recent = 3`|新設 (1〜10)|
|67|2 件目以降を自動で送る上限 (文字数)|なし|`[translate] max_chars = 2000`|新設|
|68|翻訳のモデル|なし|`[translate] model = "haiku"`|新設|
|69|翻訳を待つ時間 (秒)|なし|`[translate] timeout = 60`|新設|
|70|`claude` コマンドの場所|なし|`[translate] command = ""`|新設。空なら自動で探す|
|71|翻訳する言語とキー|なし|`[[translate.language]]` の配列 (`name` `key`)|新設。既定は英語と Windows の表示言語|
|72|翻訳を使う|なし|`[translate] enabled = false`|新設。履歴を Anthropic に送信するので既定はオフ|
