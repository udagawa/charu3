# マクロ

定型文の中に「マクロ」を書いておくと、貼り付けるときに日付や選択中の文字列などに置き換えられます。
Charu3 と同じ書式がそのまま使えます。編集ダイアログの **マクロを挿入** からテンプレートを入れられます。

## 文字列マクロ `<charuMACRO>`

`<charuMACRO>` と `</charuMACRO>` で囲んだ部分の中だけが置き換えられます
(旧形式の `<charu2MACRO>` も使えます)。

```
今日は <charuMACRO>$Y年$M月$D日 ($d)</charuMACRO> です。
```
→ `今日は 2025年03月08日 (土) です。`

### 日付・時刻

| マクロ | 意味 | 例 |
|---|---|---|
| `$Y` | 西暦 4 桁 | 2025 |
| `$y` | 西暦 2 桁 | 25 |
| `$WG` | 元号 (改元に追従) | 令和 |
| `$WY` | 元号の年 2 桁 (元年は 01) | 07 |
| `$M` | 月 2 桁 | 03 |
| `$MM` | 月 (英語) | Mar |
| `$D` | 日 2 桁 | 08 |
| `$d` | 曜日 | 土 |
| `$dd` | 曜日 (英語略) | Sat |
| `$ddd` | 曜日 (英語) | Saturday |
| `$H` | 時 (24 時間) | 21 |
| `$h` | 時 (12 時間、01〜12。0 時と 12 時は 12) | 09 |
| `$m` | 分 | 05 |
| `$s` | 秒 | 09 |
| `$ampm` | 午前 / 午後 | 午後 |
| `$AMPM` | AM / PM | PM |

