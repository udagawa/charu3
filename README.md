# Charu4

キー 1 発で呼び出して定型文を貼り付ける Windows 用の入力支援ソフト **Charu3** (MFC/C++) を、
**C# + WinUI 3** に移植したものです。元の Charu3 のソースは [`charu3/`](charu3/) にあります ([経緯](#経緯))。

> [!NOTE]
> **Charu4 の移植・開発は AI (Claude Code) のみで行っています。** コード・テスト・ドキュメントはすべて AI が書いたもので、
> 人の手によるコードレビューや実機での動作確認はしていません。

> [!WARNING]
> **Charu4 は現状、未実行・未テストです。** Windows の実機で一度も起動しておらず、ホットキー・貼り付け・クリップボード監視・
> ポップアップなどアプリとしての動作は確認していません。確認できているのは、ビルドが通ることと、
> Core (データ・マクロ・保存など) の単体テストが Linux で通ることだけです。大事なデータで使う前にバックアップを取ってください。

- 定型文・履歴をツリーで管理し、ホットキーで呼び出してアクティブなアプリに貼り付け
- 履歴フォルダ (画像も記録) / ストックモード (コピーを溜めて順番に貼り付け) / 複数貼り付け / 入力しながら絞り込み
- Charu3 互換マクロ (`<charuMACRO>` `$Y/$M/$D` `$SEL` `$CLIP` `$SHELL<>` `$RELATE<>`、`<charuMACRO_KEY>`)
- **C# マクロ** `<charuCS>…</charuCS>` (Roslyn Scripting でその場で実行)
- `$PLUG-IN<>`: Charu3 同梱の DLL プラグインのうち input, repDic, convText, URLencode, postMsg を C# に移植。
  countText などの単純なものと自作プラグインは `plugins\<名前>.csx` で C# で書ける (マニュアル「プラグインの作り方」、`charu4/samples/plugins`)
- データは **DuckDB** (`Charu4.duckdb`) に保存。Charu3 の `.c3d` は移行ツール (`charu4-migrate.exe`) で変換
- 設定は `Charu4.ini` (UTF-8、Charu4 独自の書式でテキストエディタでも編集できる)。Charu3.ini は移行ツールで Charu4.ini に変換
- 本体はシンプルに保つため、使われていなさそうな機能は削っています ([`charu4/PLAN.md`](charu4/PLAN.md) の「機能の削減案」)

## リポジトリの構成

| フォルダ | 内容 | 状態 |
|---|---|---|
| [`charu4/`](charu4/) | **Charu4**: .NET 10 / C# / WinUI 3 への移植版 | 開発中 (`charu4` ブランチ) |
| [`charu3/`](charu3/) | **Charu3**: 元のソース (MFC / C++、Visual C++ 6.0 のプロジェクト `Charu3.dsw`) | 参照用。変更しない |
| [`.github/`](.github/) | GitHub Actions (Charu4 のテスト・マニュアル公開・セキュリティチェック) | |

```
charu4/
  src/Charu4.Core       UI 非依存のロジック (データモデル・DuckDB・設定・マクロ)
  src/Charu4.Scripting  C# マクロ実行 (Roslyn Scripting)
  src/Charu4.App        WinUI 3 アプリ (常駐・ポップアップ・ダイアログ・Win32 Interop)
  src/Charu4.Migrate    Charu3 (.c3d / Charu3.ini) と他ソフト形式の移行 CLI (charu4-migrate.exe。.c3d の読み込みもここ)
  samples/plugins       C# プラグイン (.csx) のサンプル
  samples/Charu4.PluginRunner  .csx をアプリなしで実行・検証する CLI (charu4-plugin-run)
  tests/Charu4.Core.Tests
  tests/Charu4.App.Tests   Win32 Interop (クリップボード・キー送信など) のテスト。Windows のみ
  docs/                 ユーザーマニュアル・開発者ガイド (MkDocs、日本語 / English)
  PLAN.md               移植 TODO・改善項目
```

## 経緯

- **Charu3** は C+ Factory のケイジ氏が 2002〜2003 年に開発したソフトです。このリポジトリには 2021 年にソース一式
  (本体・プラグイン・ドキュメント `Doc/` `e_doc/`・簡易版 `C3Simple`・言語 DLL `c3langu` など) を取り込みました
- Charu3 は Visual C++ 6.0 + MFC で書かれており、Shift_JIS・Windows 98 向けのフック DLL・32bit の DLL プラグインなど、
  今の環境ではビルドや保守が難しくなっています
