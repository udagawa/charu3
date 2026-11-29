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

## DuckDB スキーマ (案)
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