Charu3 の和暦 `$WR` (令和) と `$WH` (平成) は廃止しました。`$WG$WY` (元号と年) を使ってください。
[移行ツール](migration.md#データ) は `$WR` を `$WY` に、`令和$WR` を `$WG$WY` に置き換え、`$WH` は警告します。

### 選択文字列・クリップボード

| マクロ | 意味 |
|---|---|
| `$SEL` | ポップアップを出したときに貼り付け先で選択されていた文字列 |
| `$CLIP` | クリップボードの内容 |

```
<charuMACRO>「$SEL」</charuMACRO>
```
→ 選択していた文字列をカギかっこで囲んで置き換え

!!! note
    `$SEL` を使う項目を貼り付けるときだけ、Charu4 は選択文字列を取得します。まず UI Automation で読み取り、
    取れないアプリ (や何も選択していないとき) だけ貼り付け先にコピーキー (`Ctrl+C`) を送ります。

`$SEL` と `$CLIP` で入る文字列は、マクロとして解釈しません。選択文字列やクリップボードに `<charuMACRO>` `<charuCS>`
`<charuMACRO_KEY>` `$SHELL<...>` `$RELATE<...>` `$PLUG-IN<...>` などが含まれていても、実行せずにそのまま文字として貼り付けます。
プラグインや C# マクロの結果も同じです。

### 外部プログラム

| マクロ | 意味 |
|---|---|
| `$SHELL<コマンドライン>$SHELL` | プログラムを起動 (起動を待ってから貼り付けを続ける) |
| `$RELATE<ファイルや URL>$RELATE` | 関連付けで開く |

```
<charuMACRO>$RELATE<https://www.google.com/search?q=$SEL>$RELATE</charuMACRO>
```
→ 選択文字列を Google で検索 (何も貼り付けない)

### プラグイン

`$PLUG-IN<DLL名,引数>$PLUG-IN` で、Charu3 に同梱されていた DLL プラグインの C# 移植版 (組み込みプラグイン) を呼び出します。
DLL 名のフォルダや拡張子は無視するので、Charu3 のデータ (`$PLUG-IN<.\plugin\input.dll,...>`) がそのまま動きます。
編集ダイアログの「マクロを挿入」に **プラグイン: …** として並んでいます (ツールチップに説明。`plugins` フォルダの `.csx` は **C# プラグイン: …**)。

| DLL 名 | 引数 | 結果 |
|---|---|---|
| `input` | `タイトル` | 入力ダイアログで入力した文字列 (キャンセル / Esc で空) |
| `repDic` | `辞書ファイル,テキスト` | 辞書 (1 行に `置換前<TAB>置換後`、上から順に適用) で置換。`rep.dic` (全角英数記号 → 半角) は本体に内蔵。同じ名前のファイルを置けばそちらを使う |
| `convText` | `変換タイプ,テキスト` | 改行・大文字小文字・全角半角・カナ・タブ・空行削除・Base64 の変換 (下記) |
| `URLencode` | `テキスト` | URL エンコード (UTF-8)。`charset=shift_jis,テキスト` で文字コード指定も可 (Charu3 は Shift_JIS 固定) |
| `postMsg` | `s\|p,c\|a,メッセージ,wParam,lParam` (16 進) | 貼り付け先ウィンドウに SendMessage / PostMessage (c=フォーカス、それ以外=アクティブ) |

Charu3 の `countText` `addBR` `addQuotation` `seline` / `sline` は組み込みではなくなり、C# プラグインのサンプル
(`samples/plugins/countText.csx` など、[一覧](plugins.md#サンプル)) になりました。`plugins` フォルダにコピーすれば
`$PLUG-IN<.\plugin\countText.dll,$SEL>$PLUG-IN` のような Charu3 のデータもそのまま動きます (DLL 名から `<名前>.csx` を探します)。
`sline` で呼んでいるデータでは `seline.csx` を `sline.csx` という名前でコピーしてください。

`convText` の変換タイプ:

| タイプ | 変換 |
|---|---|
| 111〜116 | 改行コードの変換 (CRLF・LF・CR) |
| 141 / 142 | 英字を小文字に / 大文字に |
| 151〜156 | 全角半角・半角カナ全角カナ・ひらがなカタカナ |
| 171〜176 | 空白→タブ / タブ→空白 (幅 2・4・8) |
| 211 | 空行を削除 |
| 414 / 416 | Base64 デコード / エンコード |

それ以外 (漢字コード・罫線・16 進・コメント削除・HTML (311〜356)・uudecode (411)・quoted-printable (412)・MIME (413) など) は廃止しました。
指定すると「廃止しました」と警告します。

```
<charuMACRO>$PLUG-IN<repDic,rep.dic,$SEL>$PLUG-IN</charuMACRO>
<charuMACRO>> $PLUG-IN<input,宛名>$PLUG-IN 様</charuMACRO>
```

辞書などのファイルは、設定フォルダ → `%APPDATA%\Charu4` → exe のフォルダ (それぞれ直下・`plugin\`・`plugins\`) の順に探します。
自作の DLL プラグインは C# で書き直せます ([プラグインの作り方](plugins.md))。

## キーマクロ `<charuMACRO_KEY>`

貼り付けの途中でキーを押します。書式は `キー,キー,...;回数;待ち時間(ms)` です。

```
株式会社〇〇<charuMACRO_KEY>enter</charuMACRO_KEY>営業部<charuMACRO_KEY>tab;2</charuMACRO_KEY>
```

- キーは最大 16 個。同時に押す (例: `ctrl,s`)
- 回数は最大 256、待ち時間は最大 10000ms

使えるキー名: `A`〜`Z` `0`〜`9` などの 1 文字、`ENTER` `TAB` `ESC` `SPACE` `BS` `DEL` `INSERT` `HOME` `END`
`PAGEUP` `PAGEDOWN` `LEFT` `UP` `RIGHT` `DOWN` `SHIFT` `CTRL` `ALT` `WIN` `APPS` `F1`〜`F24`
`NUM0`〜`NUM9` `NUM*` `NUM+` `NUM-` `NUM.` `NUM/` `CAPSLOCK` `NUMLOCK` `SCROLLLOCK` `PAUSE` `PRINTSCREEN`
`SEMICOLON` `COMMA` `NONCONVERT` `CONVERT` `KANA` `KANJI`、`0x41` のような 16 進コード。

## 拡張マクロ

項目やフォルダのプロパティの **拡張マクロ** 欄に `キー=値` を 1 行ずつ書くと、動作を変えられます。
フォルダに書いた設定は、中の項目にも適用されます (一番近い親の設定が優先)。

入力中に、不明なキー (タイプミス。近いキー名を提案)・値の形式・その種類の項目では効かないキーをチェックし、欄の下に警告を表示します。
警告があるまま OK を押すと確認します。`BeforKey` は Charu3 の綴りですが、`BeforeKey` と書いても使えます。

| 拡張マクロ | 対象 | 意味 |
|---|---|---|
| `Macro=no` | 全て | マクロを展開せずに書いたとおりに貼り付け |
| `Move=yes` | フォルダ・項目 | 貼り付けた項目をフォルダの先頭に移動 (よく使うものが上に来る) |
| `BeforKey=キー;回数;待ち` | 全て | 貼り付けの前にキーを押す (綴りは Charu3 互換) |
| `AfterKey=キー;回数;待ち` | 全て | 貼り付けの後にキーを押す |
| `HotKey=ctrl+shift+1` | 全て | 項目: 一発で貼り付け / フォルダ: そのフォルダを開いてポップアップ |
| `DirectCopyKey=ctrl+alt+c` | 全て | 項目: 選択文字列で本文を置き換え / フォルダ: 選択文字列を新しい項目として追加 |
| 履歴フォルダ用 | 履歴フォルダ | [データの管理](data.md#履歴フォルダ) を参照 |

ホットキーの書き方: `ctrl+alt+x`、`shift+F1`、`ctrl+0x41`。Charu3 の修飾キーの 2 度押し (`alt*2` など) は廃止しました。

## マクロを使わない

- 項目やフォルダに `Macro=no` を書く
- トレイメニュー **マクロ → マクロを展開しない** で全体をオフ (項目やフォルダの `Macro=` より優先します)

どちらの場合も本文を書いたとおりに貼り付けます。`<charuMACRO_KEY>` のキー操作も実行せず、`$SEL` があってもコピーキーは送りません。
