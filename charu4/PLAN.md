# Charu4 移植プラン (C# + WinUI 3)

元: Charu3 7.06.07 (MFC/C++)。既存ソースは残したまま `charu4/` 以下に新規実装する。

## 方針
- .NET 10 (C# 14) / Windows App SDK 1.8 (WinUI 3) / unpackaged (WinAppSDK 自己完結、.NET は Windows 側の .NET 10 ランタイムを使用)
- ロジックは UI 非依存の `Charu4.Core` (net10.0) に分離し、Linux 上でも xUnit でテスト可能にする
- Win32 依存 (ホットキー・クリップボード監視・キー送出・フォーカス・トレイ) は `Charu4.App` 内の `Interop` 層に集約
- **データ保存は DuckDB** (`DuckDB.NET.Data.Full`)。既定ファイル `Charu4.duckdb`
- 既存データ (`*.c3d` 1.0 SJIS / 1.1 UTF-16) は **移行ツール** で DuckDB へ取り込む (アプリからのインポートも可)
- 文字コードはすべて UTF-8 (コード・DuckDB・設定 INI)。旧 cp932 の Charu3.ini は読み込み時のみ自動判別し、保存は UTF-8
- 設定は `Charu3.ini` 互換キーの INI を継続 (既存 ini をそのまま読める)
- **C# マクロ**: データ本文に C# を書いてそのまま実行できる (Roslyn Scripting)。従来の `<charuMACRO>` も互換維持

## C# マクロ仕様 (案)
- 本文中の `<charuCS> ... </charuCS>` を C# スクリプトとして実行し、戻り値 (`return` した値 / 最後の式) の文字列で置換
  - 例: `<charuCS>DateTime.Now.ToString("yyyy/MM/dd")</charuCS>`
  - 例: `<charuCS>return Sel.ToUpper();</charuCS>`
- スクリプトから使えるグローバル: `Sel` (選択文字列), `Clip` (クリップボード), `Title`/`Data` (項目), `WindowTitle` (貼り付け先), `Keys.Send("ctrl+s")`, `Shell(cmd)`, `Open(path)`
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
- ビットマップのアイコンスキン・枠描画 (WinUI 標準スタイル + 色設定のみ反映)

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
- [ ] I10 既定ホットキー (`Alt+X` は Word と衝突、`Ctrl+無変換` は JIS キーボード前提) の見直し
- [x] I11 ツリーの削除を元に戻せない → Ctrl+Z
- [ ] I12 UI が日本語のみ

### データ・設定の構造
- [x] I13 ★ 拡張マクロ (`Count=` `HotKey=` 等) がマクロ欄の自由記述でタイプミスに気づけない → 編集 UI 化 / 未知キーの警告
- [x] I14 DuckDB のスキーマが Charu3 の構造のまま (種別ビットフラグ、オプション文字列) → 列の正規化 / JSON 列
- [x] I15 設定 (ini) とデータ (DuckDB) が分離、ini にデータの絶対パス → 相対パス化 (設定はエディタで編集できるよう ini のまま)
- [ ] I16 複数 PC での共有 (DuckDB は単一書き込み。OneDrive 共有で競合)
    - 方針: 本体での同期・衝突検知はしない (消えたり壊れたりする仕組みは入れない)。共有は各 PC で別ファイルにする
    - 解決策: DuckDB をマージする別ツール (例: `charu4-merge.exe 元.duckdb 取り込む.duckdb`) を作り、手動でマージする
      - 同じ項目 (ID・タイトル・本文などで判定) は重複させない。両方で変わった項目はどちらを残すか選ぶ / 両方残す
      - マージ前に自動でバックアップを作る

### 整理・配布
- [x] I17 不要なプラグイン (`test`, `HostGet`, `convText` の JIS/EUC・罫線) の整理
- [ ] I18 配布 (MSIX / インストーラー / GitHub Releases への zip 自動添付、自動更新)
- [ ] I19 App 部分 (貼り付け・ホットキー) の自動テスト
