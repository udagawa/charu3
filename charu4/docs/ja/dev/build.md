# ビルドとテスト

## 必要なもの

- .NET 10 SDK
- Windows 10/11 (アプリのビルド・実行)。Core とテストは Linux/WSL でもビルド可能
- (ドキュメント) Python 3.12 + `pip install -r docs-requirements.txt`

## ビルド

```powershell
# Windows
.\build.ps1 [Debug|Release]
```

```bash
# WSL から Windows 側の dotnet.exe を使う (UNC パスのまま)
./build-from-wsl.sh [Debug|Release]
```

出力: `src/Charu4.App/bin/Windows_NT/x64/<構成>/net10.0-windows10.0.19041.0/Charu4.exe`

`Directory.Build.props` で `bin/` `obj/` を OS ごと (`Unix` / `Windows_NT`) に分けているため、
WSL と Windows で同じソースツリーを交互にビルドしても干渉しません。

### 配布

Windows App SDK は自己完結 (`WindowsAppSDKSelfContained=true`)、.NET は framework-dependent です。
出力フォルダ一式をコピーすれば動きます (.NET 10 デスクトップ ランタイムが必要)。

## テスト

```bash
dotnet test tests/Charu4.Core.Tests
```

| テスト | 対象 |
|---|---|
| `DataTreeTests` / `TreeOperationTests` | ツリー操作・履歴フォルダ・階層履歴・検索・移動 |
| `DuckDbDataStoreTests` | DuckDB 保存/読み込みの往復、エクスポート |
| `C3dReaderTests` | `.c3d` 1.0/1.1 × time_t 4/8 バイト |
| `DataImporterTests` | 移行とマージ |
| `SettingsTests` | cp932 の Charu3.ini 読み込み、UTF-8 保存、アプリ別キー |
| `MacroEngineTests` | 日付マクロ・エスケープ・`$SHELL`/`$RELATE`・キーマクロ分割・ホットキー解析 |
| `CSharpMacroTests` | C# マクロの実行・コンパイルエラー・タイムアウト |
| `PluginDispatchTests` | `$PLUG-IN<>` の解決 (DLL 名・`.csx`・未知のプラグイン) |
| `MacroPluginTests` | 組み込みプラグイン (旧 DLL の移植) |
| `FormatPluginTests` | 移行ツールの他ソフト形式 (Charu2 / CLCL / HotClip / QTClip / Quui / ToClip) |

App (WinUI / Win32) 部分は自動テストがありません。変更したら実機で次を確認してください:
ポップアップ表示位置、貼り付け (メモ帳・ブラウザ・ターミナル)、`$SEL`、履歴記録、ストックモード、項目ホットキー。

## ドキュメント

```bash
pip install -r docs-requirements.txt
mkdocs serve          # http://127.0.0.1:8000 でプレビュー
mkdocs build --strict
```

- `docs/ja/` が日本語 (既定)、`docs/en/` が英語。ファイル名とナビゲーションは両言語で揃える
- `main`/`master`/`charu4` ブランチに push すると `.github/workflows/charu4-docs.yml` が GitHub Pages にデプロイします
  (リポジトリ設定 → Pages → Source を **GitHub Actions** にしておく)

## コード規約

- `if` / `else` / `for` / `foreach` / `while` / `using` の `{}` は **省略しない**。`.editorconfig` の `csharp_prefer_braces = true:error` と `EnforceCodeStyleInBuild` でビルドエラーになります。まとめて直すには
  `dotnet format style <project> --diagnostics IDE0011 --severity error`
- ソース・データ・設定はすべて UTF-8 (BOM なし)、改行 LF
- Core には Windows 依存のコードを入れない (Linux でテストできる状態を保つ)。外部操作はインターフェース (`IMacroHost`, `IScriptActions`) で App に委譲
- Charu3 から移植した処理には、元の関数名を `/// (旧 xxx)` でコメントに残す

## 新しいマクロを追加するには

1. `MacroEngine.ExpandBody` に置換を追加 (文字列マクロ) するか、`ScriptGlobals` にプロパティ/メソッドを追加 (C# マクロ)
2. 必要なら `DataTree.DecideIcon` にアイコン判定を追加
3. `DefaultTemplates.Macro` にテンプレートを追加
4. `MacroEngineTests` / `CSharpMacroTests` にテストを追加
5. マニュアル (`docs/ja/macros.md`, `docs/en/macros.md`) を更新

## 新しい拡張マクロを追加するには

1. `DataOptions` に定数を追加
2. 利用箇所で `DataTree.GetInheritedOption(item, key)` (親から継承) または `DataOptions.GetInt(item.Macro, key)` を参照
3. `DefaultTemplates.DataMacro` にテンプレートを追加 (`名前@対象@Key=`、対象は D/F/R/A)