- そこで機能と操作感を引き継ぎつつ、**C# + WinUI 3 で書き直したのが Charu4** です。主な違いは次のとおりです
    - データは独自形式 (`.c3d`) から **DuckDB** (`Charu4.duckdb`) に、文字コードはデータ・設定・ソースとも **UTF-8** に
    - DLL プラグインは同梱分を C# に移植し、自作プラグインは C# スクリプト (`.csx`) で書く方式に
    - C# マクロ (`<charuCS>`)、画像の履歴、入力しながらの絞り込みなどを追加
- 移植にあたり、元のソースはリポジトリ直下から **`charu3/` フォルダに移動** しました (内容は変更していません)。
  新旧のコードを混ぜずに置くためです。`git mv` で移動しているので、`git log --follow charu3/<ファイル>` で移動前の履歴も追えます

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

出力: `charu4\src\Charu4.App\bin\Windows_NT\x64\<構成>\net10.0-windows10.0.19041.0\Charu4.exe`

Visual Studio 2022/2026 で `charu4\Charu4.slnx` を開いてもビルドできます (スタートアッププロジェクトは `Charu4.App`、プラットフォーム x64)。

### WSL から

```bash
cd charu4
./build-from-wsl.sh          # Windows 側の dotnet.exe で UNC パスのままビルド
```

### テスト (Linux / Windows どちらでも)

```bash
cd charu4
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

## Charu3 からの移行

移行は本体ではなく、別の exe の移行ツール `charu4-migrate.exe` で行います (本体を軽くするため)。

```bash
cd charu4
dotnet run --project src/Charu4.Migrate -- <Charu3.c3d> [Charu4.duckdb] [--merge] [--force]   # データ
dotnet run --project src/Charu4.Migrate -- --ini <Charu3.ini> [Charu4.ini] [--force]           # 設定
```

- `Charu3Data1.0` (Shift_JIS) / `Charu3Data1.1` (UTF-16) の両方に対応 (time_t 32/64bit 自動判定)。Charu3.ini は cp932 → UTF-8 に変換
- 他ソフトのデータ (旧データ互換プラグインの Charu2 / CLCL / HotClip / QTClip / Quui / ToClip) も `--format <形式名>` で変換可能
- Charu4 で削った機能 (和暦 `$WH`・修飾キー 2 度押し・効果音・convText の一部の変換など) を使っていれば **警告** を出します。和暦 `$WR` は `$WY` に置き換えます
- ワンタイム項目は移行されません (Charu3 でも保存対象外)
- Charu3 の DLL プラグインはそのままでは動きません。主なものは Charu4 に組み込み済み、countText / addBR / addQuotation / seline は `samples/plugins` の `.csx` を使います
- 本体のインポート・データファイル切り替えは Charu4 のデータ (`.duckdb`) だけを扱います

## ドキュメント

- ユーザーマニュアル・開発者ガイド (日本語 / English): `charu4/docs/` (MkDocs)。GitHub Pages で公開
  - プレビュー: `cd charu4 && pip install -r docs-requirements.txt && mkdocs serve`
  - 公開: `.github/workflows/charu4-docs.yml` (リポジトリ設定 → Pages → Source を **GitHub Actions** に)
- セキュリティチェック: `.github/workflows/charu4-security.yml` (CodeQL・NuGet / Python パッケージの脆弱性・gitleaks)
- テスト: `.github/workflows/charu4-test.yml` (Core は Linux、App は Windows のランナーで実行)

## 未対応 (Charu3 との差分)

- ネイティブ DLL の読み込み (同梱プラグインは C# 移植済み。自作 DLL は `.csx` で書き直し)
- 他ソフト形式の本体からの直接読み書き・独自マクロ書式 (移行ツールで変換のみ)
- ビットマップのアイコンスキン・ビジュアル設定ファイル、言語 DLL、C3Simple
- 半透明表示
- 削った機能 (クイックアクセス・検索ダイアログ・修飾キー 2 度押し・画面の隅でのポップアップ・効果音・Charu2Pro 互換のキー送信・
  ストックモードの細かい設定・階層履歴など)。一覧は `charu4/PLAN.md` の「機能の削減案」

## コード規約

- `if` / `for` / `while` 等の `{}` は省略しない (`.editorconfig` + `EnforceCodeStyleInBuild` でビルドエラーになります)
- ソース・データ・設定はすべて UTF-8

## ライセンス

- [MIT License](LICENSE)
- ただし `charu3/` の元のソースは原作者 (ケイジ氏 / C+ Factory) の著作物です。原作の配布条件は
  [`charu3/Doc/etc_info.html`](charu3/Doc/etc_info.html) (「免責、配布条件」) を参照してください
