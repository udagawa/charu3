# Charu4 移植プラン (C# + WPF)

元: Charu3 7.06.07 (MFC/C++)。既存ソースは残したまま `charu4/` 以下に新規実装する。

## 方針
- .NET 10 (C# 14) / WPF (Fluent テーマ) / .NET は Windows 側の .NET 10 デスクトップ ランタイムを使用 (当初は WinUI 3 で作り、2026-12 に WPF へ移行)
- ロジックは UI 非依存の `Charu4.Core` (net10.0) に分離し、Linux 上でも xUnit でテスト可能にする
- Win32 依存 (ホットキー・クリップボード監視・キー送出・フォーカス・トレイ) は `Charu4.App` 内の `Interop` 層に集約
- **データ保存は DuckDB** (`DuckDB.NET.Data.Full`)。既定ファイル `Charu4.duckdb`
- 既存データ (`*.c3d` 1.0 SJIS / 1.1 UTF-16) と Charu3.ini は **移行ツール** (`charu4-migrate.exe`) だけで変換する (本体は移行処理を持たない。R21)
- 文字コードはすべて UTF-8 (コード・DuckDB・設定 TOML)。旧 cp932 の Charu3.ini は移行ツールが UTF-8 に変換する
- 設定は `Charu4.toml` (TOML。I19)。Charu3.ini は移行ツールで Charu4.toml に変換する (R23)
- **C# マクロ**: データ本文に C# を書いてそのまま実行できる (Roslyn Scripting)。従来の `<charuMACRO>` も互換維持

## C# マクロ仕様 (案)
- 本文中の `<charuCS> ... </charuCS>` を C# スクリプトとして実行し、戻り値 (`return` した値 / 最後の式) の文字列で置換
  - 例: `<charuCS>DateTime.Now.ToString("yyyy/MM/dd")</charuCS>`
  - 例: `<charuCS>return Sel.ToUpper();</charuCS>`
- スクリプトから使えるグローバル: `Sel` (選択文字列), `Clip` (クリップボード), `Title`/`Data` (項目), `WindowTitle` (貼り付け先), `Keys.Send("ctrl,s")`, `Shell(cmd)`, `Open(path)`
- `using System; System.IO; System.Linq; System.Text; System.Text.RegularExpressions; System.Net.Http` を既定で import
- コンパイル結果は本文ハッシュでキャッシュ (2 回目以降は高速)。コンパイルエラーは通知して貼り付け中止
- 実行はタイムアウト付き (既定 5 秒)。※任意コード実行になる点は従来の `$SHELL` と同等の扱い
- アイコン自動判定に「C# マクロ」種別を追加

## DuckDB スキーマ (初版の案。v3 で type/expanded/icon 名/options に変更 → docs/ja/dev/architecture.md)
```sql
CREATE TABLE items (
  id          INTEGER PRIMARY KEY,   -- 旧 m_nMyID
  parent_id   INTEGER NOT NULL,      -- ルートは -1
  sort_order  INTEGER NOT NULL,      -- 兄弟間の並び順
  kind        UTINYINT NOT NULL,     -- ONETIME=1 LOCK=2 FOLDER=4 RIREKI=8 | FOLDER_OPEN=0x10
  icon        TINYINT NOT NULL,      -- 0:標準 1:日付 2:実行 3:関連付け 4:選択 5:クリップ 6:プラグイン 7:キー
  title       VARCHAR NOT NULL,
  data        VARCHAR NOT NULL,
  macro       VARCHAR NOT NULL,      -- 拡張マクロ (count=, hotkey= など)
  created_at  TIMESTAMP,
  updated_at  TIMESTAMP
);
CREATE TABLE meta (key VARCHAR PRIMARY KEY, value VARCHAR);  -- schema_version 等
```
- ワンタイム項目は従来通り保存しない (`clearrec=yes` の履歴フォルダの子も保存しない)
- 保存はトランザクション内で全件置換 (ツリー全体を毎回書き出す従来仕様に合わせる)

## スコープ外 (初版)
- ネイティブ DLL プラグイン (RW_* データ変換, `$PLUG-IN<>` マクロ) … x64 から 32bit DLL を呼べないため。マクロ中は無視
- Win98 用フック DLL、言語 DLL (c3langu)、C3Simple
- ビットマップのアイコンスキン・枠描画 (WPF の Fluent テーマ + 色設定のみ反映)

## TODO
- [x] 1. ソリューション骨格: `Charu4.slnx`, `Charu4.Core`, `Charu4.App` (WinUI 3), `Charu4.Core.Tests`, `Charu4.Migrate`, `.gitignore`, ビルドスクリプト
- [x] 2. Core/モデル + DuckDB ストア: `DataItem` ツリー、種別/アイコン定数、ID 管理、`DuckDbDataStore` (スキーマ作成・全件ロード/保存・エクスポート)
- [x] 3. Core/旧形式リーダー: `.c3d` (Charu3Data1.0 SJIS / 1.1 UTF-16) 読み込み → `DataItem` ツリー
- [x] 4. 移行ツール `Charu4.Migrate` (コンソール): `charu4-migrate <in.c3d> <out.duckdb> [--merge]`、件数・フォルダ数のサマリ表示、既存 DB 上書き確認。アプリの「インポート」からも同じロジックを利用
- [x] 5. Core/設定: `Charu3.ini` 互換 INI 読み書き (一般/ポップアップ/ストック/ビジュアル/キー設定/アプリ別キー/マクロテンプレート)、マルチユーザー、DataFile は `.duckdb` を指す
- [x] 6. Core/ツリー操作: 追加・削除・編集・移動・ワンタイム/ロック・フォルダクリア・履歴フォルダ (count/lock/number/titlelen/classhistory/duplicationcheck/clearrec)・先頭移動・拡張オプション解析・タイトル生成・アイコン自動判定・検索・クイックアクセス検索
- [x] 7. Core/マクロ: `<charuMACRO>` 日付時刻/$SEL/$CLIP/$SHELL/$RELATE、`<charuMACRO_KEY>` キーマクロ分割、キー名→VK 変換、ホットキー文字列解析
- [x] 7b. Core/C# マクロ: `CSharpMacroEngine` (Roslyn Scripting, グローバル API, キャッシュ, タイムアウト, エラー通知)、編集ダイアログに C# テンプレート挿入
- [x] 8. App/Interop: RegisterHotKey、クリップボード監視 (AddClipboardFormatListener)、SendInput、フォーカス・キャレット位置取得/復帰、低レベルキーフック (修飾キー2度押し)、トレイアイコン
- [x] 9. App/本体: 常駐・トレイメニュー、フェーズ管理、履歴記録、ストックモード (FIFO/LIFO 貼り付け)、貼り付けフロー (選択文字取得→マクロ展開→貼り付け→クリップボード復帰)、ホットアイテム/ダイレクトコピー、画面端ポップアップ、初回起動時に DB が無く旧 `.c3d` があれば移行を提案
- [x] 10. App/ポップアップ: TreeView、表示位置 (キャレット/マウス/画面四隅/中央・画面内補正)、Enter/ダブルクリック決定、Esc、Space 移動、Tab/Ctrl+Space チェック複数貼り付け、Shift+↑↓ フォルダジャンプ、F2 リネーム、F3 検索、Del、クイックアクセス、右クリック/Alt メニュー、D&D 移動、ツールチップ、インポート(.c3d/.duckdb)/エクスポート(.duckdb)
- [x] 11. App/ダイアログ: データ追加・編集 (マクロ/拡張マクロ テンプレート挿入)、検索、バージョン情報
- [x] 12. App/設定画面: 一般・ポップアップ・ストックモード・ビジュアル・キー設定 (アプリ別キー含む)
- [x] 13. Windows 側でビルド確認、README (ビルド・起動・移行手順)
- [x] 14. マニュアル: Markdown で日本語版・英語版を作成 (旧 Doc/ e_doc/ の内容を Charu4 向けに再構成。DuckDB 移行・C# マクロを追記)。MkDocs (Material + mkdocs-static-i18n) でサイト化し、GitHub Actions で GitHub Pages にデプロイするワークフローを用意
- [x] 15. 開発者ガイド (日本語/英語、マニュアルと同じサイトに収録): プロジェクト構成とアーキテクチャ図、フェーズ (状態遷移)、データモデルと DuckDB スキーマ、旧形式からの移行、マクロエンジン (互換マクロ/C#)、Win32 Interop (ホットキー・クリップボード監視・SendInput・フォーカス復帰・低レベルフック)、貼り付け/履歴/ストックモードのシーケンス、マニュアルの各機能 → 実装箇所の対応表、ビルド・テスト・コード規約 ({} 必須等)
- [x] 16. DLL プラグインの C# 移植: `$PLUG-IN<>` の同梱 11 種を `Core/Plugins/Macro` に移植 + ユーザー C# プラグイン (`plugins\<名前>.csx`、引数は `Arg`)。入力ダイアログは Win32 (WinForms 不使用)。他ソフトのデータ形式 (旧 RW_*.dll 6 種) は本体に入れず移行ツール `charu4-migrate.exe --format` のみで対応

## 改善 (Charu3 から引き継いだ仕様の見直し)

1 項目ずつ方針を相談してから修正する。[ ] のうち ★ が修正対象。

### 不具合につながる仕様
- [x] I1 ★ 貼り付けでクリップボードの画像・ファイル等が消える (テキストしか退避/復元しない) → 全形式を退避・復元
- [x] I2 ★ C# マクロ (最大 5 秒)・`$SHELL` (WaitForInputIdle 最大 10 秒) の間 UI スレッドが固まる → 非同期化
- [x] I3 ★ `URLencode` の既定が Shift_JIS → 既定を UTF-8 に
- [x] I4 和暦 (`$WH` `$WR`) が固定計算で改元に追従しない → `JapaneseCalendar` で現元号マクロ
- [x] I5 保存が毎回「全削除 + 全件挿入」→ 差分保存

### 使い勝手
- [x] I6 `$SEL` がコピーキー送信 + 待ちで不安定 → UI Automation (TextPattern) で取得し、失敗時のみ従来方式
- [x] I7 ★ 履歴に画像も記録する (ファイル・HTML・RTF は対象外)
- [x] I8 ★ 検索が F3 の別ダイアログ → ポップアップで打鍵するとその場で絞り込み (あいまい一致)
- [x] I9 ★ 履歴の重複除去が「直前と同じ」だけ → 既存の同じ内容は先頭へ移動
- [x] I10 既定ホットキー (`Alt+X` は Word と衝突、`Ctrl+無変換` は JIS キーボード前提) の見直し → `Alt+X` はそのまま (Word との衝突は気にしない)。ストックモードキーは既定でなし (あまり使わないのでホットキーを取らない。トレイメニューから切り替え、よく使う人は設定で登録)
- [x] I11 ツリーの削除を元に戻せない → Ctrl+Z
- [ ] I12 UI が日本語のみ
- [ ] I20 設定画面に「初期値に戻す」を付ける (OK・キャンセルと同じ行の一番左)
- [ ] I21 編集画面の行操作キー (行を削除 `Ctrl+Shift+K`、行を移動 `Alt+↑/↓`) を設定で登録・変更できるようにする (今は固定。`Views/LineEditKeys`)

### データ・設定の構造
- [x] I13 ★ 拡張マクロ (`Count=` `HotKey=` 等) がマクロ欄の自由記述でタイプミスに気づけない → 編集 UI 化 / 未知キーの警告
- [x] I14 DuckDB のスキーマが Charu3 の構造のまま (種別ビットフラグ、オプション文字列) → 列の正規化 / JSON 列
- [x] I15 設定 (ini) とデータ (DuckDB) が分離、ini にデータの絶対パス → 相対パス化 (設定はエディタで編集できるよう ini のまま → I19 で TOML に)
- [ ] I16 複数 PC での共有 (DuckDB は単一書き込み。OneDrive 共有で競合)
    - 方針: 本体での同期・衝突検知はしない (消えたり壊れたりする仕組みは入れない)。共有は各 PC で別ファイルにする
    - 解決策: DuckDB をマージする別ツール (例: `charu4-merge.exe 元.duckdb 取り込む.duckdb`) を作り、手動でマージする
      - 同じ項目 (ID・タイトル・本文などで判定) は重複させない。両方で変わった項目はどちらを残すか選ぶ / 両方残す
      - マージ前に自動でバックアップを作る
- [x] I19 設定ファイルを `Charu4.ini` から `Charu4.toml` に (リリース前に変える)
    - 理由: ini は複数行の値が書けない (複数行の C# マクロテンプレートが書けない)。`[App1]`… `Macro01`〜`Macro99` の番号付けをやめ `[[app]]` `[[template.macro]]` `[[template.data_macro]]` の配列に。キーは snake_case、真偽値は `true/false`
    - ライブラリは Tomlyn (BSD-2-Clause)。構文木 (`SyntaxParser` → `DocumentSyntax`) を `Core/Settings/TomlDoc.cs` で直接書き換える
    - コメントを消さない: 保存は読み直して変わった値だけ差し替え、変わったときだけ書き込む。行末コメント・テーブル前のコメントも残る。`[[app]]`・テンプレートを削除したときはその項目の中のコメントだけ消える
    - 実行中に変わる値 (`select_id` `width` など) は設定ファイルに残した (変わった値だけ差し替えるのでコメントは消えない。分ける必要がなくなった)
    - 構文エラー: `LoadError` に入れて既定値で起動・トレイ通知、`Save`/`SaveEnv` は書き込まない。値の型違いはそのキーだけ既定値
    - 移行ツールは `Charu3.ini` → `Charu4.toml`。`IniFile` は Migrate に移動 (cp932 判定は `Core/TextDecoder`)
    - 古い `Charu4.ini` は読まない (リリース前なので変換しない)
    - 書式の版: 先頭に `format_version`。古い版は起動時に 1 段ずつ (`Charu4Settings.Upgrades`) 今の版へ変換し、元を `Charu4.toml.v<旧版>.bak` に残して書き直す。新しい版のファイルは読めるだけ読み、上書きしない。段ごとのテストは `SettingsFormatVersionTests` の `VersionUp_<旧版>_to_<新版>` (規約は CLAUDE.md)
    - 改行: 読み込んだファイルの改行 (CRLF / LF) にそろえて保存する (メモ帳で保存した CRLF のファイルに書き足しても混ざらない)
    - 移行ツール: Charu3 の既定のログ名 `charu3.log` は `charu4.log` にする

### 整理・配布
- [x] I17 不要なプラグイン (`test`, `HostGet`, `convText` の JIS/EUC・罫線) の整理
- [ ] I18 配布 (MSIX / インストーラー / GitHub Releases への zip 自動添付、自動更新)
  - [x] 単一ファイルの exe にした (`dotnet publish`、framework-dependent。アイコン・`rep.dic` は埋め込み、C# マクロの参照はメモリ上のメタデータから)
- [x] I19 App 部分 (貼り付け・ホットキー) の自動テスト

## 機能の削減案 (本体をシンプルにする)

現状では不要だと思う機能の一覧。R1〜R18 は削除済み、R19・R20 は残す。
「互換」は Charu3 のデータ・設定から移行した人に影響があるもの (削る場合は移行時に置き換えるか、警告を出す)。

### 使われていない設定 (読み書きするだけで機能がない) — 削る
- [x] R1 `MultiUser` `FixToolTip` `Minimization` (その他)、`Transparent` `Semitransparent` (半透明)、`ResourceName` (アイコンスキン)、`ResetTree` `Scrollbar` (ビジュアル)

### 他の機能と重複している — 削る
- [x] R2 クイックアクセス (先頭の文字で移動、`QuickEnter` `QuickIgnoreCase` `QuickTime`) → 入力で絞り込み (I8) と重複
- [x] R3 検索ダイアログ (F3 / Shift+F3、`SerchKind` `SerchLogic`) → 入力で絞り込みと重複
- [x] R4 拡張マクロ `DuplicationCheck` (直前と同じなら追加しない) → `DuplicationMove` (既定 yes) と重複
- [x] R5 和暦 `$WR` `$WH` → `$WG$WY` で足りる (互換: 既存データは移行時に置き換え)
- [x] R6 単純な組み込みプラグイン `countText` `addBR` `addQuotation` `sline`/`seline` → C# マクロ 1 行で書ける (互換: サンプル `.csx` にする)
- [x] R7 `convText` の使われていなさそうな変換 (16 進ダンプ・uudecode・quoted-printable・MIME ヘッダ・HTML の表変換・コメント削除など) → 改行・全角半角・カナ・タブ・Base64 程度に絞る

### 古い環境向け — 削る
- [x] R8 キー送信方法「Charu2Pro」(Charu2Pro 互換のキー送信)
- [x] R9 Word の貼り付け不具合対応 (`WordBug`、クリップボードを 150ms 待ってから読む) → クリップボードを開く前に所有者の応答を待つ (`ClipboardService.WaitOwnerReady`) に置き換えた。決め打ちの待ち時間では、相手の処理が長いと足りない。Word でもこれで問題ないはず (Word での確認は MANUAL-TEST の HIS-20)。待たずに読むと WPF のアプリ (SourceTree) のコピーとお互いを待ち合って固まった
- [x] R10 クリップボード監視の再設定タイマー (`SelfDiagnosisTime`) → `AddClipboardFormatListener` では監視が外れないので不要
- [x] R11 選択文字列取得 / 貼り付けの再試行回数 (`CopyWaitCount` `PasteWaitCount`) → UI Automation (I6) と待ち時間 (`CopyWait` `PasteWait`) で足りる

### 使う人が少なそう — R12〜R18 は削った。R19・R20 は残す
- [x] R12 修飾キー 2 度押しでの呼び出し (`PopupKeyDoubleClick` 等) → 全キー入力を監視するキーボードフックが必要で、複雑・セキュリティ的にも重い
- [x] R13 デスクトップの隅で呼び出し (`CornerPopup` 等) → マウス位置をタイマーで監視している
- [x] R14 音 (`CopySound` `PasteSound` `WaveFile`)
- [x] R15 ストックモードの細かい設定 (`FifoMode` `NoClear` `AllClearOff` `OffClear`) → 動作を 1 つに決める
- [x] R16 拡張マクロ `ClassHistory` (階層履歴)、`Number` (通し番号)、`TitleLen`
- [x] R17 ツールチップの表示内容の切り替え (3 種類) → 1 種類に
- [x] R18 ポップアップの細かい設定 (`SingleExpand` `HoldFolder` `ReviseOutOfDesktop` `CaretOffsetX/Y` `AutoImeOff`)
- [ ] R19 送信方法「メッセージ」(`WM_PASTE` 等の PostMessage) → キー送信で貼れないアプリ用。**残す** (キーが届かないアプリの逃げ道)
- [ ] R20 `$SHELL<>` `$RELATE<>` → C# マクロの `Shell()` `Open()` と重複 (互換: 既存データで使われている)。**残す** (移行したデータでよく使われている)

### 削ったときに決めた動作
- ストックモード: 先にコピーしたものから貼り付け (FIFO)。空ならクリップボードはそのまま。すべて貼り付けたら終了。終了時にワンタイム項目は消さない
- ポップアップ: フォルダの開閉状態は保持、画面外は常に補正、キャレット位置の補正は X -20 / Y 0、文字入力は常に絞り込み、ツールチップはタイトル・本文・拡張マクロ・日時
- 選択文字列のコピー待ちは CopyWait ごとに最大 6 回
- convText は 111〜116・141/142・151〜156・171〜176・211・414・416 だけ残した。HtmlTextConverter は削除
- countText / addBR / addQuotation / seline は `samples/plugins/*.csx` に (旧 DLL 名の呼び出しはそのまま .csx に解決される)
- 和暦 `$WH` は削除、`$WR` は移行ツールで `$WY` に置き換え

### 移行は移行ツールだけで行う
- [x] R21 本体から Charu3 の移行処理を外す: 初回起動時の Charu3.ini 取り込み・.c3d の移行の提案・トレイメニューの取り込み・インポート / データファイル切り替えの .c3d 対応を削除。本体は .duckdb だけを扱う
- [x] R23 Charu4.ini を Charu4 独自の書式に (`[General]` `[Popup]` `[Keys]` `[App1]`…、ホットキーは `Ctrl+Shift+F1`、色は `#RRGGBB`)。Charu3.ini の読み込みは移行ツールの `Charu3Ini` だけ
- [x] R22 `charu4-migrate --ini <Charu3.ini> [Charu4.ini]` で設定を変換。データ・設定とも、削った機能を使っていれば警告を出す (`src/Charu4.Migrate/Legacy.cs`)。`C3dReader` は Core から Migrate に移動

### 残す (参考)
- 定型文・履歴・ストックモード・複数貼り付け・入力で絞り込み・画像の履歴・C# マクロ / プラグイン・項目ごとのホットキー・アプリごとのキー設定・`$SEL` `$CLIP`・キーマクロ

## 手動テストで確かめる点 (MANUAL-TEST.md を書くときにコードから見つけた、不具合かもしれない動き)

- [x] B1 ダイレクトコピーで何も選択していないと本文が空になる → 選択が空なら変更しないように修正
- [x] B2 起動時にデータファイルを読めないと、空のツリーで元のデータを上書きするおそれ → 終了するまで (データファイルを切り替えるまで) 保存しないように修正
- [x] B3 `$SHELL` / `$RELATE` で起動したアプリが前面に来ると、貼り付け先が変わったとみなして中止の通知を出す (MAC-08・MAC-09)。Windows 11 の `notepad.exe` では、起動したメモ帳を閉じるまで (最長 10 秒) 待ってから通知する → 貼り付ける文字もキー操作もなければ中止しない。起動したアプリが前面に来たら待つのをやめる。画面のないプログラム (`cmd` など) を起動できているのに「実行できませんでした」と通知するのも修正。後ろに文字やキー操作が続く項目は、これまでどおり中止して通知する
- [x] B4 ポップアップの外をクリックして閉じても、元のアプリにフォーカスを戻す (POP-24) → 実機では起きないことを確認 (2026-12-30)。修正なし
- [x] B5 ストックが 0 件のままポップアップを開いて閉じると、ストックモードが終わる (STK-07) → 仕様としてマニュアルに記載
- [x] B6 アプリ別キー設定で「この内容で更新」を押さずに別のアプリを選ぶと、編集中の内容が消える (PST-09) → 別の項目に移っても編集内容を残し、OK でまとめて保存するように修正。「この内容で更新」は廃止 (保存は OK、破棄はキャンセルに統一)。標準の設定とアプリごとの設定はタブに分けた
- [x] B7 ホットキー登録失敗の通知がポップアップキーだけ。ポップアップキーを空にしても「登録できませんでした」と出る (HK-05〜07・HOT-08) → すべてのホットキーで通知 (同じ失敗は 1 回)、空なら通知しない
- [x] B8 既定の「履歴」フォルダは Lock なしなので、再起動で履歴が消える (HIS-07) → 初期データの履歴フォルダを `Count=20` `Lock=yes` に
- [x] B9 細かい点: `$h` は 12 時台が `00` (→ 01〜12 に修正)、HistoryLimit は文字数で比較 (→ マニュアルに記載)、画像項目で F1 が何も表示しない (→ マニュアルに記載)。設定画面を開いている間はコピーを記録しない (未対応)
- [x] B10 `$SEL` `$CLIP`・プラグインや C# の結果に含まれる `<charuCS>` `<charuMACRO_KEY>` `$SHELL<` などが実行される → 印を挟んで実行しないように修正 (貼り付け直前に取り除く)
- [x] B11 デバッグログに警告の全文 (`$SHELL` のコマンドラインなど) が残る → 1 行目だけを記録
- [x] B12 `Macro=no` でもキーマクロを送り、`$SEL` 用にコピーキーを送る。トレイの「マクロを展開しない」が項目の `Macro=` に負ける → 修正
- [x] B13 `input` プラグインのダイアログで Esc を押すとマクロ全体が中止される → ダイアログのキャンセル (空文字) に
- [x] B14 移行ツール: `.cdt` を拡張子で判別できない、CLCL の変換で `ClassHistory` の警告が必ず出る、入力と出力が同じだと入力を消す → 修正
- [x] B15 履歴に残さない印 (`ExcludeClipboardContentFromMonitorProcessing` など) が中身なし (NULL) で置かれていると、クリップボードを元に戻すときに印だけ落ち、パスワードなどが Windows のクリップボード履歴に残るおそれ (PowerToys の Advanced Paste は NULL で置く)。64 MB を超えてテキストだけ退避したときも同じ → 印の有無を覚えておき、戻すときに付け直すように修正
- [x] B16 ストックモード中は、他のアプリが送った `Ctrl+V` も横取りする (Advanced Paste で貼り付けると、変換結果ではなく一番古いストックが貼り付く) → 仕様としてマニュアルに記載。`RegisterHotKey` では人が押したキーと区別できず、区別するには全キー入力を監視するフックが要る (R12 で削った)。キー割り当てソフトなどが送る `Ctrl+V` でストックを貼り付けられなくなる副作用もある

## Word での確認 (Word のある環境が用意できたら行う)

手元に Word がないため未確認。手順と期待する結果は MANUAL-TEST.md の各ケースを参照し、結果もそちらに記録する。

- [ ] W1 Word でのコピー (HIS-20 の 2): 表・画像を含む範囲をコピーしても固まらず、履歴に入る。R9 で `WordBug` を廃止したので、問題が出ないかを見る
- [ ] W2 Word への画像の貼り付け (HIS-11 の 2): 履歴の画像を Word に貼り付けられる
- [ ] W3 ほかのケースのうち Word を使う部分: POS-01 (表示位置)、HIS-13 の 1 (テキスト+画像のコピー)、PST-02 の 2 (書式付きのクリップボードの復元)、PST-04 (項目の貼り付け)、MAC-04 (`$SEL`)、AP-02 の 2 (Advanced Paste でのプレーンテキストの貼り付け)
