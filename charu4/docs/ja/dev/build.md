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

出力: `dist\Charu4.exe` (単一ファイルの exe。発行先は `src/Charu4.App/bin/Windows_NT/x64/<構成>/net10.0-windows10.0.19041.0/win-x64/publish/`)

`Directory.Build.props` で `bin/` `obj/` を OS ごと (`Unix` / `Windows_NT`) に分けているため、
WSL と Windows で同じソースツリーを交互にビルドしても干渉しません。

### 配布

`Charu4.exe` 1 つだけで動きます (単一ファイルの発行。設定は `Charu4.App.csproj`)。.NET は framework-dependent なので、.NET 10 デスクトップ ランタイムが必要です。

- アイコンと `rep.dic` は埋め込みリソース (`AppIcons` / `RepDicPlugin.BundledDictionary`)
- `duckdb.dll` などのネイティブ DLL も exe に入り、初回起動時に `%TEMP%\.net\Charu4\` へ展開されます
- 単一ファイルではアセンブリのファイルが無い (`Assembly.Location` が空) ので、C# マクロのコンパイルの参照は読み込み済みのメタデータから作ります (`CSharpMacroRunner.ReferenceOf`)。`Location` や exe の横に置いたファイルに頼るコードを足さないこと

## テスト

```bash
dotnet test tests/Charu4.Core.Tests
```

| テスト | 対象 |
|---|---|
| `DataTreeTests` / `TreeOperationTests` | ツリー操作・履歴フォルダ・移動 |
| `DuckDbDataStoreTests` | DuckDB 保存/読み込みの往復、差分保存、エクスポート、画像、旧スキーマの更新 |
| `C3dReaderTests` | 移行ツールの `.c3d` 読み込み (1.0/1.1 × time_t 4/8 バイト) |
| `DataImporterTests` | 移行とマージ |
| `MigrateLegacyTests` | 移行ツールのデータ変換 (`$WR` の置き換え、削った機能の警告) |
| `SettingsTests` | `Charu4.toml` の既定値・読み書きの往復・`data_file` の相対パス・アプリ別キー・コメントを残す保存・構文エラー時に上書きしない・複数行テンプレート、移行ツールの cp932 の `Charu3.ini` 変換と警告、本体が `Charu3.ini` を読まないこと |
| `MacroEngineTests` | 日付マクロ・エスケープ・`$SHELL`/`$RELATE`・キーマクロ分割・ホットキー解析 |
| `CSharpMacroTests` | C# マクロの実行・コンパイルエラー・タイムアウト |
| `PluginDispatchTests` | `$PLUG-IN<>` の解決 (DLL 名・`.csx`・未知のプラグイン) |
| `MacroPluginTests` | 組み込みプラグイン (input / repDic / convText / URLencode / postMsg) |
| `FormatPluginTests` | 移行ツールの他ソフト形式 (Charu2 / CLCL / HotClip / QTClip / Quui / ToClip) |
| `SamplePluginTests` | `samples/plugins` のサンプル `.csx` (旧 DLL の countText / addBR / addQuotation / seline を含む) |
| `ActiveContentScannerTests` | 取り込み時に確認する実行系マクロの検出 |
| `TranslateSettingsTests` / `TranslationSessionTests` / `ClaudeTranslatorTests` | 翻訳の設定 (既定の言語・キーの割り当てと警告)、対象の履歴・残した訳・長い文章・失敗と中止、`claude` の呼び出し (偽の `claude` を使い、通信しない) |
| `FuzzyFilterTests` | ポップアップの絞り込み (あいまい一致) |
| `DataOptionValidatorTests` | 拡張マクロの検査 |

### App (Win32 Interop) のテスト

`tests/Charu4.App.Tests` は Windows 専用です。アプリ本体 (exe) は参照せず、`src/Charu4.App/Interop` のソースをリンクしてテストします。
実際の Win32 EDIT コントロール・クリップボード・ホットキーを使います。

```powershell
dotnet test tests/Charu4.App.Tests                      # キーを送らないテストだけ
$env:CHARU4_UI_TESTS = "1"; dotnet test tests/Charu4.App.Tests   # キー送信・フォーカスを使うテストも実行
```

| テスト | 対象 |
|---|---|
| `ClipboardTests` | テキストの読み書き、履歴除外の形式、全形式の退避/復元、画像、変更通知 (`WM_CLIPBOARDUPDATE`) |
| `ImageCodecTests` | 画像の履歴の変換 (CF_DIB ⇔ PNG) |
| `PasteTests` | 貼り付け (メッセージ / Ctrl+V)、キーマクロ、`$SEL` (コピーキー / UI Automation) |
| `HotKeyTests` | ホットキーの登録・衝突・押したときの通知 |

- クリップボードは OS 全体で 1 つなので並列には動かさず、実行前後に利用者のクリップボードを退避・復元します
- PC のロック中などでクリップボードが使えないときは、該当するテストをスキップします
- キー送信を使うテストは、手元のデスクトップを勝手に操作しないよう `CHARU4_UI_TESTS=1` のときだけ実行します。
  GitHub Actions (`.github/workflows/charu4-test.yml`) では windows-latest で全部実行し、スキップせず失敗にします

### 画面の E2E テスト

`tests/Charu4.UiTests` は、ビルド済みの `Charu4.exe` を外から UI Automation ([FlaUI](https://github.com/FlaUI/FlaUI)) で操作するテストです。
exe を一時フォルダにコピーしてポータブル運用で起動し (利用者の `%APPDATA%\Charu4` には触れません)、専用のホットキー (`Ctrl+Alt+Shift+F23` など) で
ポップアップを開いて、テストのプロセス内に作った貼り付け先のウィンドウ (WinForms のテキストボックス) に貼り付けます。

```powershell
.\build.ps1                                                # 先に同じ構成で本体をビルドする
$env:CHARU4_UI_TESTS = "1"; dotnet test tests/Charu4.UiTests  # 5 分ほど。実行中は PC を操作しない
```

- 実際にキーを送り、フォーカスを奪うので、`CHARU4_UI_TESTS=1` のときだけ実行します。CI では実行しません (ローカル専用)
- Charu4 が起動中だと (多重起動防止のため) 失敗します。終了してから実行してください
- `CHARU4_EXE` で別の exe (Release など) を指定できます
- 対象のケースは各テストのコメントと `charu4/MANUAL-TEST.md` の 1.5 を見てください。
  トレイアイコン・見た目・IME・実際のアプリ (メモ帳・Word・ブラウザ・ターミナル) での貼り付けなどは手動で確認します

## ドキュメント

```bash
pip install -r docs-requirements.txt
mkdocs serve          # http://127.0.0.1:8000 でプレビュー
mkdocs build --strict
```

- `docs/ja/` が日本語 (既定)、`docs/en/` が英語。ファイル名とナビゲーションは両言語で揃える
- `main`/`master`/`charu4` ブランチに push すると `.github/workflows/charu4-docs.yml` が GitHub Pages にデプロイします
  (リポジトリ設定 → Pages → Source を **GitHub Actions** にしておく)

## セキュリティチェック (GitHub Actions)

`charu4/` 配下を変更して push / PR すると `.github/workflows/charu4-security.yml` が実行されます (週 1 回の定期実行もあり)。

| ジョブ | 内容 | 結果 |
|---|---|---|
| `codeql` | CodeQL で C# を静的解析 (`security-extended`)。WPF のアプリは Linux でビルドできないので、ビルドなしで解析 | Security → Code scanning |
| `dependencies` | `dotnet restore` の NuGetAudit で NuGet パッケージ (間接参照も含む)、`pip-audit` で docs の Python パッケージの既知の脆弱性を照合 | 低以上があれば失敗 |
| `secrets` | gitleaks でパスワード・トークンなどの書き込みを検出 | 見つかれば失敗 |

手元で依存パッケージを確認するには:

```bash
dotnet restore Charu4.slnx -p:EnableWindowsTargeting=true -p:NuGetAuditMode=all -p:NuGetAuditLevel=low
```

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

## 組み込みプラグインを追加するには

本体に同梱するプラグインは `IMacroPlugin` を実装したクラスです。ユーザーが自分で作るなら `.csx` で十分なので
([プラグインの作り方](../plugins.md))、組み込みにするのは多くの人が使うものだけにしてください。

1. `src/Charu4.Core/Plugins/Macro/<名前>Plugin.cs` を作る。`public sealed`、引数なしコンストラクタがあれば
   `PluginRegistry` がリフレクションで自動登録します (一覧への追加は不要)

    ```csharp
    namespace Charu4.Core.Plugins.Macro;

    /// <summary>各行を逆順にする。</summary>
    public sealed class ReverseLinesPlugin : IMacroPlugin
    {
        public string Name => "行の逆順";

        // $PLUG-IN<reverseLines,...> の DLL 名 (大文字小文字は区別しない)。旧 DLL の別名があれば並べる
        public IReadOnlyList<string> DllNames { get; } = new[] { "reverseLines" };

        // 編集ダイアログのテンプレートのツールチップに出る
        public string Description => "「テキスト」の各行を逆順にします。例: $PLUG-IN<reverseLines,$SEL>$PLUG-IN";

        public string Invoke(string argument, PluginContext context)
        {
            var lines = argument.Replace("\r\n", "\n").Split('\n');
            Array.Reverse(lines);
            return string.Join("\r\n", lines);
        }
    }
    ```

2. `PluginContext` で使えるもの
    - `Selection` `Clipboard` `WindowTitle` `Item` — 実行時の情報
    - `FindFile(path)` — 辞書などを設定フォルダ → `%APPDATA%\Charu4` → exe フォルダ (それぞれ直下・`plugin\`・`plugins\`) から探す
    - `Host.InputBox` / `Host.SendMessageToTarget` / `Host.Warn` — UI や Win32 の操作。Core は Windows に依存させないので、必ず `IPluginHost` 経由にする
3. エラーは `Host.Warn` で通知して `""` を返す (貼り付けは続行)。例外を投げるとそのプラグインのタグだけ消えて警告になります
4. 同梱ファイルがあれば UTF-8 で Core に埋め込みリソースとして入れる (例: `rep.dic` → `Plugins/Macro/Assets/rep.dic`、`RepDicPlugin.BundledDictionary`)。exe は単一ファイルなので、横にファイルを置かない
5. `tests/Charu4.Core.Tests/MacroPluginTests.cs` にテストを追加 (偽の `IPluginHost` が用意してあります)
6. マニュアルの [プラグイン一覧](../macros.md#プラグイン) (日本語・英語) に追記

### サンプルとツール

| パス | 内容 |
|---|---|
| `samples/plugins/*.csx` | ユーザー向け `.csx` プラグインのサンプル。`SamplePluginTests` で動作を確認 |
| `samples/Charu4.PluginRunner` | `.csx` をアプリなしで実行・検証する CLI (`charu4-plugin-run`)。`CSharpMacroRunner.RunFile` を直接呼ぶ |

## 新しい拡張マクロを追加するには

1. `DataOptions` に定数を追加
2. 利用箇所で `DataTree.GetInheritedOption(item, key)` (親から継承) または `DataOptions.GetInt(item.Macro, key)` を参照
3. `DefaultTemplates.DataMacro` にテンプレートを追加 (`名前@対象@Key=`、対象は D/F/R/A)
4. `DataOptionValidator.Keys` に値の種類と履歴フォルダ専用かを登録 (未登録だと編集ダイアログで「不明なキー」と警告される)
