# Charu4

Charu3 (MFC/C++ 製のクリップボード拡張・定型文ツール) を **C# + WinUI 3** に移植したものです。
元の Charu3 のソースはリポジトリの [`charu3/`](../charu3/) にあります (経緯は [リポジトリの README](../README.md))。

> [!WARNING]
> **Charu4 は現状、未実行・未テストです。** Windows の実機で一度も起動しておらず、ホットキー・貼り付け・クリップボード監視・
> ポップアップなどアプリとしての動作は確認していません。確認できているのは、ビルドが通ることと、
> Core (データ・マクロ・保存など) の単体テストが Linux で通ることだけです。大事なデータで使う前にバックアップを取ってください。

- 定型文・履歴をツリーで管理し、ホットキーで呼び出してアクティブなアプリに貼り付け
- 履歴フォルダ / ストックモード (コピーを溜めて順番に貼り付け) / 複数貼り付け
- Charu3 互換マクロ (`<charuMACRO>` `$Y/$M/$D` `$SEL` `$CLIP` `$SHELL<>` `$RELATE<>`、`<charuMACRO_KEY>`)
- **C# マクロ** `<charuCS>…</charuCS>` (Roslyn Scripting でその場で実行)
- `$PLUG-IN<>`: Charu3 同梱の DLL プラグイン (input, repDic, convText など 9 種) を C# に移植。自作プラグインは `plugins\<名前>.csx` で C# で書ける (マニュアル「プラグインの作り方」、`samples/plugins`)
- データは **DuckDB** (`Charu4.duckdb`) に保存。Charu3 の `.c3d` は移行ツール / アプリから取り込み可能
- 設定は `Charu4.ini` (UTF-8, Charu3.ini と同じキー名)

## 必要環境

- Windows 10 1809 以降 / Windows 11 (x64)
- .NET 10 ランタイム (Windows Desktop)
- ビルドには .NET 10 SDK

Windows App SDK は自己完結 (`WindowsAppSDKSelfContained`) なので別途インストール不要です。

## ビルド

### Windows (PowerShell)

```powershell
cd charu4
.\build.ps1            # Debug
.\build.ps1 Release    # Release
```

出力: `src\Charu4.App\bin\Windows_NT\x64\<構成>\net10.0-windows10.0.19041.0\Charu4.exe`

Visual Studio 2022/2026 で `Charu4.slnx` を開いてもビルドできます (スタートアッププロジェクトは `Charu4.App`、プラットフォーム x64)。

### WSL から

```bash
./build-from-wsl.sh          # Windows 側の dotnet.exe で UNC パスのままビルド
```

### テスト (Linux / Windows どちらでも)

```bash
dotnet test tests/Charu4.Core.Tests
```

`bin/` `obj/` は OS ごとに分かれる (`bin/Unix`, `bin/Windows_NT`) ので、WSL と Windows で同じツリーを交互にビルドできます。

## 起動

`Charu4.exe` を実行するとタスクトレイに常駐します。

| 操作 | 既定 |
|---|---|
| ポップアップ表示 | `Alt+X` |
| ストックモード切り替え | `Ctrl+無変換` |
| トレイ左クリック | ポップアップ |
| トレイ右クリック | メニュー (設定・データ処理・終了など) |

設定ファイルとデータの場所:

- exe と同じフォルダに `Charu4.ini` があればそこ (ポータブル運用)
- 無ければ `%APPDATA%\Charu4\` (`Charu4.ini`, `Charu4.duckdb`)

初回起動時、新しい場所に設定が無く exe と同じフォルダに `Charu3.ini` があれば、その内容を初期値として取り込みます (cp932 の ini も自動判別)。

## Charu3 からの移行

### アプリで移行

- 初回起動時に `Charu3.c3d` が見つかると移行を提案します (元ファイルは変更しません)
- トレイメニュー「Charu3 データ (.c3d) を取り込む」でルートに追加
- ポップアップの右クリック「項目処理 → インポート」で選択位置にフォルダとして追加

### コマンドラインで移行

```bash
dotnet run --project src/Charu4.Migrate -- <Charu3.c3d> [Charu4.duckdb] [--merge] [--force]
```

- `Charu3Data1.0` (Shift_JIS) / `Charu3Data1.1` (UTF-16) の両方に対応 (time_t 32/64bit 自動判定)
- 他ソフトのデータ (旧データ互換プラグインの Charu2 / CLCL / HotClip / QTClip / Quui / ToClip) も `--format <形式名>` で変換可能。
  本体には組み込まず、別 exe の `charu4-migrate.exe` だけで扱う
- ワンタイム項目は移行されません (Charu3 でも保存対象外)

## 構成

```
charu4/
  src/Charu4.Core       UI 非依存のロジック (データモデル・DuckDB・.c3d 読み込み・設定・マクロ)
  src/Charu4.Scripting  C# マクロ実行 (Roslyn Scripting)
  src/Charu4.App        WinUI 3 アプリ (常駐・ポップアップ・ダイアログ・Win32 Interop)
  src/Charu4.Migrate    .c3d / 他ソフト形式 → DuckDB 移行 CLI (charu4-migrate.exe)
  samples/plugins       C# プラグイン (.csx) のサンプル
  samples/Charu4.PluginRunner  .csx をアプリなしで実行・検証する CLI (charu4-plugin-run)
  tests/Charu4.Core.Tests
  PLAN.md               移植 TODO
```

## ドキュメント

- ユーザーマニュアル・開発者ガイド (日本語 / English): `docs/` (MkDocs)。GitHub Pages で公開
  - プレビュー: `pip install -r docs-requirements.txt && mkdocs serve`
  - 公開: `.github/workflows/charu4-docs.yml` (リポジトリ設定 → Pages → Source を **GitHub Actions** に)

## 未対応 (Charu3 との差分)

- ネイティブ DLL の読み込み (同梱プラグインは C# 移植済み。自作 DLL は `.csx` で書き直し)
- 他ソフト形式の本体からの直接読み書き・独自マクロ書式 (移行ツールで変換のみ)
- ビットマップのアイコンスキン・ビジュアル設定ファイル、言語 DLL、C3Simple
- 半透明表示

## コード規約

- `if` / `for` / `while` 等の `{}` は省略しない (`.editorconfig` + `EnforceCodeStyleInBuild` でビルドエラーになります)
- ソース・データ・設定はすべて UTF-8

## ライセンス

[MIT License](../LICENSE)
